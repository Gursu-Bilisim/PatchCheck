package com.gursubilisim.patchcheck.cekirdek;

import static com.gursubilisim.patchcheck.cekirdek.OkumaTesti.birlestir;
import static com.gursubilisim.patchcheck.cekirdek.OkumaTesti.ic;
import static com.gursubilisim.patchcheck.cekirdek.OkumaTesti.sayi;
import static com.gursubilisim.patchcheck.cekirdek.OkumaTesti.sikistir;
import static com.gursubilisim.patchcheck.cekirdek.OkumaTesti.zip;
import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;
import static org.junit.Assert.fail;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.RandomAccessFile;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.Arrays;
import java.util.Collections;
import java.util.List;

import org.apache.commons.compress.compressors.bzip2.BZip2CompressorOutputStream;
import org.junit.Before;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;
import org.tukaani.xz.LZMA2Options;
import org.tukaani.xz.XZOutputStream;

/** ROM'dan imaj kaydetme; Windows uygulamasının aynı adlı testlerinin karşılığı. */
public class ImajKaydediciTesti {
    private static final int BLOK = 4096;

    @Rule
    public final TemporaryFolder gecici = new TemporaryFolder();
    private File hedef;
    private byte[] kucuk, buyuk;
    private double sonOran;

    @Before
    public void hazirla() {
        hedef = new File(gecici.getRoot(), "rom-images");
        byte[] v = OkumaTesti.veri();
        kucuk = Arrays.copyOf(v, BLOK);
        buyuk = Arrays.copyOf(v, 600 * BLOK);
        Arrays.fill(buyuk, 40 * BLOK, 60 * BLOK, (byte) 0);
    }

    /** Sıradan klasör; bos: bildirilecek boş yer. */
    private static final class DiskKlasoru implements ImajKlasoru {
        private final File k;
        private final long bos;
        private boolean actik;

        DiskKlasoru(File k, long bos) {
            this.k = k;
            this.bos = bos;
        }

        @Override
        public boolean varMi(String ad) {
            return new File(k, ad).exists();
        }

        @Override
        public Dosya olustur(String ad) throws IOException {
            if (!k.exists()) actik = k.mkdir();
            sil(ad);
            RandomAccessFile f = new RandomAccessFile(new File(k, ad), "rw");
            return new Dosya(f.getChannel(), f.getChannel()) {
                @Override
                public long bosYer() {
                    return bos;
                }

                @Override
                public void close() throws IOException {
                    f.close();
                }
            };
        }

        @Override
        public void adlandir(String eski, String yeni) throws IOException {
            if (!new File(k, eski).renameTo(new File(k, yeni))) throw new IOException(yeni);
        }

        @Override
        public void sil(String ad) {
            new File(k, ad).delete();
        }

        @Override
        public void bosKaldiysaSil() {
            if (actik) k.delete();   // doluysa silinmez
        }

        @Override
        public String yer() {
            return k.getName();
        }
    }

    /** Her bölüm 8 blokluk parçalara ayrılır; sıfırlar, ham, xz ve bzip2 dönüşümlü. */
    private static byte[] payload(Object... adVeVeri) throws IOException {
        ByteArrayOutputStream veri = new ByteArrayOutputStream();
        byte[] m = sayi(3, BLOK);
        int tur = 0;
        for (int b = 0; b < adVeVeri.length; b += 2) {
            byte[] d = (byte[]) adVeVeri[b + 1], isler = new byte[0];
            for (int i = 0; i < d.length; i += 8 * BLOK) {
                byte[] p = Arrays.copyOfRange(d, i, Math.min(d.length, i + 8 * BLOK));
                byte[] yer = ic(6, sayi(1, i / BLOK), sayi(2, p.length / BLOK));
                if (Arrays.equals(p, new byte[p.length])) {
                    isler = birlestir(isler, ic(8, sayi(1, 6), yer));
                    continue;
                }
                int t = new int[]{0, 8, 1}[tur++ % 3];
                byte[] c = t == 0 ? p : t == 8 ? sikistir(p, o -> new XZOutputStream(o, new LZMA2Options(1))) : sikistir(p, BZip2CompressorOutputStream::new);
                isler = birlestir(isler, ic(8, sayi(1, t), sayi(2, veri.size()), sayi(3, c.length), yer));
                veri.write(c);
            }
            m = birlestir(m, ic(13, ic(1, ((String) adVeVeri[b]).getBytes(StandardCharsets.UTF_8)),
                    ic(7, sayi(1, d.length), ic(2, Veri.sha256().digest(d))), isler));
        }
        byte[] bas = ByteBuffer.allocate(24).put("CrAU".getBytes(StandardCharsets.US_ASCII)).putLong(2).putLong(m.length).putInt(3).array();
        return birlestir(bas, m, new byte[3], veri.toByteArray());
    }

    private File yaz(String ad, byte[] d) throws IOException {
        File f = new File(gecici.getRoot(), ad);
        try (FileOutputStream o = new FileOutputStream(f)) {
            o.write(d);
        }
        return f;
    }

    private static List<PaketImaji> listele(File rom) throws IOException {
        try (FileInputStream s = new FileInputStream(rom)) {
            return new ImajKaydedici(new DosyaOkuyucu(rom.getName(), s.getChannel(), rom.getParentFile(), new Iptal())).listele();
        }
    }

    private ImajKaydedici.Sonuc kaydet(File rom, long bos, Iptal iptal, String... adlar) throws IOException {
        try (FileInputStream s = new FileInputStream(rom)) {
            return new ImajKaydedici(new DosyaOkuyucu(rom.getName(), s.getChannel(), rom.getParentFile(), iptal))
                    .kaydet(new DiskKlasoru(hedef, bos), Arrays.asList(adlar), o -> {
                        synchronized (this) {
                            sonOran = Math.max(sonOran, o);
                        }
                    });
        }
    }

    private Ileti hata(File rom, long bos, String... adlar) throws IOException {
        try {
            kaydet(rom, bos, new Iptal(), adlar);
            return null;
        } catch (UyumHatasi e) {
            return e.ileti.kimlik();
        }
    }

    private void icerik(String ad, byte[] beklenen) throws IOException {
        assertArrayEquals(ad, beklenen, Files.readAllBytes(new File(hedef, ad).toPath()));
    }

    @Test
    public void liste() throws Exception {
        File rom = yaz("k.bin", payload("abl", kucuk, "system", buyuk, "vbmeta", kucuk, "boot", kucuk));
        StringBuilder s = new StringBuilder();
        for (PaketImaji i : listele(rom))
            s.append(i.ad).append(i.onerilen() ? "+ " : " ").append(Metin.boyut(i.boyut).yaz(Ortam.kaynak("tr"))).append(' ').append(i.aciklama().yaz(Ortam.kaynak("tr"))).append('\n');
        assertEquals("boot+ 4 KB Çekirdek\nvbmeta+ 4 KB Doğrulanmış açılış\nsystem 2,3 MB Sistem bölümü\nabl 4 KB Cihaz yazılımı\n", s.toString());
    }

    @Test
    public void boyutlar() throws Exception {
        Metin.Kaynak tr = Ortam.kaynak("tr"), en = Ortam.kaynak("");
        assertEquals("96 MB", Metin.boyut(96L << 20).yaz(tr));
        assertEquals("1,8 GB", Metin.boyut(1932735283L).yaz(tr));
        assertEquals("1.8 GB", Metin.boyut(1932735283L).yaz(en));
        assertEquals("1 KB", Metin.boyut(3).yaz(tr));
    }

    @Test
    public void secilenYazilir() throws IOException {
        byte[] p = payload("boot", kucuk, "system", buyuk, "abl", kucuk);
        // çıplak, zip'te sıkıştırılmadan ve sıkıştırılmış: üçü ayrı yoldan okunur
        File[] romlar = {yaz("a.bin", p), depolanmis("a.zip", p), yaz("b.zip", zip("payload.bin", p))};
        for (File rom : romlar) {
            sonOran = 0;
            ImajKaydedici.Sonuc r = kaydet(rom, -1, new Iptal(), "system", "boot");
            assertEquals(Arrays.asList("system.img", "boot.img"), sirali(r.yazilan));
            assertEquals(2, hedef.list().length);
            icerik("system.img", buyuk);
            icerik("boot.img", kucuk);
            assertTrue(rom + " " + sonOran, sonOran > 0.99);

            // var olanın üzerine yazılmaz
            yazdir(new File(hedef, "boot.img"), new byte[]{1});
            r = kaydet(rom, -1, new Iptal(), "boot", "abl");
            assertEquals(Collections.singletonList("boot.img"), r.duran);
            assertEquals(Collections.singletonList("abl.img"), r.yazilan);
            icerik("boot.img", new byte[]{1});
            for (File f : hedef.listFiles()) assertTrue(f.delete());
            assertTrue(hedef.delete());
        }
    }

    private static List<String> sirali(List<String> l) {
        Collections.sort(l, Collections.reverseOrder());
        return l;
    }

    private static void yazdir(File f, byte[] d) throws IOException {
        try (FileOutputStream o = new FileOutputStream(f)) {
            o.write(d);
        }
    }

    private File depolanmis(String ad, byte[] d) throws IOException {
        ByteArrayOutputStream o = new ByteArrayOutputStream();
        try (java.util.zip.ZipOutputStream z = new java.util.zip.ZipOutputStream(o)) {
            java.util.zip.ZipEntry e = new java.util.zip.ZipEntry("payload.bin");
            java.util.zip.CRC32 c = new java.util.zip.CRC32();
            c.update(d);
            e.setMethod(java.util.zip.ZipEntry.STORED);
            e.setSize(d.length);
            e.setCrc(c.getValue());
            z.putNextEntry(e);
            z.write(d);
        }
        return yaz(ad, o.toByteArray());
    }

    @Test
    public void hatadaIzKalmaz() throws IOException {
        byte[] p = payload("boot", kucuk, "system", buyuk);
        p[p.length - 200] ^= 1;
        Ileti i = hata(yaz("k.bin", p), -1, "boot", "system");
        assertTrue(String.valueOf(i), i == Ileti.PAYLOAD_BOZUK || i == Ileti.PAYLOAD_OKUNAMADI);
        assertFalse(hedef.exists());

        assertEquals(Ileti.PAYLOAD_EKSIK, hata(yaz("k.bin", Arrays.copyOf(p, p.length / 2)), -1, "system"));
        assertFalse(hedef.exists());

        assertEquals(Ileti.KLASORDE_YER_YOK, hata(yaz("k.bin", payload("system", buyuk)), 1000, "system"));
        assertFalse(hedef.exists());

        // klasör önceden vardıysa ve içinde dosya varsa durur, yarım dosya kalmaz
        assertTrue(hedef.mkdir());
        yazdir(new File(hedef, "not.txt"), kucuk);
        hata(yaz("k.bin", p), -1, "boot", "system");
        assertArrayEquals(new String[]{"not.txt"}, hedef.list());
    }

    @Test
    public void iptaldeIzKalmaz() throws IOException {
        Iptal iptal = new Iptal();
        iptal.iste();
        try {
            kaydet(yaz("k.bin", payload("system", buyuk)), -1, iptal, "system");
            fail();
        } catch (IptalEdildi e) {
            assertFalse(hedef.exists());
        }
    }

    @Test
    public void aOnlyZip() throws IOException {
        File rom = yaz("k.zip", zip("boot.img", kucuk, "recovery.img", buyuk, "alt/gizli.img", kucuk, "a.txt", kucuk));
        List<PaketImaji> l = listele(rom);
        assertEquals("boot recovery", l.get(0).ad + " " + l.get(1).ad);
        assertEquals(2, l.size());
        kaydet(rom, -1, new Iptal(), "recovery");
        assertArrayEquals(new String[]{"recovery.img"}, hedef.list());
        icerik("recovery.img", buyuk);
    }

    @Test
    public void gecersizAdlar() throws IOException {
        for (String ad : new String[]{"../kacak", "a\\b", ".gizli", "a:b", ""})
            assertEquals(ad, Ileti.IMAJ_ADI_GECERSIZ, hata(yaz("k.bin", payload(ad, kucuk)), -1, ad));
        assertEquals("lineage-24.0-20261226-nightly-bramble-signed-images", ImajKaydedici.altKlasor("lineage-24.0-20261226-nightly-bramble-signed.zip"));
        assertEquals("a_b-images", ImajKaydedici.altKlasor("a/b.zip"));
    }
}
