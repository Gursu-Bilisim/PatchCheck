package com.gursubilisim.patchcheck.cekirdek;

import java.io.EOFException;
import java.io.IOException;
import java.io.InputStream;
import java.nio.ByteBuffer;
import java.nio.channels.FileChannel;
import java.nio.channels.NonWritableChannelException;
import java.nio.channels.SeekableByteChannel;

/** Dosya kanalının bağımsız görünümleri. Kapatılınca asıl kanal açık kalır, böylece aynı dosya birkaç kez okunabilir. */
final class Kanal {
    private Kanal() {
    }

    /** Commons Compress için: kendi konumu olan, kapatılması kanalı etkilemeyen görünüm. */
    static SeekableByteChannel gorunum(FileChannel k, Iptal iptal) {
        return new SeekableByteChannel() {
            private long p;
            private boolean acik = true;

            @Override
            public int read(ByteBuffer b) throws IOException {
                iptal.denetle();
                int n = k.read(b, p);
                if (n > 0) p += n;
                return n;
            }

            @Override
            public int write(ByteBuffer b) {
                throw new NonWritableChannelException();
            }

            @Override
            public long position() {
                return p;
            }

            @Override
            public SeekableByteChannel position(long yeni) {
                if (yeni < 0) throw new IllegalArgumentException();
                p = yeni;
                return this;
            }

            @Override
            public long size() throws IOException {
                return k.size();
            }

            @Override
            public SeekableByteChannel truncate(long n) {
                throw new NonWritableChannelException();
            }

            @Override
            public boolean isOpen() {
                return acik;
            }

            @Override
            public void close() {
                acik = false;
            }
        };
    }

    /** [bas, bas+boy) aralığının akışı. Atlama okumadan yapılır: payload.bin'de boot ile vendor_dlkm arasında gigabaytlar olabilir. */
    static InputStream akis(FileChannel k, long bas, long boy, Iptal iptal) throws IOException {
        long son = Math.min(k.size(), bas + boy);
        return new InputStream() {
            private long p = bas;

            @Override
            public int read() throws IOException {
                byte[] b = new byte[1];
                return read(b, 0, 1) < 0 ? -1 : b[0] & 0xFF;
            }

            @Override
            public int read(byte[] d, int o, int n) throws IOException {
                iptal.denetle();
                if (n == 0) return 0;
                if (p >= son) return -1;
                int r = k.read(ByteBuffer.wrap(d, o, (int) Math.min(n, son - p)), p);
                if (r > 0) p += r;
                return r;
            }

            @Override
            public long skip(long n) {
                long a = Math.max(0, Math.min(n, son - p));
                p += a;
                return a;
            }

            @Override
            public int available() {
                return (int) Math.min(Integer.MAX_VALUE, Math.max(0, son - p));
            }
        };
    }

    /** En çok n bayt; akış kısaysa olanı döndürür. */
    static byte[] basi(InputStream s, int n) throws IOException {
        byte[] b = new byte[n];
        int r = 0, k;
        while (r < n && (k = s.read(b, r, n - r)) > 0) r += k;
        return r == n ? b : java.util.Arrays.copyOf(b, r);
    }

    static void tamOku(InputStream s, byte[] d, int o, int n) throws IOException {
        while (n > 0) {
            int k = s.read(d, o, n);
            if (k <= 0) throw new EOFException();
            o += k;
            n -= k;
        }
    }

    static void atla(InputStream s, long n) throws IOException {
        byte[] c = null;
        while (n > 0) {
            long k = s.skip(n);
            if (k <= 0) {
                if (c == null) c = new byte[1 << 16];
                k = s.read(c, 0, (int) Math.min(c.length, n));
                if (k <= 0) throw new EOFException();
            }
            n -= k;
        }
    }
}
