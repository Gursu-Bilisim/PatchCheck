package com.gursubilisim.patchcheck.cekirdek;

import java.io.IOException;
import java.io.InputStream;
import java.security.MessageDigest;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collection;
import java.util.Collections;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicLong;
import java.util.concurrent.atomic.AtomicReference;
import java.util.zip.CRC32;

import org.apache.commons.compress.archivers.zip.ZipArchiveEntry;
import org.apache.commons.compress.archivers.zip.ZipFile;

/**
 * ROM paketindeki imajları listeler ve seçilenleri bir klasöre yazar. İmajlar bellekte toplanmaz: system gibi bölümler
 * 1 GB'tan büyüktür. Önce ".yarim" uzantısıyla yazılır, doğrulanınca asıl adını alır; hata ya da iptal olursa silinir.
 */
public final class ImajKaydedici {
    private static final String YARIM = ".yarim";
    /** Aynı anda açılan parça. Her biri xz sözlüğü kadar bellek ister, bu yüzden çekirdek sayısı kadar değil. */
    private static final int EN_COK_ISCI = 4;

    public interface Ilerleme {
        /** 0-1 arası; herhangi bir iş parçacığından gelir. */
        void oran(double o);
    }

    public static final class Sonuc {
        public final List<String> yazilan = new ArrayList<>();
        /** Aynı adda dosya olduğu için dokunulmayanlar. */
        public final List<String> duran = new ArrayList<>();
    }

    private final DosyaOkuyucu rom;

    public ImajKaydedici(DosyaOkuyucu rom) {
        this.rom = rom;
    }

    // ------------------------------------------------------------------ listeleme

    public List<PaketImaji> listele() {
        return DosyaOkuyucu.hatali(() -> {
            List<PaketImaji> l = new ArrayList<>();
            if (rom.tani() == DosyaTuru.PAYLOAD) payloadListele(rom.akis(), l);
            else
                try (ZipFile z = rom.zip()) {
                    ZipArchiveEntry p = payload(z);
                    if (p != null) payloadListele(rom.payloadAkisi(z, p), l);
                    else for (ZipArchiveEntry g : kokImajlari(z)) l.add(new PaketImaji(adi(g), g.getSize(), false));
                }
            Collections.sort(l, (a, b) -> a.sira() != b.sira() ? Integer.compare(a.sira(), b.sira()) : a.ad.compareTo(b.ad));
            return l;
        });
    }

    private static void payloadListele(InputStream akis, List<PaketImaji> l) throws IOException {
        try (InputStream s = akis) {
            for (Payload.Bolum b : Payload.hatali(() -> Payload.manifest(s)).bolumler) l.add(new PaketImaji(b.ad, b.boy, true));
        }
    }

    /** İmajların alınacağı payload.bin; kökte boot.img varsa imajlar zip'in kendisindedir ve null döner. */
    private static ZipArchiveEntry payload(ZipFile z) {
        return z.getEntry("boot.img") != null ? null : z.getEntry(DosyaOkuyucu.PAYLOAD);
    }

    private static List<ZipArchiveEntry> kokImajlari(ZipFile z) {
        List<ZipArchiveEntry> l = new ArrayList<>();
        for (ZipArchiveEntry g : Collections.list(z.getEntries()))
            if (g.getName().indexOf('/') < 0 && g.getName().toLowerCase(Locale.ROOT).endsWith(".img")) l.add(g);
        return l;
    }

    private static String adi(ZipArchiveEntry g) {
        return g.getName().substring(0, g.getName().length() - 4);
    }

    // ------------------------------------------------------------------ kaydetme

    /** Klasör adı ROM'un adından: iki sürümün boot.img'i karışmasın. */
    public static String altKlasor(String romAdi) {
        int n = romAdi.lastIndexOf('.');
        return (n > 0 ? romAdi.substring(0, n) : romAdi).replaceAll("[\\\\/:*?\"<>|\\p{Cntrl}]", "_") + "-images";
    }

    /**
     * Seçilen imajları yazar. Var olan dosyanın üzerine yazılmaz. payload.bin'deki imaj manifest'teki SHA-256 ile,
     * zip'teki imaj CRC ile doğrulanır.
     */
    public Sonuc kaydet(ImajKlasoru klasor, Collection<String> adlar, Ilerleme ilerleme) {
        return DosyaOkuyucu.hatali(() -> {
            Sonuc r = new Sonuc();
            Set<String> secilen = new LinkedHashSet<>();
            for (String a : adlar) {
                // paketten gelen ad dosya adına dönüşüyor: klasörün dışına çıkmamalı
                if (a.isEmpty() || a.startsWith(".") || !a.equals(a.replaceAll("[\\\\/:*?\"<>|\\p{Cntrl}]", "")))
                    throw new UyumHatasi(Metin.al(Ileti.IMAJ_ADI_GECERSIZ, a));
                if (klasorde(() -> klasor.varMi(a + ".img"))) r.duran.add(a + ".img");
                else secilen.add(a);
            }
            if (secilen.isEmpty()) return r;
            Yazim y = new Yazim(klasor, ilerleme);
            boolean bitti = false;
            try {
                if (rom.tani() == DosyaTuru.PAYLOAD) {
                    try (InputStream s = rom.akis()) {
                        payloadKaydet(s, 0, rom.boy(), secilen, y);
                    }
                } else
                    try (ZipFile z = rom.zip()) {
                        ZipArchiveEntry p = payload(z);
                        if (p == null) zipKaydet(z, secilen, y);
                        else
                            try (InputStream s = rom.payloadAkisi(z, p)) {
                                payloadKaydet(s, DosyaOkuyucu.dogrudan(p) ? p.getDataOffset() : -1, p.getSize(), secilen, y);
                            }
                    }
                klasorde(() -> {
                    y.kapat();
                    return null;
                });
                for (String a : y.dosyalar.keySet()) {
                    rom.iptal().denetle();
                    klasorde(() -> {
                        klasor.adlandir(a + ".img" + YARIM, a + ".img");
                        return null;
                    });
                    r.yazilan.add(a + ".img");
                }
                bitti = true;
            } finally {
                if (!bitti) y.temizle();
            }
            return r;
        });
    }

    /** Klasördeki hata, ROM'un okunamamasıyla karıştırılmaz. */
    private static <T> T klasorde(Payload.Is<T> is) {
        try {
            return is.yap();
        } catch (IOException e) {
            throw UyumHatasi.klasoreYazilamadi(e);
        }
    }

    /** Yazılmakta olan dosyalar ve ilerleme. */
    private static final class Yazim {
        final ImajKlasoru klasor;
        final Map<String, ImajKlasoru.Dosya> dosyalar = new LinkedHashMap<>();
        private final Ilerleme ilerleme;
        private final AtomicLong biten = new AtomicLong();
        private double toplam = 1;

        Yazim(ImajKlasoru klasor, Ilerleme ilerleme) {
            this.klasor = klasor;
            this.ilerleme = ilerleme;
        }

        /** Boş yer ancak klasörde açılmış bir dosyadan öğrenilebilir, bu yüzden ilk dosyadan sonra bakılır. */
        void ac(Map<String, Long> boylar) {
            long gereken = 0;
            for (long b : boylar.values()) gereken += b;
            for (Map.Entry<String, Long> x : boylar.entrySet()) {
                dosyalar.put(x.getKey(), null);   // açılırken hata olursa da silinsin
                ImajKlasoru.Dosya d = klasorde(() -> klasor.olustur(x.getKey() + ".img" + YARIM));
                dosyalar.put(x.getKey(), d);
                long bos = d.bosYer();
                if (dosyalar.size() == 1 && bos >= 0 && bos < gereken)
                    throw UyumHatasi.ortam(Metin.al(Ileti.KLASORDE_YER_YOK, klasor.yer(), Metin.boyut(gereken), Metin.boyut(bos)), null);
            }
        }

        void toplam(double t) {
            toplam = Math.max(1, t);
        }

        void ekle(long n) {
            if (ilerleme != null) ilerleme.oran(Math.min(1, biten.addAndGet(n) / toplam));
        }

        void kapat() throws IOException {
            for (ImajKlasoru.Dosya d : dosyalar.values()) if (d != null) d.close();
        }

        void temizle() {
            for (Map.Entry<String, ImajKlasoru.Dosya> x : dosyalar.entrySet()) {
                try {
                    if (x.getValue() != null) x.getValue().close();
                } catch (IOException e) {
                    // silinecek
                }
                klasor.sil(x.getKey() + ".img" + YARIM);
            }
            klasor.bosKaldiysaSil();
        }
    }

    /**
     * s: payload.bin'in başı. bas: payload.bin'in dosyadaki yeri; zip'te sıkıştırılmışsa -1, o zaman parçalar sırayla açılır.
     */
    private void payloadKaydet(InputStream s, long bas, long boy, Set<String> secilen, Yazim y) throws IOException {
        Payload.Icindekiler ic = Payload.hatali(() -> Payload.manifest(s));
        List<Payload.Bolum> bolumler = Payload.hatali(() -> ic.sec(secilen));
        List<Object[]> isler = new ArrayList<>();   // {Islem, Bolum}
        Map<String, Long> boylar = new LinkedHashMap<>();
        double toplam = 0;
        for (Payload.Bolum p : bolumler) {
            Payload.ozetGerekli(p);
            if (p.boy < 0) throw new UyumHatasi(Metin.al(Ileti.PAYLOAD_OKUNAMADI, p.ad + ": size"));
            boylar.put(p.ad, p.boy);
            // Açma sürenin çoğunu alır; doğrulama okumadan ibarettir ve dörtte bir ağırlıkla sayılır
            toplam += p.boy / 4.0;
            for (Payload.Islem i : p.islemler)
                if (i.verisiVar()) {
                    isler.add(new Object[]{i, p});
                    toplam += i.uzunluk;
                }
        }
        y.toplam(toplam);
        y.ac(boylar);
        for (Payload.Bolum p : bolumler) if (p.boy > 0) y.dosyalar.get(p.ad).yaz(p.boy - 1, new byte[1], 0, 1);   // tam boya getirir
        Collections.sort(isler, (a, b) -> Long.compare(((Payload.Islem) a[0]).yer, ((Payload.Islem) b[0]).yer));

        if (bas < 0) sirayla(s, isler, y);
        else birlikte(bas + ic.veriBasi, bas + boy, isler, y);

        for (Payload.Bolum p : bolumler)
            if (!Arrays.equals(p.ozet, ozet(y.dosyalar.get(p.ad), p.boy, y))) throw new UyumHatasi(Metin.al(Ileti.PAYLOAD_BOZUK));
    }

    private void sirayla(InputStream s, List<Object[]> isler, Yazim y) {
        Payload.hatali(() -> {
            long yer = 0;
            for (Object[] x : isler) {
                Payload.Islem i = (Payload.Islem) x[0];
                Payload.Bolum p = (Payload.Bolum) x[1];
                if (i.yer < yer) throw new IOException("payload data is not in order");
                Kanal.atla(s, i.yer - yer);
                Payload.islemiAc(s, i, p.boy, y.dosyalar.get(p.ad));
                yer = i.yer + i.uzunluk;
                y.ekle(i.uzunluk);
            }
            return null;
        });
    }

    /** Parçalar birbirinden bağımsızdır; her iş parçacığı kendi parçasını dosyadan okur, açar ve yerine yazar. */
    private void birlikte(long veri, long son, List<Object[]> isler, Yazim y) {
        Iptal hatada = new Iptal(rom.iptal());
        AtomicReference<Throwable> hata = new AtomicReference<>();
        ExecutorService e = Executors.newFixedThreadPool(Math.max(1, Math.min(EN_COK_ISCI, Runtime.getRuntime().availableProcessors())));
        for (Object[] x : isler)
            e.execute(() -> {
                Payload.Islem i = (Payload.Islem) x[0];
                Payload.Bolum p = (Payload.Bolum) x[1];
                try {
                    hatada.denetle();
                    Payload.hatali(() -> {
                        Payload.islemiAc(rom.akis(veri + i.yer, Math.max(0, son - veri - i.yer), hatada), i, p.boy, y.dosyalar.get(p.ad));
                        return null;
                    });
                    y.ekle(i.uzunluk);
                } catch (Throwable t) {
                    if (hata.compareAndSet(null, t)) hatada.iste();
                }
            });
        e.shutdown();
        boolean kesildi = false;
        while (true)
            try {
                if (e.awaitTermination(1, TimeUnit.HOURS)) break;
            } catch (InterruptedException z) {
                hatada.iste();   // dosyalar kapanmadan önce hepsi bitmeli
                kesildi = true;
            }
        if (kesildi) Thread.currentThread().interrupt();
        Throwable t = hata.get();
        if (t instanceof Error) throw (Error) t;
        if (t != null) throw (RuntimeException) t;
        hatada.denetle();
    }

    private byte[] ozet(ImajKlasoru.Dosya d, long boy, Yazim y) throws IOException {
        MessageDigest m = Veri.sha256();
        byte[] t = new byte[1 << 20];
        for (long p = 0; p < boy; ) {
            rom.iptal().denetle();
            int k = d.oku(p, t);
            if (k <= 0) break;
            m.update(t, 0, k);
            p += k;
            y.ekle(k / 4);
        }
        return m.digest();
    }

    private void zipKaydet(ZipFile z, Set<String> secilen, Yazim y) throws IOException {
        Map<String, ZipArchiveEntry> g = new HashMap<>();
        Map<String, Long> boylar = new LinkedHashMap<>();
        long toplam = 0;
        for (ZipArchiveEntry x : kokImajlari(z))
            if (secilen.contains(adi(x)) && !g.containsKey(adi(x))) {
                g.put(adi(x), x);
                boylar.put(adi(x), x.getSize());
                toplam += x.getSize();
            }
        y.toplam(toplam);
        y.ac(boylar);
        byte[] t = new byte[1 << 16];
        for (String ad : boylar.keySet()) {
            ZipArchiveEntry x = g.get(ad);
            CRC32 crc = new CRC32();
            long n = 0;
            try (InputStream s = rom.ac(z, x)) {
                for (int k; (k = s.read(t, 0, t.length)) > 0; n += k) {
                    rom.iptal().denetle();
                    y.dosyalar.get(ad).yaz(n, t, 0, k);
                    crc.update(t, 0, k);
                    y.ekle(k);
                }
            }
            if (n != x.getSize() || crc.getValue() != x.getCrc()) throw new UyumHatasi(Metin.al(Ileti.ZIP_BOZUK, x.getName()));
        }
    }
}
