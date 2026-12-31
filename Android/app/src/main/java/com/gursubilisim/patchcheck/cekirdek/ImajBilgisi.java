package com.gursubilisim.patchcheck.cekirdek;

import java.util.List;

/** boot, recovery ya da vendor_boot imajından okunan değerler. Okunamayan değer null'dır. */
public final class ImajBilgisi {
    boolean vendorBoot;
    int baslikSurumu;
    /** "17.0.0" */
    String androidSurumu;
    /** "2026-10" */
    String yamaAyi;
    /** vendor_boot'ta tam tarih, ötekilerde yamaAyi. */
    String yamaTarihi;
    String cihaz;
    /** Çekirdek sürümü ve clang'ı; yalnız boot ve recovery. */
    String cekirdek, cekirdekDerleyici;
    /** Modüllerin vermagic'i ve clang'ı; yalnız vendor_boot. */
    String modul, modulDerleyici;
    /** vendor_boot v4: bütün modüller. v3'te null. */
    List<Modul> moduller;
    /** vendor_boot v4: recovery ayrı bir ramdisk parçasında mı. */
    boolean recoveryParcasi;
    /** vendor_boot v4: sondaki sıfırlar sayılmadan imajın SHA-256'sı. */
    String ozet;
    /** Ramdisk açılıp cpio olarak okundu mu. boot ve recovery'de v3 ve sonrası ile tanınmayan sıkıştırmada false. */
    boolean ramdiskOkundu;
    FstabBilgisi romFstab, recoveryFstab;

    public String cihaz() {
        return cihaz;
    }

    public String yamaTarihi() {
        return yamaTarihi;
    }

    public int androidAna() {
        return anaSurum(androidSurumu);
    }

    int yamaYili() {
        return yamaAyi != null && yamaAyi.length() >= 4 ? sayi(yamaAyi.substring(0, 4)) : 0;
    }

    static int anaSurum(String surum) {
        return surum == null ? 0 : sayi(surum.split("\\.", -1)[0]);
    }

    static int sayi(String s) {
        try {
            return Integer.parseInt(Yazi.kirp(s));
        } catch (NumberFormatException e) {
            return 0;
        }
    }
}
