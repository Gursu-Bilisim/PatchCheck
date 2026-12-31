package com.gursubilisim.patchcheck.cekirdek;

import java.io.BufferedInputStream;
import java.io.EOFException;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collection;
import java.util.Collections;
import java.util.List;

import org.apache.commons.compress.compressors.bzip2.BZip2CompressorInputStream;
import org.tukaani.xz.BasicArrayCache;
import org.tukaani.xz.XZInputStream;

/**
 * A/B paketlerindeki payload.bin (update_engine biçimi). Akış yalnız ileri okunur, istenen bölümler geçici dosyaya açılır
 * ve manifest'teki SHA-256 ile doğrulanır. Yalnız tam paketler okunur.
 */
final class Payload {
    private static final int XZ_BELLEK = 128 << 10;   // KiB
    private static final int HAM = 0, BZIP2 = 1, SIFIR = 6, ATLA = 7, XZ = 8;

    /** Açılan verinin yazıldığı yer; birden çok iş parçacığından çağrılabilir. */
    interface Yazan {
        void yaz(long yer, byte[] d, int o, int n);
    }

    /** Manifest'ten okunanlar. */
    static final class Icindekiler {
        final List<Bolum> bolumler = new ArrayList<>();
        /** İşlem verilerinin payload.bin içindeki başlangıcı. */
        long veriBasi;
        private byte[] m;
        private long blok = 4096;

        /** İstenen bölümler, işlemleriyle. Artımlı pakette hata verir. */
        List<Bolum> sec(Collection<String> istenen) throws IOException {
            List<Bolum> l = new ArrayList<>();
            for (Bolum p : bolumler) {
                if (!istenen.contains(p.ad)) continue;
                islemleriOku(m, p, blok);
                for (Islem i : p.islemler)
                    if (i.tur != HAM && i.tur != BZIP2 && i.tur != XZ && i.tur != SIFIR && i.tur != ATLA)
                        throw new UyumHatasi(Metin.al(Ileti.PAYLOAD_ARTIMLI));
                l.add(p);
            }
            return l;
        }
    }

    static final class Bolum {
        String ad;
        long boy;
        byte[] ozet;
        /** Yalnız istenen bölümlerde dolu. */
        Veri veri;
        private int bas, son;   // manifest'teki yeri
        final List<Islem> islemler = new ArrayList<>();
    }

    static final class Islem {
        long tur, yer, uzunluk;
        /** Hedef aralıklar, bayt olarak: başlangıç, uzunluk, başlangıç, uzunluk... */
        final List<Long> hedef = new ArrayList<>();

        /** Sıfır blokların verisi yoktur; dosya zaten sıfırla başlar. */
        boolean verisiVar() {
            return tur != SIFIR && tur != ATLA;
        }
    }

    private Payload() {
    }

    // ------------------------------------------------------------------ protobuf

    private static final class Alan {
        private final byte[] m;
        private int p;
        private final int son;
        int no, bas, bit;
        long sayi;

        Alan(byte[] m, int bas, int son) {
            this.m = m;
            this.p = bas;
            this.son = son;
        }

        Alan ic() {
            return new Alan(m, bas, bit);
        }

        boolean sonraki() throws IOException {
            if (p >= son) return false;
            long k = varint();
            no = (int) (k >>> 3);
            bas = bit = 0;
            sayi = 0;
            switch ((int) (k & 7)) {
                case 0:
                    sayi = varint();
                    break;
                case 1:
                    p += 8;
                    break;
                case 5:
                    p += 4;
                    break;
                case 2:
                    long n = varint();
                    if (n < 0 || n > son - p) throw new IOException("manifest: length");
                    bas = p;
                    p = bit = p + (int) n;
                    break;
                default:
                    throw new IOException("manifest: wire type " + (k & 7));
            }
            return true;
        }

        private long varint() throws IOException {
            long v = 0;
            for (int s = 0; s < 64; s += 7) {
                if (p >= son) throw new IOException("manifest: varint");
                byte x = m[p++];
                v |= (long) (x & 0x7F) << s;
                if (x >= 0) return v;
            }
            throw new IOException("manifest: varint");
        }
    }

    // ------------------------------------------------------------------ okuma

    /** Paketteki bütün bölümler; istenenlerin verisi açılmış ve doğrulanmıştır. */
    static List<Bolum> oku(InputStream s, Depo depo, String... istenen) {
        return hatali(() -> cikar(s, depo, Arrays.asList(istenen)));
    }

    interface Is<T> {
        T yap() throws IOException;
    }

    /** payload.bin okurken çıkan hataları kullanıcıya gösterilecek iletiye çevirir. */
    static <T> T hatali(Is<T> is) {
        try {
            return is.yap();
        } catch (Durduran e) {
            throw e;
        } catch (EOFException e) {
            throw new UyumHatasi(Metin.al(Ileti.PAYLOAD_EKSIK), e);
        } catch (IOException | RuntimeException e) {
            throw new UyumHatasi(Metin.al(Ileti.PAYLOAD_OKUNAMADI, String.valueOf(e.getMessage())), e);
        }
    }

    /** Yalnız başlığı ve manifest'i okur; akış, verinin başında kalır. */
    static Icindekiler manifest(InputStream s) throws IOException {
        Veri b = Veri.dizi(tam(s, 20));
        if (!b.basi("CrAU")) throw new IOException("not a payload.bin");
        long surum = buyukUc(b, 4, 8), manifestBoyu = buyukUc(b, 12, 8);
        if (manifestBoyu <= 0 || manifestBoyu > 64 << 20) throw new IOException("manifest size " + manifestBoyu);
        long imza = surum >= 2 ? buyukUc(Veri.dizi(tam(s, 4)), 0, 4) : 0;
        Icindekiler r = new Icindekiler();
        r.m = tam(s, (int) manifestBoyu);
        Kanal.atla(s, imza);
        r.veriBasi = 20 + (surum >= 2 ? 4 : 0) + manifestBoyu + imza;
        Alan a = new Alan(r.m, 0, r.m.length);
        while (a.sonraki()) {
            if (a.no == 3) r.blok = a.sayi;
            else if (a.no == 13) r.bolumler.add(bolum(r.m, a.bas, a.bit));
        }
        return r;
    }

    private static List<Bolum> cikar(InputStream s, Depo depo, List<String> istenen) throws IOException {
        Icindekiler ic = manifest(s);
        List<Bolum> acilacak = ic.sec(istenen);
        List<Object[]> sira = new ArrayList<>();   // {Islem, Bolum}
        for (Bolum p : acilacak) {
            if (p.boy <= 0 || p.boy > Depo.EN_BUYUK) throw new IOException(p.ad + ": size " + p.boy);
            for (Islem i : p.islemler) if (i.verisiVar()) sira.add(new Object[]{i, p});
        }
        Collections.sort(sira, (x, y) -> Long.compare(((Islem) x[0]).yer, ((Islem) y[0]).yer));

        // Bölümlerin işlemleri iç içe olabilir: hepsinin dosyası birlikte açık durur, akış tek geçişte okunur
        ac(s, depo, acilacak, 0, new Depo.Cikti[acilacak.size()], sira);

        for (Bolum p : acilacak) {
            ozetGerekli(p);
            depo.iptal().denetle();
            if (!Arrays.equals(p.ozet, p.veri.sha256(p.veri.boy()))) throw new UyumHatasi(Metin.al(Ileti.PAYLOAD_BOZUK));
        }
        return ic.bolumler;
    }

    /** Özeti olmayan imaj doğrulanamaz. */
    static void ozetGerekli(Bolum p) {
        if (p.ozet == null || p.ozet.length != 32) throw new UyumHatasi(Metin.al(Ileti.PAYLOAD_OZETSIZ, p.ad));
    }

    private static void ac(InputStream s, Depo depo, List<Bolum> l, int k, Depo.Cikti[] cikti, List<Object[]> sira) throws IOException {
        if (k == l.size()) {
            islemleriUygula(s, l, cikti, sira);
            return;
        }
        Bolum p = l.get(k);
        p.veri = depo.yaz(p.boy, c -> {
            c.boyla(p.boy);
            cikti[k] = c;
            ac(s, depo, l, k + 1, cikti, sira);
        });
    }

    private static void islemleriUygula(InputStream s, List<Bolum> l, Depo.Cikti[] cikti, List<Object[]> sira) throws IOException {
        long yer = 0;
        for (Object[] x : sira) {
            Islem i = (Islem) x[0];
            Bolum p = (Bolum) x[1];
            if (i.yer < yer) throw new IOException("payload data is not in order");
            Kanal.atla(s, i.yer - yer);
            islemiAc(s, i, p.boy, cikti[l.indexOf(p)]);
            yer = i.yer + i.uzunluk;
        }
    }

    /** s, işlemin verisinin başındadır; dönünce sonundadır. boy: bölümün boyu. */
    static void islemiAc(InputStream s, Islem i, long boy, Yazan c) throws IOException {
        SinirliAkis g = new SinirliAkis(s, i.uzunluk);
        // Her parça kendi xz sözlüğünü ister (8 MB olabilir); ayrılan bellek sonraki parçada yeniden kullanılır
        // Çözücüler tek tek bayt da okur; tampon olmazsa her biri ayrı bir dosya okuması olur
        InputStream t = new BufferedInputStream(g, 1 << 16);
        try (InputStream a = i.tur == HAM ? g : i.tur == XZ ? new XZInputStream(t, XZ_BELLEK, true, BasicArrayCache.getInstance())
                : new BZip2CompressorInputStream(t, true)) {
            Acici.kopyala(a, new Hedef(c, i.hedef, boy));
        } catch (EOFException e) {
            throw new IOException("compressed data ends early", e);   // paket kesik değil, sıkıştırma bozuk
        }
        Kanal.atla(g, g.kalan);
    }

    private static byte[] tam(InputStream s, int n) throws IOException {
        byte[] b = new byte[n];
        Kanal.tamOku(s, b, 0, n);
        return b;
    }

    private static long buyukUc(Veri b, int o, int n) {
        long v = 0;
        for (int i = 0; i < n; i++) v = v << 8 | b.u8(o + i);
        return v;
    }

    private static Bolum bolum(byte[] m, int bas, int son) throws IOException {
        Bolum p = new Bolum();
        p.bas = bas;
        p.son = son;
        Alan a = new Alan(m, bas, son);
        while (a.sonraki()) {
            if (a.no == 1) p.ad = new String(m, a.bas, a.bit - a.bas, StandardCharsets.UTF_8);
            else if (a.no == 7) {
                Alan i = a.ic();
                while (i.sonraki()) {
                    if (i.no == 1) p.boy = i.sayi;
                    else if (i.no == 2) p.ozet = Arrays.copyOfRange(m, i.bas, i.bit);
                }
            }
        }
        return p;
    }

    private static void islemleriOku(byte[] m, Bolum p, long blok) throws IOException {
        Alan a = new Alan(m, p.bas, p.son);
        while (a.sonraki()) {
            if (a.no != 8) continue;
            Islem o = new Islem();
            Alan i = a.ic();
            while (i.sonraki()) {
                if (i.no == 1) o.tur = i.sayi;
                else if (i.no == 2) o.yer = i.sayi;
                else if (i.no == 3) o.uzunluk = i.sayi;
                else if (i.no == 6) {
                    long bas = 0, n = 0;
                    Alan e = i.ic();
                    while (e.sonraki()) {
                        if (e.no == 1) bas = e.sayi;
                        else if (e.no == 2) n = e.sayi;
                    }
                    o.hedef.add(bas * blok);
                    o.hedef.add(n * blok);
                }
            }
            if (o.yer < 0 || o.uzunluk < 0) throw new IOException("manifest: offset");
            p.islemler.add(o);
        }
    }

    /** İşlemin verisi. Paketin burada kesilmiş olması, sıkıştırmanın bozuk olmasından ayrılır. */
    private static final class SinirliAkis extends InputStream {
        private final InputStream s;
        long kalan;

        SinirliAkis(InputStream s, long kalan) {
            this.s = s;
            this.kalan = kalan;
        }

        @Override
        public int read() throws IOException {
            byte[] b = new byte[1];
            return read(b, 0, 1) < 0 ? -1 : b[0] & 0xFF;
        }

        @Override
        public int read(byte[] d, int o, int n) throws IOException {
            if (n == 0) return 0;
            if (kalan == 0) return -1;
            int k = s.read(d, o, (int) Math.min(n, kalan));
            if (k <= 0) throw new UyumHatasi(Metin.al(Ileti.PAYLOAD_EKSIK));
            kalan -= k;
            return k;
        }
    }

    /** Açılan veriyi hedef aralıklara dağıtır. Aralıkların dışına taşan bölüm atılır; doğruluğu SHA-256 gösterir. */
    private static final class Hedef extends OutputStream {
        private final Yazan c;
        private final List<Long> aralik;
        private final long boy;
        private int k;
        private long icinde;

        Hedef(Yazan c, List<Long> aralik, long boy) {
            this.c = c;
            this.aralik = aralik;
            this.boy = boy;
        }

        @Override
        public void write(int b) {
            write(new byte[]{(byte) b}, 0, 1);
        }

        @Override
        public void write(byte[] d, int o, int n) {
            while (n > 0 && k < aralik.size()) {
                long bas = aralik.get(k), uz = aralik.get(k + 1);
                int a = (int) Math.min(n, uz - icinde);
                if (a <= 0) {
                    k += 2;
                    icinde = 0;
                    continue;
                }
                long yer = bas + icinde;
                if (yer < 0) throw new IndexOutOfBoundsException("extent");
                int yaz = (int) Math.min(a, boy - yer);
                if (yaz > 0) c.yaz(yer, d, o, yaz);
                o += a;
                n -= a;
                icinde += a;
            }
        }
    }
}
