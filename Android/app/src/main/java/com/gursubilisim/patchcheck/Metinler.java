package com.gursubilisim.patchcheck;

import android.content.res.Resources;

import com.gursubilisim.patchcheck.cekirdek.Ileti;
import com.gursubilisim.patchcheck.cekirdek.Metin;

/** Çekirdeğin cümleleri için strings.xml. */
final class Metinler implements Metin.Kaynak {
    private final Resources r;

    Metinler(Resources r) {
        this.r = r;
    }

    @Override
    public String dil() {
        return r.getString(R.string.dil_kodu);
    }

    @Override
    public String kalip(Ileti i) {
        return r.getString(kaynak(i));
    }

    /** Ad ile arama (getIdentifier) yerine: eksik kaynak derlemede yakalanır. */
    private static int kaynak(Ileti i) {
        switch (i) {
            case B_BASKA_CIHAZ:
                return R.string.b_baska_cihaz;
            case B_CIHAZ_BILINMIYOR:
                return R.string.b_cihaz_bilinmiyor;
            case B_CIHAZI_DENETLEYIN:
                return R.string.b_cihazi_denetleyin;
            case B_ROMA_BAGLI_DEGIL:
                return R.string.b_roma_bagli_degil;
            case B_ANDROID_ACILMAZ:
                return R.string.b_android_acilmaz;
            case B_MODUL_YUKLENMEZ:
                return R.string.b_modul_yuklenmez;
            case B_YUKSEK:
                return R.string.b_yuksek;
            case B_VENDOR_BOOT_UYAR:
                return R.string.b_vendor_boot_uyar;
            case B_VENDOR_BOOT_DUSUK:
                return R.string.b_vendor_boot_dusuk;
            case B_VENDOR_BOOT_ALT_SURUM:
                return R.string.b_vendor_boot_alt_surum;
            case B_KENDI_IMAJI:
                return R.string.b_kendi_imaji;
            case B_V4_DUSUK:
                return R.string.b_v4_dusuk;
            case B_V4_OLCULMEDI:
                return R.string.b_v4_olculmedi;
            case B_RECOVERY_UYAR:
                return R.string.b_recovery_uyar;
            case B_RECOVERY_DUSUK:
                return R.string.b_recovery_dusuk;
            case B_RECOVERY_ALT_SURUM:
                return R.string.b_recovery_alt_surum;
            case B_FSCRYPT:
                return R.string.b_fscrypt;
            case B_YEDEKLEYIN:
                return R.string.b_yedekleyin;
            case B_BELIRSIZ:
                return R.string.b_belirsiz;
            case N_CIHAZ_BILINMIYOR:
                return R.string.n_cihaz_bilinmiyor;
            case N_CIHAZ_KARSILASTIRILMADI:
                return R.string.n_cihaz_karsilastirilmadi;
            case N_ZIP_SECIN:
                return R.string.n_zip_secin;
            case N_AYNI_CIHAZSA:
                return R.string.n_ayni_cihazsa;
            case N_COZMEZ:
                return R.string.n_cozmez;
            case N_VERI_OKUNAMAZ:
                return R.string.n_veri_okunamaz;
            case N_CEKIRDEK_OKUNAMADI:
                return R.string.n_cekirdek_okunamadi;
            case N_MODUL_YOK:
                return R.string.n_modul_yok;
            case N_MODUL_BASKA:
                return R.string.n_modul_baska;
            case N_DERLEYICI_OKUNAMADI:
                return R.string.n_derleyici_okunamadi;
            case N_DERLEYICI_BASKA:
                return R.string.n_derleyici_baska;
            case N_MODUL_UYAR:
                return R.string.n_modul_uyar;
            case N_KENDI_VENDOR_BOOTU:
                return R.string.n_kendi_vendor_bootu;
            case N_KENDI_IMAJI:
                return R.string.n_kendi_imaji;
            case N_GKI_DEGIL:
                return R.string.n_gki_degil;
            case N_KMI_BASKA:
                return R.string.n_kmi_baska;
            case N_ROM_VENDOR_BOOT_YOK:
                return R.string.n_rom_vendor_boot_yok;
            case N_SEMBOL:
                return R.string.n_sembol;
            case N_MODULLER_AYNI:
                return R.string.n_moduller_ayni;
            case N_KARSILASTIRMA_EKSIK:
                return R.string.n_karsilastirma_eksik;
            case N_CRC_TUTUYOR:
                return R.string.n_crc_tutuyor;
            case N_V4_KURALI:
                return R.string.n_v4_kurali;
            case N_RECOVERY_PARCASI:
                return R.string.n_recovery_parcasi;
            case N_VENDOR_BOOT_YAZAR:
                return R.string.n_vendor_boot_yazar;
            case N_VENDOR_BOOT_YAZMAZ_UYMAZ:
                return R.string.n_vendor_boot_yazmaz_uymaz;
            case N_VENDOR_BOOT_YAZMAZ:
                return R.string.n_vendor_boot_yazmaz;
            case N_FSCRYPT:
                return R.string.n_fscrypt;
            case N_YER_TUTUCU:
                return R.string.n_yer_tutucu;
            case N_BASKA_ROM_OLCULMEDI:
                return R.string.n_baska_rom_olculmedi;
            case N_FSTAB_OKUNAMADI:
                return R.string.n_fstab_okunamadi;
            case N_METADATA_VAR:
                return R.string.n_metadata_var;
            case N_METADATA_YOK:
                return R.string.n_metadata_yok;
            case N_ROM_YAMASI_YOK:
                return R.string.n_rom_yamasi_yok;
            case N_RECOVERY_YAMASI_YOK:
                return R.string.n_recovery_yamasi_yok;
            case N_YAMA_AYNI:
                return R.string.n_yama_ayni;
            case N_RAMDISK_OKUNAMADI:
                return R.string.n_ramdisk_okunamadi;
            case N_DEGERLER:
                return R.string.n_degerler;
            case N_YUKSEK:
                return R.string.n_yuksek;
            case N_DUSUK:
                return R.string.n_dusuk;
            case N_ALT_SURUM:
                return R.string.n_alt_surum;
            case T_IMAJ:
                return R.string.t_imaj;
            case T_CIHAZ:
                return R.string.t_cihaz;
            case T_ANDROID:
                return R.string.t_android;
            case T_YAMA:
                return R.string.t_yama;
            case T_CEKIRDEK:
                return R.string.t_cekirdek;
            case T_KMI:
                return R.string.t_kmi;
            case T_MODUL_SAYISI:
                return R.string.t_modul_sayisi;
            case T_CEKIRDEK_MODUL:
                return R.string.t_cekirdek_modul;
            case T_DERLEYICI:
                return R.string.t_derleyici;
            case T_FSCRYPT:
                return R.string.t_fscrypt;
            case T_METADATA:
                return R.string.t_metadata;
            case T_ROM_YAZAR:
                return R.string.t_rom_yazar;
            case D_BOOT:
                return R.string.d_boot;
            case D_VENDOR_BOOT:
                return R.string.d_vendor_boot;
            case D_RECOVERY:
                return R.string.d_recovery;
            case D_BOLUMLER:
                return R.string.d_bolumler;
            case D_EVET:
                return R.string.d_evet;
            case D_HAYIR:
                return R.string.d_hayir;
            case A_CEKIRDEK:
                return R.string.a_cekirdek;
            case A_GENEL_RAMDISK:
                return R.string.a_genel_ramdisk;
            case A_URETICI_RAMDISK:
                return R.string.a_uretici_ramdisk;
            case A_CEKIRDEK_MODULLERI:
                return R.string.a_cekirdek_modulleri;
            case A_RECOVERY:
                return R.string.a_recovery;
            case A_AYGIT_AGACI:
                return R.string.a_aygit_agaci;
            case A_DOGRULANMIS_ACILIS:
                return R.string.a_dogrulanmis_acilis;
            case A_SISTEM:
                return R.string.a_sistem;
            case A_CIHAZ_YAZILIMI:
                return R.string.a_cihaz_yazilimi;
            case R_KURAL:
                return R.string.r_kural;
            case R_SONUC:
                return R.string.r_sonuc;
            case IMAJ_DEGIL:
                return R.string.imaj_degil;
            case IMAJ_EKSIK:
                return R.string.imaj_eksik;
            case BOLUM_SIFIR:
                return R.string.bolum_sifir;
            case BOLUM_SIGMIYOR:
                return R.string.bolum_sigmiyor;
            case RAMDISK_YARIM:
                return R.string.ramdisk_yarim;
            case RAMDISK_ACILAMADI:
                return R.string.ramdisk_acilamadi;
            case VENDOR_BOOT_SURUMU:
                return R.string.vendor_boot_surumu;
            case VENDOR_BOOT_RAMDISK:
                return R.string.vendor_boot_ramdisk;
            case PROP_YOK:
                return R.string.prop_yok;
            case ROM_DEGIL:
                return R.string.rom_degil;
            case RECOVERY_DEGIL:
                return R.string.recovery_degil;
            case PAYLOAD_BOOT_YOK:
                return R.string.payload_boot_yok;
            case PAYLOAD_OZETSIZ:
                return R.string.payload_ozetsiz;
            case PAYLOAD_EKSIK:
                return R.string.payload_eksik;
            case PAYLOAD_ARTIMLI:
                return R.string.payload_artimli;
            case PAYLOAD_BOZUK:
                return R.string.payload_bozuk;
            case PAYLOAD_OKUNAMADI:
                return R.string.payload_okunamadi;
            case COK_BUYUK:
                return R.string.cok_buyuk;
            case ZIP_BOZUK:
                return R.string.zip_bozuk;
            case DOSYA_BOZUK:
                return R.string.dosya_bozuk;
            case DOSYA_OKUNAMADI:
                return R.string.dosya_okunamadi;
            case GECICI_YAZILAMADI:
                return R.string.gecici_yazilamadi;
            case YER_YOK:
                return R.string.yer_yok;
            case IMAJ_ADI_GECERSIZ:
                return R.string.imaj_adi_gecersiz;
            case KLASORDE_YER_YOK:
                return R.string.klasorde_yer_yok;
            case KLASOR_DOLDU:
                return R.string.klasor_doldu;
            case KLASORE_YAZILAMADI:
                return R.string.klasore_yazilamadi;
            case KLASOR_UYGUN_DEGIL:
                return R.string.klasor_uygun_degil;
            case BELLEK_YOK:
                return R.string.bellek_yok;
            default:
                throw new IllegalArgumentException(i.name());
        }
    }
}
