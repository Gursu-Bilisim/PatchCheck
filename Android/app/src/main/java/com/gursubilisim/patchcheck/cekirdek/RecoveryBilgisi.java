package com.gursubilisim.patchcheck.cekirdek;

public final class RecoveryBilgisi {
    /** Dosyanın adı. */
    public final String ad;
    /** Zip ya da tar içindeki imajın adı; dosya imajın kendisiyse null. */
    String icAd;
    ImajBilgisi imaj;

    RecoveryBilgisi(String ad) {
        this.ad = ad;
    }

    public ImajBilgisi imaj() {
        return imaj;
    }
}
