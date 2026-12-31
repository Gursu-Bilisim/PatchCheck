package com.gursubilisim.patchcheck;

import android.content.Context;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;

import com.gursubilisim.patchcheck.cekirdek.CihazTablolari;
import com.gursubilisim.patchcheck.cekirdek.DosyaOkuyucu;
import com.gursubilisim.patchcheck.cekirdek.DosyaTuru;
import com.gursubilisim.patchcheck.cekirdek.Hukum;
import com.gursubilisim.patchcheck.cekirdek.HukumVerici;
import com.gursubilisim.patchcheck.cekirdek.ImajKaydedici;
import com.gursubilisim.patchcheck.cekirdek.Iptal;
import com.gursubilisim.patchcheck.cekirdek.IptalEdildi;
import com.gursubilisim.patchcheck.cekirdek.Metin;
import com.gursubilisim.patchcheck.cekirdek.PaketImaji;
import com.gursubilisim.patchcheck.cekirdek.RecoveryBilgisi;
import com.gursubilisim.patchcheck.cekirdek.RomBilgisi;
import com.gursubilisim.patchcheck.cekirdek.UyumHatasi;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.util.List;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.function.Consumer;

/**
 * Seçilen iki dosya ve okunmaları. Ekran döndüğünde etkinlik yenilenir, bu nesne kalır; okuma yarıda kesilmez. Alanlara
 * yalnız ana iş parçacığı dokunur.
 */
final class Oturum {
    enum Rol { ROM, RECOVERY }

    /** Bir kutudaki dosya. */
    static final class Secim {
        final Uri uri;
        final Iptal iptal = new Iptal();
        String ad;
        boolean okunuyor = true;
        RomBilgisi rom;
        RecoveryBilgisi recovery;
        Hata hata;

        Secim(Uri uri) {
            this.uri = uri;
        }
    }

    /** Gösterilirken dile çevrilen hata: çekirdeğin iletisi ya da bir metin kaynağı. */
    static final class Hata {
        private final Metin ileti;
        private final int kaynak;
        private final String deger;

        private Hata(Metin ileti, int kaynak, String deger) {
            this.ileti = ileti;
            this.kaynak = kaynak;
            this.deger = deger;
        }

        String yaz(Context c) {
            return ileti != null ? ileti.yaz(new Metinler(c.getResources())) : c.getString(kaynak, deger);
        }
    }

    /** Süren imaj kaydetme. */
    static final class Kayit {
        final Iptal iptal = new Iptal();
        int yuzde;
        boolean durduruluyor;
    }

    interface Izleyen {
        void degisti();

        void imajlariSec(List<PaketImaji> l, String altKlasor);

        /** klasor: yazılan yer; durdurulduysa sonuc ve hata null. */
        void kaydetmeBitti(String klasor, ImajKaydedici.Sonuc sonuc, Hata hata);

        /** Yalnız yüzde değişti; ekranın kalanı aynı. */
        void kayitIlerledi();

        /** Dosya hiçbir kutuya konamadı. */
        void dosyaHatasi(String ad, Hata h);

        /** Dosya, seçildiği kutuya değil ötekine kondu. */
        void otekiKutuyaKondu(Rol rol);
    }

    private final Context uygulama;
    private final File gecici;
    private final CihazTablolari tablolar;
    private final Handler ana = new Handler(Looper.getMainLooper());
    private final ExecutorService isci = Executors.newSingleThreadExecutor();
    private final Secim[] kutular = new Secim[Rol.values().length], taninan = new Secim[Rol.values().length];
    private Izleyen izleyen;
    private Kayit kayit;
    private boolean listeleniyor;
    boolean ayrintiAcik;

    Oturum(Context c) {
        uygulama = c.getApplicationContext();
        gecici = new File(uygulama.getCacheDir(), "imajlar");
        try (InputStream s = uygulama.getAssets().open("cihazlar.json")) {
            ByteArrayOutputStream o = new ByteArrayOutputStream();
            byte[] b = new byte[8192];
            for (int k; (k = s.read(b)) > 0; ) o.write(b, 0, k);
            tablolar = CihazTablolari.coz(o.toString("UTF-8"));
        } catch (IOException e) {
            throw new IllegalStateException(e);   // APK'nın içindedir
        }
        isci.execute(() -> {   // önceki çalışma yarıda kapandıysa kalanlar
            File[] l = gecici.listFiles();
            if (l != null) for (File f : l) f.delete();
        });
    }

    void izle(Izleyen i) {
        izleyen = i;
    }

    Secim secim(Rol r) {
        return kutular[r.ordinal()];
    }

    boolean okunuyor() {
        for (Secim s : taninan) if (s != null) return true;
        for (Secim s : kutular) if (s != null && s.okunuyor) return true;
        return false;
    }

    /** İki dosya okunduysa hüküm; ROM'a bağlı olmayan recovery'de tek dosyayla. Verilemiyorsa null. */
    Hukum hukum() {
        Secim rom = secim(Rol.ROM), rec = secim(Rol.RECOVERY);
        if (okunuyor() || rec == null || rec.recovery == null || rom != null && rom.rom == null) return null;
        return rom == null ? HukumVerici.romsuzVer(rec.recovery, tablolar) : HukumVerici.ver(rom.rom, rec.recovery, tablolar);
    }

    void kaldir(Rol r) {
        koy(r, null);
        bildir();
    }

    void kapat() {
        izleyen = null;
        if (kayit != null) kayit.iptal.iste();
        for (Rol r : Rol.values()) {
            koy(r, null);
            if (taninan[r.ordinal()] != null) taninan[r.ordinal()].iptal.iste();
        }
        isci.shutdown();
    }

    private void koy(Rol r, Secim s) {
        Secim eski = kutular[r.ordinal()];
        if (eski != null) eski.iptal.iste();
        kutular[r.ordinal()] = s;
    }

    private void bildir() {
        if (izleyen != null) izleyen.degisti();
    }

    /** Dosyayı arka planda tanır, uygun kutuya koyar ve okur. */
    void sec(Uri uri, Rol kutu) {
        Secim s = new Secim(uri);
        Secim eski = taninan[kutu.ordinal()];
        if (eski != null) eski.iptal.iste();
        taninan[kutu.ordinal()] = s;
        isci.execute(() -> calis(s, kutu));
        bildir();
    }

    private void calis(Secim s, Rol kutu) {
        String ad = AcikDosya.adi(uygulama.getContentResolver(), s.uri);
        boolean konuldu = false;
        RomBilgisi rom = null;
        RecoveryBilgisi rec = null;
        Hata hata = null;
        try {
            s.iptal.denetle();
            try (AcikDosya d = AcikDosya.ac(uygulama.getContentResolver(), s.uri, gecici, s.iptal)) {
                DosyaOkuyucu o = new DosyaOkuyucu(ad == null ? uygulama.getString(R.string.adsiz) : ad, d.kanal(), gecici, s.iptal);
                Rol rol = rol(o.tani(), kutu);
                if (rol == null) hata = new Hata(null, R.string.ne_rom_ne_recovery, null);
                else {
                    ana.post(() -> tanindi(s, ad, kutu, rol));
                    konuldu = true;
                    if (rol == Rol.ROM) rom = o.romOku();
                    else rec = o.recoveryOku();
                }
            }
        } catch (IptalEdildi e) {
            ana.post(() -> birak(s, kutu));
            return;
        } catch (UyumHatasi e) {
            hata = new Hata(e.ileti, 0, null);
        } catch (SecurityException | IOException e) {
            hata = new Hata(null, R.string.erisim_yok, null);
        } catch (RuntimeException | OutOfMemoryError e) {
            hata = new Hata(null, R.string.beklenmeyen, e.toString());
        }
        RomBilgisi r = rom;
        RecoveryBilgisi c = rec;
        Hata h = hata;
        if (konuldu) ana.post(() -> okundu(s, r, c, h));
        else ana.post(() -> taninamadi(s, ad, kutu, h));
    }

    /**
     * "ANDROID!" imajı boot da recovery de olabilir ve içeriğinden ayırt edilemez; kullanıcının seçtiği kutu geçerlidir.
     * Ötekilerin rolü bellidir. Tanınmayan dosyada null.
     */
    private static Rol rol(DosyaTuru t, Rol kutu) {
        switch (t) {
            case ROM_PAKETI:
            case PAYLOAD:
                return Rol.ROM;
            case RECOVERY_PAKETI:
            case VENDOR_BOOT:
                return Rol.RECOVERY;
            case ANDROID_IMAJI:
                return kutu;
            default:
                return null;
        }
    }

    // ------------------------------------------------------------------ imaj kaydetme

    Kayit kayit() {
        return kayit;
    }

    private interface Is<T> {
        T yap(ImajKaydedici k) throws IOException;
    }

    /** Dosyayı açıp işi yapar; hatayı ana iş parçacığında bildirir ve null döner. */
    private <T> T imajIsi(Secim s, Iptal iptal, Consumer<Hata> hatada, Is<T> is) {
        try (AcikDosya d = AcikDosya.ac(uygulama.getContentResolver(), s.uri, gecici, iptal)) {
            return is.yap(new ImajKaydedici(new DosyaOkuyucu(s.ad == null ? "" : s.ad, d.kanal(), gecici, iptal)));
        } catch (IptalEdildi e) {
            ana.post(() -> hatada.accept(null));
        } catch (UyumHatasi e) {
            ana.post(() -> hatada.accept(new Hata(e.ileti, 0, null)));
        } catch (SecurityException | IOException e) {
            ana.post(() -> hatada.accept(new Hata(null, R.string.erisim_yok, null)));
        } catch (RuntimeException | OutOfMemoryError e) {
            ana.post(() -> hatada.accept(new Hata(null, R.string.beklenmeyen, e.toString())));
        }
        return null;
    }

    /** Paketteki imajları okur, seçim ekranını açtırır. */
    void imajlariListele() {
        Secim s = secim(Rol.ROM);
        if (s == null || s.rom == null || kayit != null || listeleniyor) return;
        listeleniyor = true;
        String ad = s.ad == null ? uygulama.getString(R.string.adsiz) : s.ad;
        isci.execute(() -> {
            List<PaketImaji> l = imajIsi(s, s.iptal, h -> {
                if (h != null && izleyen != null) izleyen.dosyaHatasi(s.ad, h);
            }, ImajKaydedici::listele);
            ana.post(() -> {
                listeleniyor = false;
                if (l != null && izleyen != null && secim(Rol.ROM) == s) izleyen.imajlariSec(l, ImajKaydedici.altKlasor(ad));
            });
        });
    }

    /** Kaydetme sürerken dosya seçilebilsin diye ayrı iş parçacığında çalışır. */
    void imajlariKaydet(Uri agac, String altKlasor, List<String> adlar) {
        Secim s = secim(Rol.ROM);
        if (kayit != null) return;
        if (s == null) {   // seçim ekranı açıkken uygulama yeniden başlatılmış, ROM henüz tanınmadı
            if (izleyen != null) izleyen.dosyaHatasi(null, new Hata(null, R.string.erisim_yok, null));
            return;
        }
        Kayit k = new Kayit();
        kayit = k;
        bildir();
        String yer = SafKlasoru.yeri(agac) + "/" + altKlasor;
        new Thread(() -> {
            ImajKaydedici.Sonuc r = imajIsi(s, k.iptal, h -> kaydetmeBitti(yer, null, h), d -> {
                SafKlasoru hedef;
                try {
                    hedef = new SafKlasoru(uygulama.getContentResolver(), agac, altKlasor);
                } catch (IOException e) {
                    throw UyumHatasi.klasorUygunDegil();
                }
                int[] son = {-1};
                return d.kaydet(hedef, adlar, o -> {
                    int y = (int) (o * 100);
                    synchronized (son) {
                        if (y <= son[0]) return;
                        son[0] = y;
                    }
                    ana.post(() -> {
                        k.yuzde = Math.max(k.yuzde, y);
                        if (izleyen != null) izleyen.kayitIlerledi();
                    });
                });
            });
            if (r != null) ana.post(() -> kaydetmeBitti(yer, r, null));
        }, "imaj-kaydet").start();
    }

    void kaydetmeyiDurdur() {
        if (kayit == null) return;
        kayit.durduruluyor = true;
        kayit.iptal.iste();
        bildir();
    }

    private void kaydetmeBitti(String yer, ImajKaydedici.Sonuc r, Hata h) {
        kayit = null;
        bildir();
        if (izleyen != null) izleyen.kaydetmeBitti(yer, r, h);
    }

    // ------------------------------------------------------------------ ana iş parçacığında

    private void birak(Secim s, Rol kutu) {
        if (taninan[kutu.ordinal()] != s) return;
        taninan[kutu.ordinal()] = null;
        bildir();
    }

    private void tanindi(Secim s, String ad, Rol kutu, Rol rol) {
        if (taninan[kutu.ordinal()] != s) return;   // bu arada başka dosya seçildi
        taninan[kutu.ordinal()] = null;
        s.ad = ad;
        koy(rol, s);
        bildir();
        if (rol != kutu && izleyen != null) izleyen.otekiKutuyaKondu(rol);
    }

    private void taninamadi(Secim s, String ad, Rol kutu, Hata h) {
        if (taninan[kutu.ordinal()] != s) return;
        taninan[kutu.ordinal()] = null;
        bildir();
        if (izleyen != null) izleyen.dosyaHatasi(ad, h);
    }

    private void okundu(Secim s, RomBilgisi rom, RecoveryBilgisi rec, Hata h) {
        s.okunuyor = false;
        s.rom = rom;
        s.recovery = rec;
        s.hata = h;
        for (Secim k : kutular) if (k == s) bildir();
    }
}
