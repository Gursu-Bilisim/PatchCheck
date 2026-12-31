package com.gursubilisim.patchcheck.cekirdek;

/** Okumayı bitiren iki durumun ortak atası: hüküm verilemeyen hata ve iptal. Bozuk veri hatalarıyla birlikte yutulmamalıdır. */
public abstract class Durduran extends RuntimeException {
    Durduran(Throwable neden) {
        super(neden);
    }
}
