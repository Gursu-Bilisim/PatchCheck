package com.gursubilisim.patchcheck.cekirdek;

import java.util.List;

public final class RomBilgisi {
    /** Dosyanın adı. */
    public final String ad;
    /** Paketin yazıldığı cihazlar (metadata, pre-device). Çıplak boot.img ve payload.bin'de boş. */
    String[] cihazlar = new String[0];
    /** Paketin güvenlik yaması, tam tarih (metadata). */
    String yamaTarihi;
    /** Paketin API düzeyi (metadata); yoksa 0. */
    int sdk;
    ImajBilgisi boot;
    /** payload.bin'deki bölümler; başka dosyalarda null. */
    List<String> bolumler;
    /** Başlık v4: ROM'un kendi vendor_boot'u ve vendor_dlkm'indeki modüller. Yoksa ya da okunamadıysa null. */
    ImajBilgisi vendorBoot;
    List<Modul> dlkm;
    boolean imajlariKaydedilebilir;

    RomBilgisi(String ad) {
        this.ad = ad;
    }

    String androidSurumu() {
        return boot.androidSurumu != null ? boot.androidSurumu : sdkSurumu();
    }

    private String sdkSurumu() {
        // 31 ve 32 ikisi de Android 12'dir; 33'ten sonra her düzey bir ana sürümdür
        return sdk >= 33 ? sdk - 20 + ".0.0" : sdk >= 31 ? "12.0.0" : sdk == 30 ? "11.0.0" : null;
    }

    /** false: dosya zaten tek bir imaj (boot.img). */
    public boolean imajlariKaydedilebilir() {
        return imajlariKaydedilebilir;
    }

    public int androidAna() {
        return ImajBilgisi.anaSurum(androidSurumu());
    }

    String yamaAyi() {
        if (boot.yamaAyi != null) return boot.yamaAyi;
        return yamaTarihi != null && yamaTarihi.length() >= 7 ? yamaTarihi.substring(0, 7) : null;
    }

    /** Gösterilecek yama: varsa tam tarih, yoksa boot başlığındaki ay. */
    public String yama() {
        return yamaTarihi != null ? yamaTarihi : boot.yamaAyi;
    }

    /** Cihaz adları, " / " ile ayrılmış; bilinmiyorsa null. */
    public String cihaz() {
        if (cihazlar.length == 0) return null;
        StringBuilder s = new StringBuilder(cihazlar[0]);
        for (int i = 1; i < cihazlar.length; i++) s.append(" / ").append(cihazlar[i]);
        return s.toString();
    }
}
