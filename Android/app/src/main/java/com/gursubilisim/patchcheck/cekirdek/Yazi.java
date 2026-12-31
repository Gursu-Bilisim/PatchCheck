package com.gursubilisim.patchcheck.cekirdek;

final class Yazi {
    private Yazi() {
    }

    /**
     * Baştaki ve sondaki boşlukları atar. String.trim() boşluk olmayan denetim karakterlerini de atar; bozuk bir cihaz adı
     * o zaman sağlam görünür.
     */
    static String kirp(String s) {
        int b = 0, z = s.length();
        while (b < z && bosluk(s.charAt(b))) b++;
        while (z > b && bosluk(s.charAt(z - 1))) z--;
        return s.substring(b, z);
    }

    private static boolean bosluk(char c) {
        return c == ' ' || c >= '\t' && c <= '\r' || c == '\u0085' || Character.isSpaceChar(c);
    }
}
