package com.gursubilisim.patchcheck.cekirdek;

import java.io.EOFException;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.nio.channels.FileChannel;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Locale;
import java.util.zip.CRC32;
import java.util.zip.ZipException;

import org.apache.commons.compress.archivers.tar.TarArchiveEntry;
import org.apache.commons.compress.archivers.tar.TarArchiveInputStream;
import org.apache.commons.compress.archivers.zip.ZipArchiveEntry;
import org.apache.commons.compress.archivers.zip.ZipFile;

/**
 * Dosyaları içeriğinden tanır ve okur. Kaynak dosyaya yazmaz; açtığı imajlar geçici klasörde durur ve okuma bitince
 * silinir. Kanal, çağıranındır ve açık kalır.
 */
public final class DosyaOkuyucu {
    static final String PAYLOAD = "payload.bin";
    private static final String METADATA = "META-INF/com/android/metadata";

    private final String ad;
    private final FileChannel kanal;
    private final File gecici;
    private final Iptal iptal;

    /** ad: dosyanın adı; recovery'nin cihazı okunamazsa burada aranır. gecici: imajların açılacağı klasör. */
    public DosyaOkuyucu(String ad, FileChannel kanal, File gecici, Iptal iptal) {
        this.ad = ad;
        this.kanal = kanal;
        this.gecici = gecici;
        this.iptal = iptal;
    }

    /** Dosya hatalarını kullanıcıya gösterilecek iletiye çevirir. */
    static <T> T hatali(Payload.Is<T> is) {
        try {
            return is.yap();
        } catch (Durduran e) {
            throw e;
        } catch (ZipException | EOFException | RuntimeException e) {
            throw new UyumHatasi(Metin.al(Ileti.DOSYA_BOZUK, neden(e)), e);
        } catch (IOException e) {
            // Commons Compress bozuk zip'i düz IOException içinde de bildirir
            for (Throwable n = e.getCause(); n != null; n = n.getCause())
                if (n instanceof ZipException || n instanceof EOFException) throw new UyumHatasi(Metin.al(Ileti.DOSYA_BOZUK, neden(n)), e);
            throw UyumHatasi.ortam(Metin.al(Ileti.DOSYA_OKUNAMADI, neden(e)), e);
        } catch (OutOfMemoryError e) {
            throw UyumHatasi.ortam(Metin.al(Ileti.BELLEK_YOK), e);
        }
    }

    private static String neden(Throwable e) {
        return e.getMessage() == null ? e.getClass().getSimpleName() : e.getMessage();
    }

    // ------------------------------------------------------------------ tanıma

    public DosyaTuru tani() {
        return hatali(() -> {
            Veri b = Veri.dizi(Kanal.basi(akis(), 512));
            if (ImajOkuyucu.vendorBootMu(b)) return DosyaTuru.VENDOR_BOOT;
            if (ImajOkuyucu.androidMi(b)) return DosyaTuru.ANDROID_IMAJI;
            if (b.basi("CrAU")) return DosyaTuru.PAYLOAD;
            if (b.basi("PK"))
                try (ZipFile z = zip()) {
                    if (z.getEntry(PAYLOAD) != null || z.getEntry("boot.img") != null) return DosyaTuru.ROM_PAKETI;
                    return recoveryGirdisi(z) != null ? DosyaTuru.RECOVERY_PAKETI : DosyaTuru.BILINMIYOR;
                }
            if (tarMi(b))
                try (TarArchiveInputStream t = tar()) {
                    return tardaBul(t) != null ? DosyaTuru.RECOVERY_PAKETI : DosyaTuru.BILINMIYOR;
                }
            return DosyaTuru.BILINMIYOR;
        });
    }

    // ------------------------------------------------------------------ ROM

    public RomBilgisi romOku() {
        try (Depo depo = new Depo(gecici, iptal)) {
            return hatali(() -> {
                RomBilgisi r = new RomBilgisi(ad);
                switch (tani()) {
                    case ANDROID_IMAJI:
                        r.boot = ImajOkuyucu.oku(tamami(depo), depo);
                        return r;
                    case PAYLOAD:
                        payloaddanOku(r, depo, this::akis);
                        r.imajlariKaydedilebilir = true;
                        return r;
                    case ROM_PAKETI:
                        try (ZipFile z = zip()) {
                            pakettenOku(r, z, depo);
                        }
                        r.imajlariKaydedilebilir = true;
                        return r;
                    default:
                        throw new UyumHatasi(Metin.al(Ileti.ROM_DEGIL));
                }
            });
        }
    }

    private void pakettenOku(RomBilgisi r, ZipFile z, Depo depo) throws IOException {
        ZipArchiveEntry g = z.getEntry(METADATA);
        if (g != null)
            try (InputStream s = ac(z, g)) {
                metadata(r, new String(Kanal.basi(s, 1 << 20), StandardCharsets.UTF_8));
            }
        ZipArchiveEntry boot = z.getEntry("boot.img");
        if (boot == null) {
            ZipArchiveEntry p = z.getEntry(PAYLOAD);
            payloaddanOku(r, depo, () -> payloadAkisi(z, p));
            return;
        }
        r.boot = ImajOkuyucu.oku(girdi(z, boot, depo), depo);
        ZipArchiveEntry vb = z.getEntry("vendor_boot.img");
        if (r.boot.baslikSurumu >= 4 && vb != null) r.vendorBoot = vendorBootDene(girdi(z, vb, depo), depo);
    }

    static void metadata(RomBilgisi r, String metin) {
        for (String ham : metin.split("\n")) {
            String s = Yazi.kirp(ham), deger = Yazi.kirp(s.substring(s.indexOf('=') + 1));
            if (r.yamaTarihi == null && s.startsWith("post-security-patch-level=")) r.yamaTarihi = deger;
            else if (r.sdk == 0 && s.startsWith("post-sdk-level=")) r.sdk = ImajBilgisi.sayi(deger);
            else if (r.cihazlar.length == 0 && s.startsWith("pre-device=")) {
                List<String> l = new ArrayList<>();
                for (String c : deger.split("[|,]")) if (!Yazi.kirp(c).isEmpty()) l.add(Yazi.kirp(c));
                r.cihazlar = l.toArray(new String[0]);
            }
        }
        if (r.yamaTarihi != null && r.yamaTarihi.isEmpty()) r.yamaTarihi = null;
    }

    /** ac: payload.bin'in baştan başlayan akışı; v4'te modüller için ikinci kez okunur. */
    private void payloaddanOku(RomBilgisi r, Depo depo, Payload.Is<InputStream> ac) throws IOException {
        List<Payload.Bolum> l;
        try (InputStream s = ac.yap()) {
            l = Payload.oku(s, depo, "boot");
        }
        r.bolumler = new ArrayList<>();
        Veri boot = null;
        for (Payload.Bolum b : l) {
            r.bolumler.add(b.ad);
            if (boot == null) boot = b.veri;
        }
        if (boot == null) throw new UyumHatasi(Metin.al(Ileti.PAYLOAD_BOOT_YOK));
        r.boot = ImajOkuyucu.oku(boot, depo);
        if (r.boot.baslikSurumu < 4 || !r.bolumler.contains("vendor_boot")) return;
        try (InputStream s = ac.yap()) {
            l = Payload.oku(s, depo, "vendor_boot", "vendor_dlkm");
        }
        for (Payload.Bolum b : l) {
            if (b.veri == null) continue;
            if (b.ad.equals("vendor_boot")) r.vendorBoot = vendorBootDene(b.veri, depo);
            else r.dlkm = Ext4.moduller(b.veri, iptal);
        }
    }

    /** Recovery'si ayrı bölümde olan cihazlarda vendor_boot'ta prop.default yoktur; bu, ROM'un denetlenmesine engel değildir. */
    private static ImajBilgisi vendorBootDene(Veri v, Depo depo) {
        try {
            return ImajOkuyucu.oku(v, depo);
        } catch (UyumHatasi e) {
            if (e.ortam) throw e;
            return null;
        }
    }

    // ------------------------------------------------------------------ recovery

    public RecoveryBilgisi recoveryOku() {
        try (Depo depo = new Depo(gecici, iptal)) {
            return hatali(() -> {
                RecoveryBilgisi r = new RecoveryBilgisi(ad);
                Veri v;
                switch (tani()) {
                    case ANDROID_IMAJI:
                    case VENDOR_BOOT:
                        v = tamami(depo);
                        break;
                    case RECOVERY_PAKETI:
                        if (tarMi(Veri.dizi(Kanal.basi(akis(), 512))))
                            try (TarArchiveInputStream t = tar()) {
                                TarArchiveEntry e = tardaBul(t);
                                r.icAd = e.getName();
                            }
                        if (r.icAd != null) v = tardanOku(r.icAd, depo);
                        else
                            try (ZipFile z = zip()) {
                                ZipArchiveEntry g = recoveryGirdisi(z);
                                r.icAd = g.getName();
                                v = girdi(z, g, depo);
                            }
                        break;
                    default:
                        throw new UyumHatasi(Metin.al(Ileti.RECOVERY_DEGIL));
                }
                r.imaj = ImajOkuyucu.oku(v, depo);
                return r;
            });
        }
    }

    /** Önce kökteki recovery.img, sonra başlığı ANDROID! ya da VNDRBOOT olan ilk .img. */
    private ZipArchiveEntry recoveryGirdisi(ZipFile z) throws IOException {
        List<ZipArchiveEntry> l = new ArrayList<>();
        int bas = 0;
        for (ZipArchiveEntry e : Collections.list(z.getEntries())) {
            if (e.getName().equalsIgnoreCase("recovery.img")) l.add(bas++, e);
            else if (e.getName().toLowerCase(Locale.ROOT).endsWith(".img")) l.add(e);
        }
        for (ZipArchiveEntry e : l)
            try (InputStream s = ac(z, e)) {
                if (imajMi(Veri.dizi(Kanal.basi(s, 8)))) return e;
            }
        return null;
    }

    private static boolean imajMi(Veri b) {
        return ImajOkuyucu.androidMi(b) || ImajOkuyucu.vendorBootMu(b);
    }

    // ------------------------------------------------------------------ Samsung tar

    private static boolean tarMi(Veri b) {
        return b.boy() >= 262 && b.dilim(257, 5).basi("ustar");
    }

    private TarArchiveInputStream tar() throws IOException {
        return new TarArchiveInputStream(akis());
    }

    /** Odin paketinde recovery.img ya da vendor_boot.img, çıplak ya da .lz4. İmaj olmadığı baytlarından belli olan girdi atlanır. */
    private TarArchiveEntry tardaBul(TarArchiveInputStream t) throws IOException {
        TarArchiveEntry e;
        while ((e = t.getNextEntry()) != null) {
            if (tarAdi(e) == null) continue;
            try (Depo depo = new Depo(gecici, iptal)) {
                if (imajMi(tarImaji(t, e, depo))) return e;
            }
        }
        return null;
    }

    private Veri tardanOku(String icAd, Depo depo) throws IOException {
        try (TarArchiveInputStream t = tar()) {
            TarArchiveEntry e;
            while ((e = t.getNextEntry()) != null) {
                if (!e.getName().equals(icAd) || tarAdi(e) == null) continue;
                Veri v = tarImaji(t, e, depo);
                if (imajMi(v)) return v;
            }
        }
        throw new UyumHatasi(Metin.al(Ileti.RECOVERY_DEGIL));
    }

    /** Aranan girdilerden biriyse küçük harfle dosya adı, değilse null. */
    private static String tarAdi(TarArchiveEntry e) {
        String s = e.getName().toLowerCase(Locale.ROOT);
        s = s.substring(s.lastIndexOf('/') + 1);
        boolean aranan = s.equals("recovery.img") || s.equals("recovery.img.lz4") || s.equals("vendor_boot.img") || s.equals("vendor_boot.img.lz4");
        return aranan && e.isFile() && e.getSize() <= Depo.EN_BUYUK ? s : null;
    }

    private static Veri tarImaji(TarArchiveInputStream t, TarArchiveEntry e, Depo depo) throws IOException {
        Veri v = depo.yaz(e.getSize(), c -> Acici.kopyala(t, c));
        return tarAdi(e).endsWith(".lz4") ? Acici.ac(v, depo) : v;
    }

    // ------------------------------------------------------------------ yardımcılar

    InputStream akis() throws IOException {
        return Kanal.akis(kanal, 0, kanal.size(), iptal);
    }

    @SuppressWarnings("deprecation")   // builder() yalnız yeni sürümlerde var; bu kurucu ikisinde de çalışır
    ZipFile zip() throws IOException {
        return new ZipFile(Kanal.gorunum(kanal, iptal));
    }

    InputStream ac(ZipFile z, ZipArchiveEntry g) throws IOException {
        // Commons Compress yerel başlığın imzasına bakmaz; bozuksa zip'in o bölümü hasarlıdır
        InputStream yerel = Kanal.akis(kanal, g.getLocalHeaderOffset(), 4, iptal);
        if (!Veri.dizi(Kanal.basi(yerel, 4)).basi("PK\3\4")) throw new ZipException(g.getName() + ": local header");
        if (g.getDiskNumberStart() != 0) throw new ZipException(g.getName() + ": split archive");
        int m = g.getMethod();
        if (m != ZipArchiveEntry.STORED && m != ZipArchiveEntry.DEFLATED) throw new ZipException(g.getName() + ": compression method " + m);
        InputStream s = z.getInputStream(g);
        if (s == null) throw new ZipException(g.getName());
        return s;
    }

    /** payload.bin zip'te sıkıştırılmadan durur; o zaman ilgisiz bölümler okunmadan atlanır. */
    InputStream payloadAkisi(ZipFile z, ZipArchiveEntry g) throws IOException {
        InputStream s = ac(z, g);
        if (!dogrudan(g)) return s;
        s.close();
        return Kanal.akis(kanal, g.getDataOffset(), g.getSize(), iptal);
    }

    /** Girdi sıkıştırılmamış mı; o zaman dosyanın içinden istenen yer okunabilir. */
    static boolean dogrudan(ZipArchiveEntry g) {
        return g.getMethod() == ZipArchiveEntry.STORED && g.getDataOffset() > 0;
    }

    /** Dosyanın bir bölümü; birden çok iş parçacığı aynı anda okuyabilir. */
    InputStream akis(long bas, long boy, Iptal i) throws IOException {
        return Kanal.akis(kanal, bas, boy, i);
    }

    Iptal iptal() {
        return iptal;
    }

    long boy() throws IOException {
        return kanal.size();
    }

    /** Çıplak imajın tamamı. */
    private Veri tamami(Depo depo) throws IOException {
        if (kanal.size() > Depo.EN_BUYUK) throw new UyumHatasi(Metin.al(Ileti.COK_BUYUK, ad));
        return depo.yaz(kanal.size(), c -> Acici.kopyala(akis(), c));
    }

    private Veri girdi(ZipFile z, ZipArchiveEntry g, Depo depo) throws IOException {
        if (g.getSize() > Depo.EN_BUYUK) throw new UyumHatasi(Metin.al(Ileti.COK_BUYUK, g.getName()));
        CRC32 crc = new CRC32();
        Veri v = depo.yaz(g.getSize(), c -> {
            byte[] b = new byte[1 << 16];
            long kalan = g.getSize();
            try (InputStream s = ac(z, g)) {
                for (int k; kalan > 0 && (k = s.read(b, 0, (int) Math.min(b.length, kalan))) > 0; kalan -= k) {
                    crc.update(b, 0, k);
                    c.write(b, 0, k);
                }
            }
        });
        if (v.boy() != g.getSize() || crc.getValue() != g.getCrc()) throw new UyumHatasi(Metin.al(Ileti.ZIP_BOZUK, g.getName()));
        return v;
    }
}
