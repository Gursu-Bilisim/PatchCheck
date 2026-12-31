package com.gursubilisim.patchcheck.cekirdek;

import java.util.Arrays;
import java.util.List;

/** ROM paketinden çıkarılabilen bir imaj. */
public final class PaketImaji {
    private static final List<String> ONERILEN = Arrays.asList("boot", "init_boot", "vendor_boot", "vendor_kernel_boot", "recovery", "dtbo",
            "vbmeta", "vbmeta_system", "vbmeta_vendor");
    private static final List<String> SISTEM = Arrays.asList("system", "system_ext", "system_other", "system_dlkm", "vendor", "vendor_dlkm",
            "product", "odm", "odm_dlkm", "my_product");

    public final String ad;
    public final long boyut;
    /** Paket payload.bin'li mi; değilse bilinmeyen imajın açıklaması yazılmaz. */
    public final boolean payload;

    public PaketImaji(String ad, long boyut, boolean payload) {
        this.ad = ad;
        this.boyut = boyut;
        this.payload = payload;
    }

    /** Root yaması, geri dönüş ve recovery için gereken küçük imajlar; listede işaretli gelir. */
    public boolean onerilen() {
        return ONERILEN.contains(ad);
    }

    /** Listedeki yeri: önerilenler, sistem bölümleri, sonra cihaz yazılımı. */
    int sira() {
        return onerilen() ? ONERILEN.indexOf(ad) : SISTEM.contains(ad) ? 100 : 200;
    }

    /** Bilinmiyorsa null. */
    public Metin aciklama() {
        switch (ad) {
            case "boot":
                return Metin.al(Ileti.A_CEKIRDEK);
            case "init_boot":
                return Metin.al(Ileti.A_GENEL_RAMDISK);
            case "vendor_boot":
                return Metin.al(Ileti.A_URETICI_RAMDISK);
            case "vendor_kernel_boot":
                return Metin.al(Ileti.A_CEKIRDEK_MODULLERI);
            case "recovery":
                return Metin.al(Ileti.A_RECOVERY);
            case "dtbo":
                return Metin.al(Ileti.A_AYGIT_AGACI);
            case "vbmeta":
            case "vbmeta_system":
            case "vbmeta_vendor":
                return Metin.al(Ileti.A_DOGRULANMIS_ACILIS);
            default:
                return SISTEM.contains(ad) ? Metin.al(Ileti.A_SISTEM) : payload ? Metin.al(Ileti.A_CIHAZ_YAZILIMI) : null;
        }
    }
}
