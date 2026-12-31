package com.gursubilisim.patchcheck.cekirdek;

/** Uzun süren okumayı durdurmak için. Okuyan iş parçacığı her blokta {@link #denetle()} çağırır. */
public final class Iptal {
    private volatile boolean istendi;
    private final Iptal ust;

    public Iptal() {
        this(null);
    }

    /** Üsttekinin iptalini de sayar. */
    Iptal(Iptal ust) {
        this.ust = ust;
    }

    public void iste() {
        istendi = true;
    }

    public void denetle() {
        if (istendi) throw new IptalEdildi();
        if (ust != null) ust.denetle();
    }
}
