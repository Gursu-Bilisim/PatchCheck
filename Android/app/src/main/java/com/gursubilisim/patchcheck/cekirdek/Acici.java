package com.gursubilisim.patchcheck.cekirdek;

import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.util.zip.CRC32;
import java.util.zip.DataFormatException;
import java.util.zip.Inflater;

import org.tukaani.xz.LZMAInputStream;

/** Çekirdek ve ramdisk sıkıştırmaları: LZ4 legacy, LZ4 frame, LZMA, gzip. Tanınmayan veri sıkıştırılmamış sayılır. */
final class Acici {
    private static final int LZMA_BELLEK = 128 << 10;   // KiB

    private Acici() {
    }

    static Veri ac(Veri v, Depo depo) throws IOException {
        int n = v.boy();
        if (n >= 4) {
            long im = v.u32(0);
            if (im == 0x184C2102L) return depo.yaz(n, c -> lz4Legacy(v, c));
            if (im == 0x184D2204L) return depo.yaz(n, c -> lz4Frame(v, c));
        }
        if (n >= 13 && v.u8(0) == 0x5D && v.u8(1) == 0 && v.u8(2) == 0)
            return depo.yaz(n, c -> {
                try (InputStream s = new LZMAInputStream(v.akis(), LZMA_BELLEK)) {
                    kopyala(s, c);
                }
            });
        if (n >= 2 && gzipMi(v, 0)) return depo.yaz(n, c -> gzip(v, c));
        return v;
    }

    static void kopyala(InputStream s, OutputStream c) throws IOException {
        byte[] b = new byte[1 << 16];
        int k;
        while ((k = s.read(b, 0, b.length)) > 0) c.write(b, 0, k);
    }

    // ------------------------------------------------------------------ LZ4

    private static void lz4Legacy(Veri v, OutputStream c) throws IOException {
        Lz4 z = new Lz4(c);
        long ip = 4, son = v.boy();
        while (ip + 4 <= son) {
            long n = v.u32(ip);
            if (n == 0x184C2102L) {   // art arda eklenmiş akış
                ip += 4;
                continue;
            }
            // çekirdek derlemesi sona sıkıştırılmamış boyu yazar; blok boyu gibi görünür ama sığmaz
            if (n == 0 || ip + 4 + n > son) break;
            z.blok(v.al(ip + 4, n));
            ip += 4 + n;
        }
        z.bitir();
    }

    private static void lz4Frame(Veri v, OutputStream c) throws IOException {
        Lz4 z = new Lz4(c);
        int bayrak = v.u8(4);
        long ip = 6 + ((bayrak & 0x08) != 0 ? 8 : 0) + ((bayrak & 0x01) != 0 ? 4 : 0) + 1, son = v.boy();
        boolean blokOzeti = (bayrak & 0x10) != 0;
        while (ip + 4 <= son) {
            long n = v.u32(ip);
            ip += 4;
            if (n == 0) break;
            byte[] b = v.al(ip, n & 0x7FFFFFFF);
            if ((n & 0x80000000L) != 0) z.ham(b, 0, b.length);
            else z.blok(b);
            ip += b.length + (blokOzeti ? 4 : 0);
        }
        z.bitir();
    }

    /** Son 64 KB'ı elde tutan LZ4 blok çözücüsü; bloklar önceki bloğa başvurabilir. */
    private static final class Lz4 {
        private static final int GECMIS = 1 << 16;
        private final byte[] p = new byte[1 << 20];
        private final OutputStream c;
        private int n, yazilan;

        Lz4(OutputStream c) {
            this.c = c;
        }

        private void yerAc(int k) throws IOException {
            if (n + k <= p.length) return;
            c.write(p, yazilan, n - yazilan);
            int tut = Math.min(n, GECMIS);
            System.arraycopy(p, n - tut, p, 0, tut);
            n = yazilan = tut;
        }

        void bitir() throws IOException {
            c.write(p, yazilan, n - yazilan);
            yazilan = n;
        }

        void ham(byte[] s, int o, int k) throws IOException {
            while (k > 0) {
                int a = Math.min(k, p.length / 2);
                yerAc(a);
                System.arraycopy(s, o, p, n, a);
                n += a;
                o += a;
                k -= a;
            }
        }

        void blok(byte[] s) throws IOException {
            int ip = 0;
            while (ip < s.length) {
                int im = s[ip++] & 0xFF, duz = im >> 4, x;
                if (duz == 15) do duz = topla(duz, x = s[ip++] & 0xFF); while (x == 255);
                ham(s, ip, duz);
                ip += duz;
                if (ip >= s.length) break;
                int geri = (s[ip] & 0xFF) | (s[ip + 1] & 0xFF) << 8, boy = im & 15;
                ip += 2;
                if (boy == 15) do boy = topla(boy, x = s[ip++] & 0xFF); while (x == 255);
                esle(geri, boy + 4);
            }
        }

        private static int topla(int a, int b) throws IOException {
            if (a > Integer.MAX_VALUE - 1024) throw new IOException("lz4: length");
            return a + b;
        }

        private void esle(int geri, int k) throws IOException {
            while (k > 0) {
                int a = Math.min(k, p.length / 2);
                yerAc(a);
                if (geri == 0 || geri > n) throw new IOException("lz4: offset");
                int m = n - geri;
                if (geri >= a) System.arraycopy(p, m, p, n, a);
                else for (int i = 0; i < a; i++) p[n + i] = p[m + i];
                n += a;
                k -= a;
            }
        }
    }

    // ------------------------------------------------------------------ gzip

    private static boolean gzipMi(Veri v, int i) {
        return i + 2 <= v.boy() && v.u8(i) == 0x1F && v.u8(i + 1) == 0x8B;
    }

    /**
     * java.util.zip.GZIPInputStream yerine: çekirdeğin arkasına eklenen DTB'ye nasıl davrandığı Java sürümüne göre
     * değişiyor. Burada gzip imzası olmayan ilk baytta durulur.
     */
    private static void gzip(Veri v, OutputStream c) throws IOException {
        int p = 0;
        do p = gzipParcasi(v, p, c); while (gzipMi(v, p));
    }

    private static int gzipParcasi(Veri v, int p, OutputStream c) throws IOException {
        try {
            if (v.u8(p + 2) != 8) throw new IOException("gzip: method");
            int bayrak = v.u8(p + 3);
            if ((bayrak & 0xE0) != 0) throw new IOException("gzip: flags");
            p += 10;
            if ((bayrak & 4) != 0) p += 2 + v.u16(p);
            if ((bayrak & 8) != 0) while (v.u8(p++) != 0) ;
            if ((bayrak & 16) != 0) while (v.u8(p++) != 0) ;
            if ((bayrak & 2) != 0) p += 2;
        } catch (IndexOutOfBoundsException e) {
            return v.boy();   // başlığın ortasında kesik; aşağıdaki kesik akış gibi
        }

        Inflater z = new Inflater(true);
        try {
            CRC32 crc = new CRC32();
            byte[] g = new byte[1 << 16], o = new byte[1 << 16];
            int verilen = p;
            while (!z.finished()) {
                if (z.needsInput()) {
                    int k = Math.min(g.length, v.boy() - verilen);
                    if (k <= 0) return v.boy();   // kesik akış: açılan kadarı verilir, ramdisk'in yarım olduğunu Cpio anlar
                    v.oku(verilen, g, 0, k);
                    z.setInput(g, 0, k);
                    verilen += k;
                }
                int k = z.inflate(o, 0, o.length);
                if (k == 0 && z.needsDictionary()) throw new IOException("gzip: dictionary");
                crc.update(o, 0, k);
                c.write(o, 0, k);
            }
            int son = verilen - z.getRemaining();
            if (son + 8 > v.boy()) return v.boy();
            if (v.u32(son) != crc.getValue() || v.u32(son + 4) != (z.getBytesWritten() & 0xFFFFFFFFL)) throw new IOException("gzip: checksum");
            return son + 8;
        } catch (DataFormatException e) {
            throw new IOException("gzip: " + e.getMessage(), e);
        } finally {
            z.end();
        }
    }
}
