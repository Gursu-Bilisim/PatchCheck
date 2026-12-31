package com.gursubilisim.patchcheck.cekirdek;

import java.io.IOException;
import java.nio.charset.StandardCharsets;

/**
 * Ramdisk'in içindeki cpio (newc) arşivi; girdiler sırayla okunur. Arşiv "TRAILER!!!" kaydıyla biter, ona ulaşılmazsa
 * ramdisk yarımdır. Kesik gzip ve sığmayan LZ4 bloğu ancak böyle anlaşılır, bu yüzden sonuna kadar okunmalıdır.
 */
final class Cpio {
    static final class Girdi {
        final String ad;
        final Veri icerik;
        final boolean normalDosya;

        Girdi(String ad, Veri icerik, boolean normalDosya) {
            this.ad = ad;
            this.icerik = icerik;
            this.normalDosya = normalDosya;
        }

        boolean adi(String s) {
            return ad.equalsIgnoreCase(s);
        }

        String metin() {
            return new String(icerik.al(0, icerik.boy()), StandardCharsets.ISO_8859_1);
        }
    }

    private static final int BASLIK = 110;
    private final Veri v;
    private int p;
    private boolean bitti;

    /**
     * Bir kayıt başlığından kısa veri yarımdır: akış daha başında kesilmiştir. Bundan uzun olup cpio ile başlamayan veri
     * (tanınmayan sıkıştırma) hata değildir, içinde girdi yokmuş gibi okunur.
     */
    Cpio(Veri v) {
        if (v.boy() < BASLIK) throw yarim();
        this.v = v;
        bitti = !mu(v);
    }

    /** Veri cpio ile başlıyor mu. */
    static boolean mu(Veri v) {
        return v.basi("07070");
    }

    /** Sıradaki girdi; arşiv bittiyse null. */
    Girdi sonraki() throws IOException {
        if (bitti) return null;
        if ((long) p + BASLIK > v.boy()) throw yarim();
        String h = new String(v.al(p, BASLIK), StandardCharsets.ISO_8859_1);
        if (!h.startsWith("07070")) throw yarim();
        int kip = sayi(h, 14), boyut = sayi(h, 54), adBoyu = sayi(h, 94);
        p += BASLIK;
        if (adBoyu < 1 || boyut < 0 || (long) p + adBoyu > v.boy()) throw yarim();
        String ad = new String(v.al(p, adBoyu - 1), StandardCharsets.ISO_8859_1);
        int k = 0;
        while (k < ad.length() && ad.charAt(k) == '/') k++;
        ad = ad.substring(k);
        p = hizala(p + adBoyu);
        if (ad.equals("TRAILER!!!")) {
            bitti = true;
            return null;
        }
        if ((long) p + boyut > v.boy()) throw yarim();
        Girdi g = new Girdi(ad, v.dilim(p, boyut), (kip & 0xF000) == 0x8000);
        p = hizala(p + boyut);
        return g;
    }

    private static UyumHatasi yarim() {
        return new UyumHatasi(Metin.al(Ileti.RAMDISK_YARIM));
    }

    private static int hizala(int n) {
        return (n + 3) & ~3;
    }

    private static int sayi(String h, int o) throws IOException {
        int n = 0;
        for (int i = h.charAt(o) == '+' ? o + 1 : o; i < o + 8; i++) {   // Windows uygulaması da baştaki artıyı geçer
            int r = Character.digit(h.charAt(i), 16);
            if (r < 0) throw new IOException("cpio: number");
            n = n << 4 | r;
        }
        return n;
    }
}
