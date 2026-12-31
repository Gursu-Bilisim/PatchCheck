package com.gursubilisim.patchcheck.cekirdek;

import java.io.EOFException;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Locale;
import java.util.regex.Pattern;

/** İmaj başlıkları, ramdisk ve çekirdek (KURALLAR.md, "Dosyalardan okunanlar"). */
final class ImajOkuyucu {
    private static final Pattern ROM_FSTAB = Pattern.compile("(first_stage_ramdisk/|system/etc/|etc/|vendor/etc/)?fstab\\.[^/]+", Pattern.CASE_INSENSITIVE);
    private static final Pattern RECOVERY_FSTAB = Pattern.compile("(system/etc/|etc/)?recovery\\.fstab", Pattern.CASE_INSENSITIVE);
    private static final Pattern MODUL = Pattern.compile("lib/modules/.*\\.ko", Pattern.CASE_INSENSITIVE);
    private static final byte[] LINUX = "Linux version ".getBytes(StandardCharsets.US_ASCII);
    private static final byte[] CLANG = "clang version ".getBytes(StandardCharsets.US_ASCII);
    private static final byte[] VERMAGIC = "vermagic=".getBytes(StandardCharsets.US_ASCII);

    private ImajOkuyucu() {
    }

    static boolean androidMi(Veri v) {
        return v.basi("ANDROID!");
    }

    static boolean vendorBootMu(Veri v) {
        return v.basi("VNDRBOOT");
    }

    static ImajBilgisi oku(Veri v, Depo depo) {
        if (!androidMi(v) && !vendorBootMu(v)) throw new UyumHatasi(Metin.al(Ileti.IMAJ_DEGIL));
        if (v.boy() < 4096) throw new UyumHatasi(Metin.al(Ileti.IMAJ_EKSIK));
        return vendorBootMu(v) ? vendorBoot(v, depo) : boot(v, depo);
    }

    // ------------------------------------------------------------------ boot ve recovery

    private static ImajBilgisi boot(Veri v, Depo depo) {
        ImajBilgisi b = new ImajBilgisi();
        long surum = v.u32(40);
        b.baslikSurumu = surum > 4 ? 0 : (int) surum;   // Samsung "mkbootimg --dt": burada DT boyu durur, başlık v0'dır
        long s = v.u32(b.baslikSurumu >= 3 ? 16 : 44);
        if (s != 0) {   // GKI imajlarında alan boş olabilir
            b.androidSurumu = (s >> 25 & 0x7F) + "." + (s >> 18 & 0x7F) + "." + (s >> 11 & 0x7F);
            int yama = (int) (s & 0x7FF);
            if (yama != 0) b.yamaAyi = b.yamaTarihi = String.format(Locale.ROOT, "%04d-%02d", (yama >> 4) + 2000, yama & 0xF);
        }
        bootBolumleri(v, b.baslikSurumu);
        cekirdek(v, b, depo);
        if (b.baslikSurumu < 3) ramdisk(v, b, depo);
        return b;
    }

    private static void bootBolumleri(Veri v, int surum) {
        if (surum >= 3) {   // çekirdek, ramdisk
            long son = bolumlerTamMi(v, 4096, 4096, v.u32(8), v.u32(12)), imza = surum == 4 ? v.u32(1580) : 0;
            // imzasız derlemede imza alanı sıfır olabilir, yalnız sığmasına bakılır
            if (imza != 0 && son + imza > v.boy()) throw new UyumHatasi(Metin.al(Ileti.BOLUM_SIGMIYOR));
            return;
        }
        long sayfa = v.u32(36), dt = v.u32(40);
        // çekirdek, ramdisk, second, Samsung DT, recovery_dtbo, DTB
        bolumlerTamMi(v, sayfa, sayfa, v.u32(8), v.u32(16), v.u32(24), dt > 4 ? dt : 0,
                surum >= 1 ? v.u32(1632) : 0, surum == 2 ? v.u32(1648) : 0);
    }

    /**
     * Başlıkta yazan bölümler sırayla, her biri sayfa başında durur ve dosyaya sığmalıdır; sığmıyorsa imaj yarımdır
     * (KURALLAR.md, "Eksik imaj"). Yeri baştan ayrılmış yarım bir indirmede boy tamdır, eksik yer sıfırdır: baştan sona
     * sıfır olan bölüm de eksik sayılır. Son bölümden sonraki dolgu aranmaz: imaj onsuz da tamdır, bazı araçlar yazmaz.
     *
     * @return son bölümden sonraki sayfanın yeri
     */
    private static long bolumlerTamMi(Veri v, long bas, long sayfa, long... boylar) {
        if (sayfa == 0) return bas;
        for (long n : boylar) {
            if (n == 0) continue;
            if (bas + n > v.boy()) throw new UyumHatasi(Metin.al(Ileti.BOLUM_SIGMIYOR));
            if (sondakiSifirlarsiz(v.dilim(bas, n)) == 0) throw new UyumHatasi(Metin.al(Ileti.BOLUM_SIFIR));
            bas += yukariYuvarla(n, sayfa);
        }
        return bas;
    }

    private static void cekirdek(Veri v, ImajBilgisi b, Depo depo) {
        long boy = v.u32(8), sayfa = b.baslikSurumu >= 3 ? 4096 : v.u32(36);
        if (boy == 0 || sayfa + boy > v.boy()) return;
        try {
            Veri k = Acici.ac(v.dilim(sayfa, boy), depo);
            b.cekirdek = cekirdekSurumu(k);
            b.cekirdekDerleyici = cekirdekDerleyicisi(k);
        } catch (Durduran e) {
            throw e;
        } catch (IOException | RuntimeException e) {
            // çözülemeyen çekirdeğin sürümü bilinmez; hüküm buna göre verilir
        }
    }

    private static boolean rakam(int c) {
        return c >= '0' && c <= '9';
    }

    /** "Linux version " yazısından sonra rakam gelen ilk yerden başlayarak; yoksa -1. */
    private static int surumYazisi(Veri k, int bas) {
        for (int i = bas; (i = k.bul(LINUX, i, k.boy())) >= 0; i++)
            if (i + LINUX.length + 2 < k.boy() && rakam(k.u8(i + LINUX.length))) return i + LINUX.length;
        return -1;
    }

    private static String cekirdekSurumu(Veri k) {
        for (int s = 0; (s = surumYazisi(k, s)) >= 0; ) {
            int e = s;
            while (e < k.boy() && k.u8(e) != ' ' && k.u8(e) != 0) e++;
            if (e + 1 < k.boy() && k.u8(e) == ' ' && k.u8(e + 1) == '(') return yazi(k, s, e);
        }
        return null;
    }

    private static String cekirdekDerleyicisi(Veri k) {
        int s = surumYazisi(k, 0);
        if (s < 0) return null;
        // yazı en geç 400. baytta başlar, sonrasına taşabilir
        int a = k.bul(CLANG, s, s + 399 + CLANG.length);
        if (a < 0) return null;
        a += CLANG.length;
        int z = a;
        while (z < k.boy() && (rakam(k.u8(z)) || k.u8(z) == '.')) z++;
        return z > a ? yazi(k, a, z) : null;
    }

    private static String yazi(Veri v, int bas, int son) {
        return new String(v.al(bas, son - bas), StandardCharsets.ISO_8859_1);
    }

    private static void ramdisk(Veri v, ImajBilgisi b, Depo depo) {
        long cekirdek = v.u32(8), boy = v.u32(16), sayfa = v.u32(36);
        if (sayfa == 0) return;
        long bas = sayfa + yukariYuvarla(cekirdek, sayfa);
        if (boy == 0 || bas + boy > v.boy()) return;
        try {
            Veri acik = Acici.ac(v.dilim(bas, boy), depo);
            Cpio c = new Cpio(acik);
            b.ramdiskOkundu = Cpio.mu(acik);
            boolean prop = false, rom = false, rec = false;
            Cpio.Girdi g;
            while ((g = c.sonraki()) != null) {   // aranan bulununca durulmaz: arşivin sonu da denetlenir
                depo.iptal().denetle();
                if (!g.normalDosya) continue;
                if (!prop && (g.adi("prop.default") || g.adi("default.prop"))) {
                    prop = true;
                    b.cihaz = cihazAdi(g.metin());
                } else if (!rom && ROM_FSTAB.matcher(g.ad).matches()) {
                    rom = true;
                    b.romFstab = FstabBilgisi.coz(g.metin());
                } else if (!rec && RECOVERY_FSTAB.matcher(g.ad).matches()) {
                    rec = true;
                    b.recoveryFstab = FstabBilgisi.coz(g.metin());
                }
            }
        } catch (Durduran e) {
            throw e;
        } catch (IOException | RuntimeException e) {
            throw acilamadi(Ileti.RAMDISK_ACILAMADI, e);
        }
    }

    /** Çözücü verinin sonunu aştıysa iletisi kullanıcıya bir şey söylemez, onun yerine ramdisk'in yarım olduğu yazılır. */
    private static UyumHatasi acilamadi(Ileti ileti, Exception e) {
        boolean yarim = e instanceof EOFException || e instanceof IndexOutOfBoundsException;
        return new UyumHatasi(yarim ? Metin.al(Ileti.RAMDISK_YARIM) : Metin.al(ileti, e.getMessage() == null ? e.getClass().getSimpleName() : e.getMessage()), e);
    }

    private static long yukariYuvarla(long n, long sayfa) {
        return (n + sayfa - 1) / sayfa * sayfa;
    }

    // ------------------------------------------------------------------ vendor_boot

    private static final class Parca {
        final long bas, boy, tur;

        Parca(long bas, long boy, long tur) {
            this.bas = bas;
            this.boy = boy;
            this.tur = tur;
        }
    }

    private static ImajBilgisi vendorBoot(Veri v, Depo depo) {
        long surum = v.u32(8);
        if (surum != 3 && surum != 4) throw new UyumHatasi(Metin.al(Ileti.VENDOR_BOOT_SURUMU, surum));
        long sayfa = v.u32(12), boy = v.u32(24);
        long bas = sayfa == 0 ? 0 : yukariYuvarla(v.u32(2096), sayfa);
        if (sayfa == 0 || boy == 0) throw new UyumHatasi(Metin.al(Ileti.IMAJ_EKSIK));
        boolean v4 = surum == 4;
        // ramdisk, DTB, parça tablosu, bootconfig
        bolumlerTamMi(v, bas, sayfa, boy, v.u32(2100), v4 ? v.u32(2112) : 0, v4 ? v.u32(2124) : 0);

        ImajBilgisi b = new ImajBilgisi();
        b.vendorBoot = true;
        b.baslikSurumu = (int) surum;
        if (v4) {
            b.moduller = new ArrayList<>();
            b.ozet = Veri.onaltilik(v.sha256(sondakiSifirlarsiz(v)));
        }
        String prop = null;
        try {
            for (Parca p : v4 ? parcalar(v, bas, boy, sayfa) : Collections.singletonList(new Parca(bas, boy, 0))) {
                if (p.tur == 2) b.recoveryParcasi = true;
                Veri acik = Acici.ac(v.dilim(p.bas, p.boy), depo);
                Cpio c = new Cpio(acik);
                if (!Cpio.mu(acik)) throw new IOException("not a cpio archive");
                Cpio.Girdi g;
                while ((g = c.sonraki()) != null) {
                    depo.iptal().denetle();
                    boolean modul = MODUL.matcher(g.ad).matches();
                    if (v4 && modul && g.normalDosya) {
                        b.moduller.add(Modul.oku(g.ad, g.icerik.al(0, g.icerik.boy())));
                        continue;
                    }
                    if (prop == null && g.adi("prop.default")) prop = g.metin();
                    else if (!v4 && modul) {
                        // derleyici ilk modülde yazmıyorsa sonrakilerde aranır
                        if (b.modul == null) b.modul = sonrakiSozcuk(g.icerik, VERMAGIC, false);
                        if (b.modulDerleyici == null) b.modulDerleyici = sonrakiSozcuk(g.icerik, CLANG, true);
                    }
                }
            }
        } catch (Durduran e) {
            throw e;
        } catch (IOException | RuntimeException e) {
            throw acilamadi(Ileti.VENDOR_BOOT_RAMDISK, e);
        }
        if (v4 && !b.moduller.isEmpty()) b.modul = b.moduller.get(0).surum;
        if (prop == null) throw new UyumHatasi(Metin.al(Ileti.PROP_YOK));
        b.ramdiskOkundu = true;

        String android = ozellik(prop, "ro.build.version.release"), yama = ozellik(prop, "ro.build.version.security_patch");
        if (android != null && !android.isEmpty()) {
            String[] p = (android + ".0.0").split("\\.", -1);
            b.androidSurumu = p[0] + "." + p[1] + "." + p[2];
        }
        if (yama != null && !yama.isEmpty()) {
            b.yamaTarihi = yama;
            b.yamaAyi = yama.length() >= 7 ? yama.substring(0, 7) : yama;
        }
        b.cihaz = cihazAdi(prop);
        return b;
    }

    private static int sondakiSifirlarsiz(Veri v) {
        byte[] t = new byte[1 << 16];
        for (int son = v.boy(); son > 0; ) {
            int n = Math.min(t.length, son);
            v.oku(son - n, t, 0, n);
            for (int i = n - 1; i >= 0; i--) if (t[i] != 0) return son - n + i + 1;
            son -= n;
        }
        return 0;
    }

    /** v4: her parça ayrı sıkıştırılmıştır; tablo DTB'den sonraki sayfada durur. */
    private static List<Parca> parcalar(Veri v, long bas, long boy, long sayfa) throws IOException {
        long tablo = bas + yukariYuvarla(boy, sayfa) + yukariYuvarla(v.u32(2100), sayfa);
        long adet = v.u32(2116), girdi = v.u32(2120);
        if (adet == 0) return Collections.singletonList(new Parca(bas, boy, 1));
        if (adet > 64 || girdi < 12 || tablo + adet * girdi > v.boy()) throw new IOException("vendor ramdisk table");
        List<Parca> l = new ArrayList<>();
        for (int i = 0; i < adet; i++) {
            long o = tablo + i * girdi, n = v.u32(o), yer = v.u32(o + 4);
            if (yer + n > boy) throw new IOException("vendor ramdisk table");
            l.add(new Parca(bas + yer, n, v.u32(o + 8)));
        }
        return l;
    }

    /** Yazıdan sonra gelen sözcük: sürümde rakam ve nokta, değilse boşluğa kadar. Boş çıkarsa sonraki eşleşmeye bakılır. */
    private static String sonrakiSozcuk(Veri v, byte[] yazi, boolean surum) {
        for (int i = 0; (i = v.bul(yazi, i, v.boy())) >= 0; ) {
            i += yazi.length;
            int z = i;
            while (z < v.boy() && (surum ? rakam(v.u8(z)) || v.u8(z) == '.' : v.u8(z) > 0x20)) z++;
            if (z > i) return yazi(v, i, z);
        }
        return null;
    }

    // ------------------------------------------------------------------ prop

    static String ozellik(String prop, String ad) {
        for (String s : prop.split("\n")) if (s.startsWith(ad) && s.startsWith("=", ad.length())) return Yazi.kirp(s.substring(ad.length() + 1));
        return null;
    }

    /** "generic" cihaz adı değildir: LineageOS'un kendi vendor_boot'unda ro.product.system.device=generic yazar. */
    private static String cihazAdi(String prop) {
        for (String a : new String[]{"ro.product.device", "ro.product.system.device", "ro.product.vendor.device"}) {
            String s = ozellik(prop, a);
            if (s != null && !s.isEmpty() && !s.regionMatches(true, 0, "generic", 0, 7)) return s;
        }
        return null;
    }
}
