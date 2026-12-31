package com.gursubilisim.patchcheck.cekirdek;

import java.util.ArrayList;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/**
 * vendor_boot başlık v4 (GKI) için modül karşılaştırması. Orada vermagic'e bakılmaz: ROM'un kendi vendor_boot'unda bile
 * çekirdeğinkinden farklı sürümler yazar. Belirleyici olan sembol CRC'leridir (KURALLAR.md, "Sembol denetimi").
 */
final class ModulKarsilastirici {
    private static final Pattern KMI = Pattern.compile("^([0-9]+)\\.([0-9]+)\\.[0-9]+-(android[0-9]+)-([0-9]+)");

    private ModulKarsilastirici() {
    }

    static final class Sonuc {
        int toplam, ayni;
        boolean hepsiAyni;
        /** Yüklenmeyecek modüller. */
        final List<String> uyusmayan = new ArrayList<>();
        /** vendor_dlkm okunamadı ya da bazı sembollerin doğru CRC'si bilinmiyor. */
        boolean eksik;
    }

    /** "6.1.162-android14-11-g..." içinden "6.1-android14-11"; GKI sürümü değilse null. */
    static String kmi(String surum) {
        Matcher m = KMI.matcher(surum == null ? "" : surum);
        return m.find() ? m.group(1) + "." + m.group(2) + "-" + m.group(3) + "-" + m.group(4) : null;
    }

    /** dlkm null ise vendor_dlkm okunamamıştır. */
    static Sonuc karsilastir(List<Modul> recovery, List<Modul> romVendorBoot, List<Modul> romDlkm) {
        Sonuc s = new Sonuc();
        s.toplam = recovery.size();
        Map<String, String> romOzet = new HashMap<>();
        for (Modul m : romVendorBoot) if (!romOzet.containsKey(m.ad)) romOzet.put(m.ad, m.ozet);
        for (Modul m : recovery) if (m.ozet.equals(romOzet.get(m.ad))) s.ayni++;
        s.hepsiAyni = s.ayni == recovery.size() && recovery.size() == romVendorBoot.size();
        if (s.hepsiAyni) return s;

        // Yeni takım: recovery'nin modülleri ve vendor_dlkm'in onlarda adı geçmeyen modülleri
        Set<String> recAd = new HashSet<>();
        for (Modul m : recovery) recAd.add(m.ad);
        List<Modul> takim = new ArrayList<>(recovery), cekirdekTanigi = new ArrayList<>(romVendorBoot);
        if (romDlkm != null)
            for (Modul m : romDlkm)
                if (!recAd.contains(m.ad)) {
                    takim.add(m);
                    cekirdekTanigi.add(m);
                }
        s.eksik = romDlkm == null;
        for (Modul m : takim) s.eksik |= !m.okundu;
        for (Modul m : romVendorBoot) s.eksik |= !m.okundu;

        // CRC'si okunamayan sembolün değeri null'dır; putIfAbsent onu yok sayardı
        Map<String, Integer> sunan = new HashMap<>(), cekirdek = new HashMap<>();
        for (Modul m : takim)
            for (Map.Entry<String, Integer> x : m.sunulan.entrySet())
                if (!sunan.containsKey(x.getKey())) sunan.put(x.getKey(), x.getValue());
        Set<String> yalnizRom = new HashSet<>();
        for (Modul m : romVendorBoot) yalnizRom.addAll(m.sunulan.keySet());
        for (Modul m : cekirdekTanigi)
            for (Map.Entry<String, Integer> x : m.istekler.entrySet())
                if (!cekirdek.containsKey(x.getKey())) cekirdek.put(x.getKey(), x.getValue());

        for (Modul m : takim)
            for (Map.Entry<String, Integer> i : m.istekler.entrySet()) {
                String ad = i.getKey();
                boolean uymaz;
                if (!sunan.containsKey(ad) && yalnizRom.contains(ad)) uymaz = true;
                else {
                    Integer dogru = sunan.containsKey(ad) ? sunan.get(ad) : cekirdek.get(ad);
                    if (dogru == null) s.eksik = true;
                    uymaz = dogru != null && !dogru.equals(i.getValue());
                }
                if (uymaz) {
                    s.uyusmayan.add(m.ad);
                    break;
                }
            }
        return s;
    }
}
