package com.gursubilisim.patchcheck.cekirdek;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;
import static org.junit.Assert.fail;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.OutputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.Arrays;
import java.util.List;
import java.util.Random;
import java.util.zip.GZIPOutputStream;
import java.util.zip.ZipEntry;
import java.util.zip.ZipFile;
import java.util.zip.ZipOutputStream;

import org.apache.commons.compress.archivers.tar.TarArchiveEntry;
import org.apache.commons.compress.archivers.tar.TarArchiveOutputStream;
import org.apache.commons.compress.compressors.bzip2.BZip2CompressorOutputStream;
import org.apache.commons.compress.compressors.lz4.BlockLZ4CompressorOutputStream;
import org.apache.commons.compress.compressors.lz4.FramedLZ4CompressorOutputStream;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;
import org.tukaani.xz.LZMA2Options;
import org.tukaani.xz.LZMAOutputStream;
import org.tukaani.xz.XZ;
import org.tukaani.xz.XZOutputStream;

/** Ortak örneklerin kapsamadığı okuma durumları: sıkıştırma türleri, paket biçimleri, bozuk yazılar, iptal. */
public class OkumaTesti {
    @Rule
    public final TemporaryFolder klasor = new TemporaryFolder();

    interface Sikistirici {
        OutputStream ac(OutputStream o) throws IOException;
    }

    static byte[] sikistir(byte[] d, Sikistirici s) throws IOException {
        ByteArrayOutputStream o = new ByteArrayOutputStream();
        try (OutputStream c = s.ac(o)) {
            c.write(d);
        }
        return o.toByteArray();
    }

    static byte[] birlestir(byte[]... l) throws IOException {
        ByteArrayOutputStream o = new ByteArrayOutputStream();
        for (byte[] b : l) o.write(b);
        return o.toByteArray();
    }

    private static byte[] le(int... l) {
        ByteBuffer b = ByteBuffer.allocate(l.length * 4).order(ByteOrder.LITTLE_ENDIAN);
        for (int x : l) b.putInt(x);
        return b.array();
    }

    /** Tekrarlı ve rastgele bölümleri olan 3 MB: LZ4 penceresinin birkaç katı. */
    static byte[] veri() {
        byte[] d = new byte[3 << 20];
        Random r = new Random(1);
        for (int i = 0; i < d.length; ) {
            int n = Math.min(1 + r.nextInt(70000), d.length - i);
            if (i > 70000 && r.nextBoolean()) for (int k = 0, g = 1 + r.nextInt(65535); k < n; k++) d[i + k] = d[i + k - g];
            else if (r.nextBoolean()) for (int k = 0; k < n; k++) d[i + k] = (byte) r.nextInt();
            i += n;
        }
        return d;
    }

    private byte[] ac(byte[] d) throws IOException {
        try (Depo depo = new Depo(klasor.getRoot(), new Iptal())) {
            Veri v = Acici.ac(Veri.dizi(d), depo);
            return v.al(0, v.boy());
        }
    }

    // ------------------------------------------------------------------ sıkıştırma

    @Test
    public void lz4() throws IOException {
        byte[] d = veri(), yari1 = Arrays.copyOf(d, 1 << 20), yari2 = Arrays.copyOfRange(d, 1 << 20, d.length);
        // Commons Compress bağlı blokları bozuk yazıyor (asıl lz4 de açmıyor), o durum aşağıda elle kurulur
        for (FramedLZ4CompressorOutputStream.BlockSize b : FramedLZ4CompressorOutputStream.BlockSize.values())
            for (boolean ozet : new boolean[]{true, false}) {
                FramedLZ4CompressorOutputStream.Parameters p = new FramedLZ4CompressorOutputStream.Parameters(b, true, ozet, false);
                assertArrayEquals(b + " " + ozet, d, ac(sikistir(d, o -> new FramedLZ4CompressorOutputStream(o, p))));
            }
        byte[] b1 = sikistir(yari1, BlockLZ4CompressorOutputStream::new), b2 = sikistir(yari2, BlockLZ4CompressorOutputStream::new);
        byte[] legacy = birlestir(le(0x184C2102, b1.length), b1, le(b2.length), b2);
        assertArrayEquals(d, ac(legacy));
        // çekirdek derlemesinin sona eklediği boy
        assertArrayEquals(d, ac(birlestir(legacy, le(d.length))));
    }

    @Test
    public void lz4OncekiBlogaBasvurur() throws IOException {
        byte[] ham = Arrays.copyOf(veri(), 65536);
        // ikinci blok: 1 düz bayt, 65535 geriden 19+255+10 bayt, sonra 5 düz bayt
        byte[] blok = {0x1F, 'x', (byte) 0xFF, (byte) 0xFF, (byte) 0xFF, 10, 0x50, 'a', 'b', 'c', 'd', 'e'};
        byte[] f = birlestir(le(0x184D2204), new byte[]{0x40, 0x40, 0}, le(0x80000000 | ham.length), ham, le(blok.length), blok, le(0));
        byte[] beklenen = birlestir(ham, new byte[]{'x'}, Arrays.copyOfRange(ham, 2, 2 + 284), new byte[]{'a', 'b', 'c', 'd', 'e'});
        assertArrayEquals(beklenen, ac(f));
    }

    @Test
    public void lzmaGzipVeHam() throws IOException {
        byte[] d = veri();
        assertArrayEquals(d, ac(sikistir(d, o -> new LZMAOutputStream(o, new LZMA2Options(), -1))));
        assertArrayEquals(d, ac(sikistir(d, o -> new LZMAOutputStream(o, new LZMA2Options(), d.length))));
        byte[] g = sikistir(d, GZIPOutputStream::new);
        assertArrayEquals(d, ac(g));
        assertArrayEquals("arkasına eklenmiş DTB", d, ac(birlestir(g, le(0xEDFE0DD0, 1, 2, 3))));
        assertArrayEquals("art arda iki gzip", birlestir(d, d), ac(birlestir(g, g)));
        assertArrayEquals(d, ac(d));
        g[g.length / 2] ^= 1;
        try {
            ac(g);
            fail("bozuk gzip açıldı");
        } catch (IOException e) {
            // beklenen
        }
    }

    // ------------------------------------------------------------------ eksik imaj

    private static byte[] imaj(String imza, int boy, int... ofsetVeDeger) {
        ByteBuffer b = ByteBuffer.allocate(boy).order(ByteOrder.LITTLE_ENDIAN).put(imza.getBytes(StandardCharsets.US_ASCII));
        for (int i = 0; i < ofsetVeDeger.length; i += 2) b.putInt(ofsetVeDeger[i], ofsetVeDeger[i + 1]);
        return b.array();
    }

    /** Bölümlerin yerini doldurur; sıfır olan bölüm eksik sayılır. */
    private static byte[] dolu(byte[] d, int bas) {
        Arrays.fill(d, bas, d.length, (byte) 0xD7);
        return d;
    }

    /** İmaj okunursa null, okunmazsa hatanın kimliği. */
    private Ileti hata(byte[] d) throws IOException {
        try (Depo depo = new Depo(klasor.getRoot(), new Iptal())) {
            ImajOkuyucu.oku(Veri.dizi(d), depo);
            return null;
        } catch (UyumHatasi e) {
            return e.ileti.kimlik();
        }
    }

    /** Her başlık sürümünde son bölümün son baytı: varsa imaj tam, yoksa eksik. Bölümler sayfa başında durur. */
    @Test
    public void bolumlerDosyayaSigmali() throws IOException {
        int s = 4096;
        // çekirdek ve ramdisk birer sayfadan kısa, ardından sınanan bölüm: 100 bayt
        int[][] boot = {{24, 0}, {40, 0}, {1632, 1}, {1632, 2}, {1648, 2}};   // second, Samsung DT, recovery_dtbo, DTB
        for (int[] b : boot) {
            int surum = b[0] == 40 ? 100 : b[1];
            byte[] d = dolu(imaj("ANDROID!", 3 * s + 100, 8, 10, 16, 200, 36, s, 40, surum, b[0], 100), s);
            assertNull("ofset " + b[0], hata(d));
            assertEquals("ofset " + b[0], Ileti.BOLUM_SIGMIYOR, hata(Arrays.copyOf(d, d.length - 1)));
            Arrays.fill(d, 3 * s, d.length - 1, (byte) 0);
            assertNull("ofset " + b[0] + ", tek bayt dolu", hata(d));
            d[d.length - 1] = 0;
            assertEquals("ofset " + b[0], Ileti.BOLUM_SIFIR, hata(d));
        }
        for (int surum = 3; surum <= 4; surum++) {   // v3'te imza alanı yoktur, oradaki değer bakılmadan geçilir
            byte[] d = dolu(imaj("ANDROID!", 3 * s + 100, 8, 10, 12, 200, 40, surum, 1580, 100), s);
            Arrays.fill(d, 3 * s, d.length, (byte) 0);   // imza sıfır olabilir
            assertNull("boot v" + surum, hata(d));
            assertEquals("boot v" + surum, surum == 4 ? Ileti.BOLUM_SIGMIYOR : null, hata(Arrays.copyOf(d, d.length - 1)));
            Arrays.fill(d, 2 * s, 3 * s, (byte) 0);
            assertEquals("boot v" + surum, Ileti.BOLUM_SIFIR, hata(d));
        }
        // sayfa 0 ise denetim atlanır; işaretsiz boylar taşmaz
        assertNull(hata(imaj("ANDROID!", s, 8, 1 << 30, 40, 2)));
        assertEquals(Ileti.BOLUM_SIGMIYOR, hata(imaj("ANDROID!", 3 * s, 8, -1, 16, 200, 36, s)));
        for (int o : new int[]{2100, 2124}) {   // DTB, bootconfig; ramdisk cpio değil
            byte[] d = dolu(imaj("VNDRBOOT", 2 * s + 100, 8, 4, 12, s, 24, 200, 2096, 2128, o, 100), s);
            assertEquals("ofset " + o, Ileti.VENDOR_BOOT_RAMDISK, hata(d));
            assertEquals("ofset " + o, Ileti.BOLUM_SIGMIYOR, hata(Arrays.copyOf(d, d.length - 1)));
        }
        assertEquals(Ileti.IMAJ_EKSIK, hata(imaj("VNDRBOOT", s, 8, 3, 12, s)));
    }

    private static byte[] cpio(String ad, String icerik) {
        String b = String.format("070701%08x%08x%032x%08x%032x%08x%08x", 1, 0x8000, 0, icerik.length(), 0, ad.length() + 1, 0);
        StringBuilder s = new StringBuilder(b).append(ad).append('\0');
        while (s.length() % 4 != 0) s.append('\0');
        s.append(icerik);
        while (s.length() % 4 != 0) s.append('\0');
        return s.toString().getBytes(StandardCharsets.US_ASCII);
    }

    /** Ramdisk hangi baytta kesilirse kesilsin hüküm verilmez; sıkıştırması hata vermese de. */
    @Test
    public void yarimRamdisk() throws IOException {
        byte[] prop = cpio("prop.default", "ro.product.device=tucana\n"), son = cpio("TRAILER!!!", ""), r = birlestir(prop, son);
        int s = 4096;
        for (int n = 1; n <= r.length; n++) {
            byte[] d = imaj("ANDROID!", s + r.length, 16, n, 36, s);
            System.arraycopy(r, 0, d, s, n);
            // son kaydın adından sonraki hizalama aranmaz
            assertEquals("bayt " + n, n < prop.length + 110 + 11 ? Ileti.RAMDISK_YARIM : null, hata(d));
        }
        // tanınmayan veri: bir kayıt başlığından kısaysa yarım, değilse hata değil
        assertEquals(Ileti.RAMDISK_YARIM, hata(dolu(imaj("ANDROID!", s + 200, 16, 109, 36, s), s)));
        assertNull(hata(dolu(imaj("ANDROID!", s + 200, 16, 110, 36, s), s)));
        byte[] ara = birlestir(prop, "0707".getBytes(StandardCharsets.US_ASCII), new byte[200]), d = imaj("ANDROID!", s + ara.length, 16, ara.length, 36, s);
        System.arraycopy(ara, 0, d, s, ara.length);
        assertEquals(Ileti.RAMDISK_YARIM, hata(d));
        byte[] g = sikistir(r, GZIPOutputStream::new);
        g[g.length - 6] ^= 1;   // CRC
        d = imaj("ANDROID!", s + g.length, 16, g.length, 36, s);
        System.arraycopy(g, 0, d, s, g.length);
        assertEquals(Ileti.RAMDISK_ACILAMADI, hata(d));
    }

    // ------------------------------------------------------------------ paketler

    private static File ornek(String yol) {
        return new File(Ortam.ortak(), "sahte-ornekler/" + yol);
    }

    private static byte[] oku(File f) throws IOException {
        return Files.readAllBytes(f.toPath());
    }

    private File yaz(String ad, byte[] d) throws IOException {
        File f = new File(klasor.newFolder(), ad);
        try (FileOutputStream o = new FileOutputStream(f)) {
            o.write(d);
        }
        return f;
    }

    private DosyaTuru tani(File f) throws IOException {
        return Ortam.ac(f, klasor.newFolder(), DosyaOkuyucu::tani);
    }

    static byte[] zip(Object... adVeIcerik) throws IOException {
        ByteArrayOutputStream o = new ByteArrayOutputStream();
        try (ZipOutputStream z = new ZipOutputStream(o)) {
            for (int i = 0; i < adVeIcerik.length; i += 2) {
                z.putNextEntry(new ZipEntry((String) adVeIcerik[i]));
                z.write((byte[]) adVeIcerik[i + 1]);
            }
        }
        return o.toByteArray();
    }

    private static byte[] tar(Object... adVeIcerik) throws IOException {
        ByteArrayOutputStream o = new ByteArrayOutputStream();
        try (TarArchiveOutputStream t = new TarArchiveOutputStream(o)) {
            for (int i = 0; i < adVeIcerik.length; i += 2) {
                TarArchiveEntry e = new TarArchiveEntry((String) adVeIcerik[i]);
                e.setSize(((byte[]) adVeIcerik[i + 1]).length);
                t.putArchiveEntry(e);
                t.write((byte[]) adVeIcerik[i + 1]);
                t.closeArchiveEntry();
            }
        }
        return o.toByteArray();
    }

    @Test
    public void tanima() throws IOException {
        byte[] rec = oku(ornek("25/recovery.img"));
        assertEquals(DosyaTuru.ROM_PAKETI, tani(ornek("01/rom.zip")));
        assertEquals(DosyaTuru.ROM_PAKETI, tani(ornek("25/rom.zip")));
        assertEquals(DosyaTuru.PAYLOAD, tani(ornek("47/payload.bin")));
        assertEquals(DosyaTuru.VENDOR_BOOT, tani(ornek("01/recovery.img")));
        assertEquals(DosyaTuru.ANDROID_IMAJI, tani(ornek("25/recovery.img")));
        assertEquals(DosyaTuru.RECOVERY_PAKETI, tani(yaz("a.zip", zip("recovery.img", rec))));
        assertEquals(DosyaTuru.BILINMIYOR, tani(yaz("a.zip", zip("a.img", new byte[9]))));
        assertEquals(DosyaTuru.BILINMIYOR, tani(yaz("a.tar", tar("a.img", rec))));
        assertEquals(DosyaTuru.BILINMIYOR, tani(yaz("bos", new byte[0])));
    }

    @Test
    public void recoveryPaketleri() throws IOException {
        byte[] rec = oku(ornek("25/recovery.img"));
        byte[] lz4 = sikistir(rec, FramedLZ4CompressorOutputStream::new);
        File[] l = {
                yaz("fox.zip", zip("META-INF/x", new byte[3], "bos.img", new byte[20], "alt/fox.img", rec)),
                yaz("fox.zip", zip("once.img", oku(ornek("01/recovery.img")), "recovery.img", rec)),
                yaz("AP.tar.md5", birlestir(tar("boot.img", new byte[5000], "recovery.img.lz4", lz4), "0123  AP.tar\n".getBytes(StandardCharsets.US_ASCII))),
                yaz("a.tar", tar("recovery.img", rec))};
        for (File f : l) {
            RecoveryBilgisi r = Ortam.ac(f, klasor.newFolder(), DosyaOkuyucu::recoveryOku);
            assertEquals(f.getName(), "tucana", r.imaj.cihaz);
            assertTrue(f.getName(), r.icAd != null);
        }
    }

    @Test
    public void sikistirilmisPayload() throws Exception {
        byte[] p, m;
        try (ZipFile z = new ZipFile(ornek("12/rom.zip"))) {
            p = hepsi(z, "payload.bin");
            m = hepsi(z, "META-INF/com/android/metadata");
        }
        File rom = yaz("rom.zip", zip("META-INF/com/android/metadata", m, "payload.bin", p));   // ZipOutputStream sıkıştırır
        RomBilgisi r = Ortam.ac(rom, klasor.newFolder(), DosyaOkuyucu::romOku);
        RecoveryBilgisi c = Ortam.ac(ornek("12/recovery.img"), klasor.newFolder(), DosyaOkuyucu::recoveryOku);
        assertEquals(HukumKodu.Uyar, HukumVerici.ver(r, c, Ortam.tablolar()).kod);
    }

    private static byte[] hepsi(ZipFile z, String ad) throws IOException {
        ByteArrayOutputStream o = new ByteArrayOutputStream();
        Acici.kopyala(z.getInputStream(z.getEntry(ad)), o);
        return o.toByteArray();
    }

    // ------------------------------------------------------------------ payload.bin

    static byte[] varint(long n) {
        ByteArrayOutputStream o = new ByteArrayOutputStream();
        for (; n > 127; n >>>= 7) o.write((int) (n & 127 | 128));
        o.write((int) n);
        return o.toByteArray();
    }

    static byte[] sayi(int alan, long n) throws IOException {
        return birlestir(varint(alan << 3), varint(n));
    }

    static byte[] ic(int alan, byte[]... l) throws IOException {
        byte[] d = birlestir(l);
        return birlestir(varint(alan << 3 | 2), varint(d.length), d);
    }

    @Test
    public void payloadIslemleri() throws IOException {
        byte[] d = Arrays.copyOf(veri(), 5 * 4096);
        Arrays.fill(d, 3 * 4096, 4 * 4096, (byte) 0);
        byte[] ham = Arrays.copyOf(d, 4096);
        byte[] xz = sikistir(birlestir(Arrays.copyOfRange(d, 4 * 4096, 5 * 4096), Arrays.copyOfRange(d, 4096, 2 * 4096)),
                o -> new XZOutputStream(o, new LZMA2Options(), XZ.CHECK_NONE));
        byte[] bz = sikistir(Arrays.copyOfRange(d, 2 * 4096, 3 * 4096), BZip2CompressorOutputStream::new);
        byte[] m = birlestir(sayi(3, 4096), ic(13, ic(1, "x".getBytes(StandardCharsets.US_ASCII)),
                ic(7, sayi(1, d.length), ic(2, Veri.sha256().digest(d))),
                ic(8, sayi(1, 0), sayi(2, 0), sayi(3, ham.length), ic(6, sayi(1, 0), sayi(2, 1))),
                // iki parçalı hedef: önce son blok, sonra ikinci blok
                ic(8, sayi(1, 8), sayi(2, ham.length), sayi(3, xz.length), ic(6, sayi(1, 4), sayi(2, 1)), ic(6, sayi(1, 1), sayi(2, 1))),
                ic(8, sayi(1, 1), sayi(2, ham.length + xz.length), sayi(3, bz.length), ic(6, sayi(1, 2), sayi(2, 1))),
                ic(8, sayi(1, 6), ic(6, sayi(1, 3), sayi(2, 1)))));
        byte[] bas = ByteBuffer.allocate(24).put("CrAU".getBytes(StandardCharsets.US_ASCII)).putLong(2).putLong(m.length).putInt(0).array();
        byte[] p = birlestir(bas, m, ham, xz, bz);
        try (Depo depo = new Depo(klasor.getRoot(), new Iptal())) {
            List<Payload.Bolum> l = Payload.oku(new ByteArrayInputStream(p), depo, "x");
            assertArrayEquals(d, l.get(0).veri.al(0, d.length));
            assertNull(Payload.oku(new ByteArrayInputStream(p), depo, "y").get(0).veri);
            p[p.length - bz.length - 5] ^= 1;
            try {
                Payload.oku(new ByteArrayInputStream(p), depo, "x");
                fail("bozuk payload okundu");
            } catch (UyumHatasi e) {
                assertFalse(e.ortam);
            }
        }
    }

    // ------------------------------------------------------------------ öteki

    @Test
    public void metadataDenetimKarakteriniAtmaz() {
        RomBilgisi r = new RomBilgisi("a");
        DosyaOkuyucu.metadata(r, "pre-device= umi | tucana\u0001\r\npost-sdk-level=37\r\npost-security-patch-level=\n");
        assertArrayEquals(new String[]{"umi", "tucana\u0001"}, r.cihazlar);
        assertEquals(37, r.sdk);
        assertNull(r.yamaTarihi);
    }

    @Test
    public void aramaParcaSiniriniAsar() {
        byte[] d = new byte[200000], desen = "clang version ".getBytes(StandardCharsets.US_ASCII);
        for (int yer : new int[]{0, 65530, 65536, 131065, d.length - desen.length}) {
            Arrays.fill(d, (byte) 'c');
            System.arraycopy(desen, 0, d, yer, desen.length);
            assertEquals(yer, Veri.dizi(d).bul(desen, 0, d.length));
            assertEquals(-1, Veri.dizi(d).bul(desen, yer + 1, d.length));
            assertEquals(-1, Veri.dizi(d).bul(desen, 0, yer + desen.length - 1));
        }
    }

    @Test
    public void iptalDurdururVeIzBirakmaz() throws IOException {
        Iptal iptal = new Iptal();
        iptal.iste();
        File g = klasor.newFolder();
        try (FileInputStream s = new FileInputStream(ornek("01/rom.zip"))) {
            new DosyaOkuyucu("rom.zip", s.getChannel(), g, iptal).romOku();
            fail("iptal edilen okuma bitti");
        } catch (IptalEdildi e) {
            assertEquals(0, g.list().length);
        }
    }
}
