package com.gursubilisim.patchcheck.cekirdek;

import java.util.ArrayList;
import java.util.List;

public final class Hukum {
    /** Ayrıntılar tablosunun bir satırı. */
    public static final class Satir {
        public final Metin ad;
        /** Yoksa null. */
        public final Metin rom, recovery;
        /** İki taraf karşılaştırılmadıysa null. */
        public final Boolean ayni;

        Satir(Metin ad, Metin rom, Metin recovery, Boolean ayni) {
            this.ad = ad;
            this.rom = rom;
            this.recovery = recovery;
            this.ayni = ayni;
        }
    }

    public final HukumKodu kod;
    public Renk renk;
    /** Ne yapmalı, tek cümle. */
    public Metin baslik;
    /** Neden. */
    public final List<Metin> gerekceler = new ArrayList<>();
    /** Hükmü değiştirmeyen ek bilgi. */
    public final List<Metin> notlar = new ArrayList<>();
    public final List<Satir> tablo = new ArrayList<>();
    /** Başlık v4: yüklenmeyecek modül sayısı. */
    int uyusmayanModul;

    Hukum(HukumKodu kod, Renk renk, Ileti baslik, Object... degerler) {
        this.kod = kod;
        this.renk = renk;
        this.baslik = Metin.al(baslik, degerler);
    }

    Hukum neden(Ileti i, Object... degerler) {
        gerekceler.add(Metin.al(i, degerler));
        return this;
    }

    Hukum not(Ileti i, Object... degerler) {
        notlar.add(Metin.al(i, degerler));
        return this;
    }
}
