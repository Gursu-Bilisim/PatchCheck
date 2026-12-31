package com.gursubilisim.patchcheck.cekirdek;

import java.io.InputStream;
import java.nio.Buffer;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;

/**
 * Salt okunur bayt dizisi. İmajlar 64-128 MB olduğu için içerik uygulama belleğinde değil, eşlenmiş geçici dosyada durur.
 * Sayılar little-endian'dır. Sınır dışı okuma IndexOutOfBoundsException atar.
 *
 * <p>position ve limit Buffer üzerinden çağrılır: yeni SDK ile derlenince ByteBuffer döndüren sürümleri bağlanır, onlar
 * Android 8'de yoktur.
 */
final class Veri {
    private static final int PARCA = 1 << 16;

    private final ByteBuffer b;

    Veri(ByteBuffer kaynak) {
        b = kaynak.slice().order(ByteOrder.LITTLE_ENDIAN);
    }

    static Veri dizi(byte[] d) {
        return new Veri(ByteBuffer.wrap(d));
    }

    int boy() {
        return b.limit();
    }

    int u8(int i) {
        return b.get(i) & 0xFF;
    }

    int u16(long i) {
        return b.getShort(yer(i)) & 0xFFFF;
    }

    long u32(long i) {
        return b.getInt(yer(i)) & 0xFFFFFFFFL;
    }

    private static int yer(long i) {
        if (i < 0 || i > Integer.MAX_VALUE) throw new IndexOutOfBoundsException(String.valueOf(i));
        return (int) i;
    }

    void oku(long yer, byte[] hedef, int bas, int n) {
        ByteBuffer k = b.duplicate();
        int y = yer(yer);
        if (y > k.limit() || n > k.limit() - y) throw new IndexOutOfBoundsException(y + "+" + n);
        ((Buffer) k).position(y);
        k.get(hedef, bas, n);
    }

    byte[] al(long yer, long n) {
        if (n < 0 || yer < 0 || yer + n > boy()) throw new IndexOutOfBoundsException(yer + "+" + n);
        byte[] d = new byte[(int) n];
        oku(yer, d, 0, d.length);
        return d;
    }

    Veri dilim(long yer, long n) {
        if (n < 0 || yer < 0 || yer + n > boy()) throw new IndexOutOfBoundsException(yer + "+" + n);
        ByteBuffer k = b.duplicate();
        ((Buffer) k).position((int) yer);
        ((Buffer) k).limit((int) (yer + n));
        return new Veri(k);
    }

    boolean basi(String s) {
        if (boy() < s.length()) return false;
        for (int i = 0; i < s.length(); i++) if (u8(i) != s.charAt(i)) return false;
        return true;
    }

    /** [bas, son) aralığında, tamamı aralıkta kalan ilk eşleşme; yoksa -1. */
    int bul(byte[] desen, int bas, int son) {
        son = Math.min(son, boy());
        byte[] t = new byte[Math.min(PARCA + desen.length, Math.max(son - bas, 0))];
        for (int p = bas; son - p >= desen.length; p += PARCA) {
            int n = Math.min(t.length, son - p);
            oku(p, t, 0, n);
            int sinir = Math.min(PARCA, n - desen.length + 1);
            for (int i = 0; i < sinir; i++) {
                if (t[i] != desen[0]) continue;
                int j = 1;
                while (j < desen.length && t[i + j] == desen[j]) j++;
                if (j == desen.length) return p + i;
            }
        }
        return -1;
    }

    InputStream akis() {
        return new InputStream() {
            private int p;

            @Override
            public int read() {
                return p < boy() ? u8(p++) : -1;
            }

            @Override
            public int read(byte[] d, int o, int n) {
                if (n == 0) return 0;
                if (p >= boy()) return -1;
                n = Math.min(n, boy() - p);
                Veri.this.oku(p, d, o, n);
                p += n;
                return n;
            }
        };
    }

    /** İlk n baytın SHA-256'sı. */
    byte[] sha256(int n) {
        MessageDigest m = sha256();
        ByteBuffer k = b.duplicate();
        ((Buffer) k).position(0);
        ((Buffer) k).limit(n);
        m.update(k);
        return m.digest();
    }

    static MessageDigest sha256() {
        try {
            return MessageDigest.getInstance("SHA-256");
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);   // her Android sürümünde vardır
        }
    }

    static String onaltilik(byte[] d) {
        StringBuilder s = new StringBuilder(d.length * 2);
        for (byte x : d) s.append(Character.forDigit((x >> 4) & 15, 16)).append(Character.forDigit(x & 15, 16));
        return s.toString();
    }
}
