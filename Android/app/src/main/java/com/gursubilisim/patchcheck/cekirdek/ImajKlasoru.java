package com.gursubilisim.patchcheck.cekirdek;

import java.io.Closeable;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.channels.FileChannel;

/** İmajların yazılacağı klasör. Uygulamada sistemin klasör seçicisinden gelir, testlerde sıradan bir klasördür. */
public interface ImajKlasoru {
    /** Klasör henüz yoksa false. */
    boolean varMi(String ad) throws IOException;

    /** Boş dosya; gerekirse klasörü de açar. Aynı adda yarım kalmış dosya varsa önce silinir. */
    Dosya olustur(String ad) throws IOException;

    void adlandir(String eski, String yeni) throws IOException;

    /** Yoksa ya da silinemezse sessiz kalır. */
    void sil(String ad);

    /** Klasörü bu nesne açtıysa ve boşsa siler. */
    void bosKaldiysaSil();

    /** Kullanıcıya gösterilen yeri. */
    String yer();

    /** Yazılırken istenen yerine atlanabilen, sonra geri okunabilen dosya. */
    abstract class Dosya implements Closeable, Payload.Yazan {
        private final FileChannel yazma, okuma;

        /** İkisi aynı dosyanın kanalıdır; aynı nesne de olabilir. */
        protected Dosya(FileChannel yazma, FileChannel okuma) {
            this.yazma = yazma;
            this.okuma = okuma;
        }

        /** Dosyanın bulunduğu bellekteki boş yer; öğrenilemezse -1. */
        public abstract long bosYer();

        @Override
        public final void yaz(long yer, byte[] d, int o, int n) {
            try {
                ByteBuffer b = ByteBuffer.wrap(d, o, n);
                while (b.hasRemaining()) yer += yazma.write(b, yer);
            } catch (IOException e) {
                throw UyumHatasi.klasoreYazilamadi(e);
            }
        }

        final int oku(long yer, byte[] d) throws IOException {
            return okuma.read(ByteBuffer.wrap(d), yer);
        }

        final long boy() throws IOException {
            return okuma.size();
        }
    }
}
