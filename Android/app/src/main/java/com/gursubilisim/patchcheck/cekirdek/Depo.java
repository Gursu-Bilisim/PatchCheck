package com.gursubilisim.patchcheck.cekirdek;

import java.io.Closeable;
import java.io.File;
import java.io.IOException;
import java.io.OutputStream;
import java.io.RandomAccessFile;
import java.nio.ByteBuffer;
import java.nio.channels.FileChannel;
import java.util.ArrayList;
import java.util.List;

/**
 * Tek bir dosya okunurken açılan imajların geçici yeri. Dosya eşlenir eşlenmez silinir: Linux'ta (Android) içerik eşleme
 * bırakılana kadar okunur, uygulama yarıda kapansa bile telefonda artık kalmaz. Windows'ta eşlenmiş dosya silinemez; orada
 * yalnız testler çalışır ve silme {@link #close()} içinde bir kez daha denenir.
 */
final class Depo implements Closeable {
    /** Bundan büyük boot, recovery ya da vendor_dlkm imajı yoktur. */
    static final long EN_BUYUK = 1L << 30;
    private static final long PAY = 32L << 20;

    interface Yazici {
        void yaz(Cikti c) throws IOException;
    }

    private final File klasor;
    private final Iptal iptal;
    private final List<File> kalan = new ArrayList<>();

    Depo(File klasor, Iptal iptal) {
        this.klasor = klasor;
        this.iptal = iptal;
    }

    Iptal iptal() {
        return iptal;
    }

    /** Yazılanı eşlenmiş olarak döndürür. beklenen: yer denetimi için boyut, bilinmiyorsa 0. */
    Veri yaz(long beklenen, Yazici y) throws IOException {
        if (!klasor.isDirectory() && !klasor.mkdirs() && !klasor.isDirectory()) throw yazilamadi(null);
        if (klasor.getUsableSpace() < beklenen + PAY) throw UyumHatasi.ortam(Metin.al(Ileti.YER_YOK), null);
        File f;
        RandomAccessFile r;
        try {
            f = File.createTempFile("imaj", ".tmp", klasor);
            kalan.add(f);
            r = new RandomAccessFile(f, "rw");
        } catch (IOException e) {
            throw yazilamadi(e);
        }
        try {
            Cikti c = new Cikti(r);
            y.yaz(c);
            c.flush();
            // boş dosya eşlenemez
            if (r.length() == 0) return Veri.dizi(new byte[0]);
            return new Veri(r.getChannel().map(FileChannel.MapMode.READ_ONLY, 0, r.length()));
        } finally {
            r.close();
            if (f.delete()) kalan.remove(f);
        }
    }

    @Override
    public void close() {
        for (File f : kalan) if (!f.delete()) f.deleteOnExit();
        kalan.clear();
    }

    static boolean yerBitti(IOException e) {
        String s = e == null ? "" : String.valueOf(e.getMessage());
        return s.contains("ENOSPC") || s.contains("No space left");
    }

    private static UyumHatasi yazilamadi(IOException e) {
        String s = e == null ? "" : String.valueOf(e.getMessage());
        return UyumHatasi.ortam(yerBitti(e) ? Metin.al(Ileti.YER_YOK) : Metin.al(Ileti.GECICI_YAZILAMADI, s), e);
    }

    /**
     * Sırayla ya da verilen yere yazar. Yazma hatası UyumHatasi olarak çıkar, böylece bozuk veri hatasıyla karışıp
     * "okunamadı" sayılmaz.
     */
    final class Cikti extends OutputStream implements Payload.Yazan {
        private final RandomAccessFile dosya;
        private final byte[] ara = new byte[1 << 16];
        private int n;
        private long yer;

        private Cikti(RandomAccessFile dosya) {
            this.dosya = dosya;
        }

        @Override
        public void write(int b) {
            if (n == ara.length) flush();
            ara[n++] = (byte) b;
        }

        @Override
        public void write(byte[] d, int o, int k) {
            if (k >= ara.length) {
                flush();
                yaz(yer, d, o, k);
                yer += k;
                return;
            }
            if (n + k > ara.length) flush();
            System.arraycopy(d, o, ara, n, k);
            n += k;
        }

        @Override
        public void flush() {
            if (n == 0) return;
            yaz(yer, ara, 0, n);
            yer += n;
            n = 0;
        }

        /** Verilen yere yazar; sıralı yazma ile birlikte kullanılmaz. */
        @Override
        public void yaz(long nereye, byte[] d, int o, int k) {
            iptal.denetle();
            if (nereye + k > EN_BUYUK) throw new IllegalStateException("image larger than 1 GB");
            try {
                ByteBuffer b = ByteBuffer.wrap(d, o, k);
                while (b.hasRemaining()) nereye += dosya.getChannel().write(b, nereye);
            } catch (IOException e) {
                throw yazilamadi(e);
            }
        }

        /** Dosyayı sıfırlarla bu boya getirir. */
        void boyla(long boy) {
            try {
                dosya.setLength(boy);
            } catch (IOException e) {
                throw yazilamadi(e);
            }
        }
    }
}
