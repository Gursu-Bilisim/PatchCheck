package com.gursubilisim.patchcheck.cekirdek;

import java.io.IOException;
import java.nio.charset.StandardCharsets;

/** Ramdisk'in içindeki cpio (newc) arşivi; girdiler sırayla okunur. */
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

    Cpio(Veri v) {
        this.v = v;
    }

    /** Sıradaki girdi; arşiv bittiyse null. */
    Girdi sonraki() throws IOException {
        if (bitti || (long) p + BASLIK > v.boy()) return null;
        String h = new String(v.al(p, BASLIK), StandardCharsets.ISO_8859_1);
        if (!h.startsWith("07070")) {
            bitti = true;
            return null;
        }
        int kip = sayi(h, 14), boyut = sayi(h, 54), adBoyu = sayi(h, 94);
        p += BASLIK;
        if (adBoyu < 1 || boyut < 0 || (long) p + adBoyu > v.boy()) throw new IOException("cpio");
        String ad = new String(v.al(p, adBoyu - 1), StandardCharsets.ISO_8859_1);
        int k = 0;
        while (k < ad.length() && ad.charAt(k) == '/') k++;
        ad = ad.substring(k);
        p = hizala(p + adBoyu);
        if (ad.equals("TRAILER!!!")) {
            bitti = true;
            return null;
        }
        if ((long) p + boyut > v.boy()) throw new IOException("cpio");
        Girdi g = new Girdi(ad, v.dilim(p, boyut), (kip & 0xF000) == 0x8000);
        p = hizala(p + boyut);
        return g;
    }

    private static int hizala(int n) {
        return (n + 3) & ~3;
    }

    private static int sayi(String h, int o) {
        return (int) Long.parseLong(h.substring(o, o + 8), 16);
    }
}
