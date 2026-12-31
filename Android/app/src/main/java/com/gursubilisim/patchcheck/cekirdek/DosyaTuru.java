package com.gursubilisim.patchcheck.cekirdek;

public enum DosyaTuru {
    BILINMIYOR,
    /** Kökünde payload.bin ya da boot.img olan zip. */
    ROM_PAKETI,
    PAYLOAD,
    /** İçinde recovery imajı olan zip ya da tar. */
    RECOVERY_PAKETI,
    VENDOR_BOOT,
    /** "ANDROID!" başlıklı imaj: ROM'un boot.img'i de recovery de olabilir, kullanıcının dosyayı hangi kutuya koyduğu belirler. */
    ANDROID_IMAJI
}
