package com.gursubilisim.patchcheck.cekirdek;

import java.io.IOException;

/** Kullanıcıya gösterilecek hata. Bu hata varsa hüküm verilmez. */
public final class UyumHatasi extends Durduran {
    public final transient Metin ileti;
    /** Sorun dosyada değil telefonda: yer ya da bellek yetmedi, dosya okunamadı. Bozuk dosya sayılıp geçilmez. */
    final boolean ortam;

    UyumHatasi(Metin ileti) {
        this(ileti, null);
    }

    UyumHatasi(Metin ileti, Throwable neden) {
        this(ileti, neden, false);
    }

    private UyumHatasi(Metin ileti, Throwable neden, boolean ortam) {
        super(neden);
        this.ileti = ileti;
        this.ortam = ortam;
    }

    static UyumHatasi ortam(Metin ileti, Throwable neden) {
        return new UyumHatasi(ileti, neden, true);
    }

    /** Seçilen klasörün sağlayıcısı, dosyanın istenen yerine yazmaya izin vermiyor (bulut klasörleri). */
    public static UyumHatasi klasorUygunDegil() {
        return ortam(Metin.al(Ileti.KLASOR_UYGUN_DEGIL), null);
    }

    static UyumHatasi klasoreYazilamadi(IOException e) {
        return ortam(Depo.yerBitti(e) ? Metin.al(Ileti.KLASOR_DOLDU) : Metin.al(Ileti.KLASORE_YAZILAMADI, String.valueOf(e.getMessage())), e);
    }

    @Override
    public String getMessage() {
        return ileti.toString();
    }
}
