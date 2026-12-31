package com.gursubilisim.patchcheck.cekirdek;

import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/**
 * Küçük JSON okuyucu: nesne Map, dizi List, sayı Double, yazı String. org.json Android'in içindedir ama JVM testlerinde
 * çalışmaz.
 */
final class Json {
    private final String s;
    private int p;

    private Json(String s) {
        this.s = s;
    }

    static Object coz(String metin) {
        Json j = new Json(metin.startsWith("\uFEFF") ? metin.substring(1) : metin);
        Object o = j.deger();
        j.bosluk();
        if (j.p != j.s.length()) throw j.hata();
        return o;
    }

    private IllegalArgumentException hata() {
        return new IllegalArgumentException("JSON: " + p);
    }

    private void bosluk() {
        while (p < s.length() && " \t\r\n".indexOf(s.charAt(p)) >= 0) p++;
    }

    private char bak() {
        bosluk();
        if (p >= s.length()) throw hata();
        return s.charAt(p);
    }

    private boolean ye(char c) {
        if (bak() != c) return false;
        p++;
        return true;
    }

    private void bekle(char c) {
        if (!ye(c)) throw hata();
    }

    private Object deger() {
        char c = bak();
        if (c == '{') {
            p++;
            Map<String, Object> m = new LinkedHashMap<>();
            if (ye('}')) return m;
            do {
                bak();
                String ad = yazi();
                bekle(':');
                m.put(ad, deger());
            } while (ye(','));
            bekle('}');
            return m;
        }
        if (c == '[') {
            p++;
            List<Object> l = new ArrayList<>();
            if (ye(']')) return l;
            do l.add(deger()); while (ye(','));
            bekle(']');
            return l;
        }
        if (c == '"') return yazi();
        int b = p;
        while (p < s.length() && ",]} \t\r\n".indexOf(s.charAt(p)) < 0) p++;
        String t = s.substring(b, p);
        switch (t) {
            case "true":
                return Boolean.TRUE;
            case "false":
                return Boolean.FALSE;
            case "null":
                return null;
            default:
                return Double.valueOf(t);
        }
    }

    private String yazi() {
        bekle('"');
        StringBuilder o = new StringBuilder();
        while (true) {
            if (p >= s.length()) throw hata();
            char c = s.charAt(p++);
            if (c == '"') return o.toString();
            if (c != '\\') {
                o.append(c);
                continue;
            }
            if (p >= s.length()) throw hata();
            c = s.charAt(p++);
            int k = "bfnrt".indexOf(c);
            if (k >= 0) o.append("\b\f\n\r\t".charAt(k));
            else if (c == 'u') {
                if (p + 4 > s.length()) throw hata();
                o.append((char) Integer.parseInt(s.substring(p, p + 4), 16));
                p += 4;
            } else o.append(c);
        }
    }
}
