package com.gursubilisim.patchcheck.cekirdek;

import java.text.DecimalFormat;
import java.text.DecimalFormatSymbols;
import java.util.Collections;
import java.util.IllegalFormatException;
import java.util.Locale;
import java.util.Map;

/**
 * Henüz dile çevrilmemiş cümle: kimliği ve değerleri. Çekirdek metin üretmez, böylece Android kaynaklarına bağlanmaz ve
 * dil değişince hüküm yeniden hesaplanmadan yazılır.
 */
public final class Metin {
    /** Cümlelerin kaynağı: uygulamada strings.xml, testlerde aynı dosyanın kendisi. */
    public interface Kaynak {
        /** String.format kalıbı. */
        String kalip(Ileti ileti);

        /** Kullanılan dilin kodu ("en", "tr"); cihazlar.json açıklamaları bununla seçilir. */
        String dil();
    }

    private final Ileti ileti;
    private final Object[] degerler;
    private final Map<String, String> tablo;
    private final Metin devam;

    private Metin(Ileti ileti, Object[] degerler, Map<String, String> tablo, Metin devam) {
        this.ileti = ileti;
        this.degerler = degerler;
        this.tablo = tablo;
        this.devam = devam;
    }

    public static Metin al(Ileti ileti, Object... degerler) {
        return new Metin(ileti, degerler, null, null);
    }

    /** Çevrilmeyen değer: sürüm, cihaz adı, dosya adı. */
    static Metin duz(String s) {
        return new Metin(null, new Object[]{s}, null, null);
    }

    /** Dosya boyu, dilin ondalık ayracıyla: "96 MB", "1,8 GB". */
    public static Metin boyut(long bayt) {
        return new Metin(null, new Object[]{bayt}, null, null);
    }

    private static String boyutYaz(long b, Locale dil) {
        DecimalFormatSymbols s = DecimalFormatSymbols.getInstance(dil);
        if (b >= 1L << 30) return new DecimalFormat("0.0", s).format(b / (double) (1L << 30)) + " GB";
        if (b >= 1L << 20) return new DecimalFormat("0.#", s).format(b / (double) (1L << 20)) + " MB";
        return Math.max(1, b >> 10) + " KB";
    }

    /** cihazlar.json'daki açıklama. */
    static Metin tablodan(Map<String, String> diller) {
        return new Metin(null, null, Collections.unmodifiableMap(diller), null);
    }

    /** Bu cümle, ardından bir boşlukla öteki. */
    Metin ekle(Metin sonraki) {
        return new Metin(ileti, degerler, tablo, devam == null ? sonraki : devam.ekle(sonraki));
    }

    public Ileti kimlik() {
        return ileti;
    }

    public String yaz(Kaynak k) {
        String s = tablo != null ? tablodanYaz(k) : ileti != null ? bicimle(k)
                : degerler[0] instanceof Long ? boyutYaz((Long) degerler[0], new Locale(k.dil())) : (String) degerler[0];
        return devam == null ? s : s + " " + devam.yaz(k);
    }

    private String tablodanYaz(Kaynak k) {
        String s = tablo.get(k.dil());
        if (s == null) s = tablo.get("en");
        return s == null ? "" : s + ".";
    }

    private String bicimle(Kaynak k) {
        String kalip = k.kalip(ileti);
        Object[] d = new Object[degerler.length];
        for (int i = 0; i < d.length; i++) d[i] = degerler[i] instanceof Metin ? ((Metin) degerler[i]).yaz(k) : String.valueOf(degerler[i]);
        try {
            return String.format(Locale.ROOT, kalip, d);
        } catch (IllegalFormatException e) {
            return kalip;   // bozuk çeviri
        }
    }

    /** Yalnız günlük ve hata ayıklama için. */
    @Override
    public String toString() {
        return (ileti == null ? "" : ileti.name()) + (degerler == null || degerler.length == 0 ? "" : java.util.Arrays.toString(degerler))
                + (devam == null ? "" : " " + devam);
    }
}
