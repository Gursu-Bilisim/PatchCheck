package com.gursubilisim.patchcheck.cekirdek;

import java.nio.charset.StandardCharsets;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.Map;

/** Bir çekirdek modülünün (.ko) yüklenip yüklenmeyeceğini belirleyen bilgileri. */
public final class Modul {
    /** Dosya adı; '-' yerine '_' (çekirdek ikisini ayırmaz). */
    final String ad;
    final String ozet;
    /** vermagic'teki çekirdek sürümü; okunamadıysa null. */
    String surum;
    /** Kullandığı semboller ve beklediği CRC (__versions). Çekirdek, CRC tutmazsa modülü yüklemez. */
    final Map<String, Integer> istekler = new LinkedHashMap<>();
    /** Öteki modüllere sunduğu semboller ve CRC'leri. CRC okunamadıysa değer null'dır. */
    final Map<String, Integer> sunulan = new LinkedHashMap<>();
    /** false: ELF okunamadı ya da sembol sürümü yok; karşılaştırma eksik kalır. */
    boolean okundu;

    private Modul(String ad, String ozet) {
        this.ad = ad;
        this.ozet = ozet;
    }

    static String adiDuzelt(String yol) {
        return yol.substring(yol.lastIndexOf('/') + 1).replace('-', '_');
    }

    static Modul oku(String yol, byte[] d) {
        Modul m = new Modul(adiDuzelt(yol), Veri.onaltilik(Veri.sha256().digest(d)));
        Elf e = Elf.ac(d);
        if (e == null) return m;
        Bolum bilgi = e.bolumler.get(".modinfo");
        if (bilgi != null)
            for (String s : e.yazilar(bilgi))
                if (s.startsWith("vermagic=")) {
                    int b = s.indexOf(' ');
                    m.surum = s.substring(9, b < 0 ? s.length() : b);
                    break;
                }
        Bolum adlar = e.bolumler.get("__ksymtab_strings");
        if (adlar != null) for (String s : e.yazilar(adlar)) if (!s.isEmpty()) m.sunulan.put(s, null);
        m.crcleriOku(e);
        m.istekleriOku(e);
        return m;
    }

    /** __versions: 64 baytlık kayıtlar; 4 bayt CRC, 4 boş, 56 bayt ad. */
    private void istekleriOku(Elf e) {
        Bolum v = e.bolumler.get("__versions");
        if (v == null || v.boy == 0 || v.boy % 64 != 0) return;
        for (int i = v.bas; i < v.bas + v.boy; i += 64) {
            int a = i + 8, z = a;
            while (z < a + 56 && e.d[z] != 0) z++;
            boolean gecerli = z > a;
            for (int k = a; k < z && gecerli; k++) gecerli = e.d[k] >= 0x21 && e.d[k] <= 0x7E;
            if (!gecerli) {
                istekler.clear();
                return;
            }
            istekler.put(Elf.yazi(e.d, a, z), e.i32(i));
        }
        okundu = true;
    }

    /** "__crc_ad" sembolü ya CRC'nin kendisidir (SHN_ABS) ya da __kcrctab bölümündeki yerini gösterir. */
    private void crcleriOku(Elf e) {
        Bolum st = e.bolumler.get(".symtab"), adlar = e.bolumler.get(".strtab");
        if (sunulan.isEmpty() || st == null || adlar == null) return;
        for (int i = st.bas; i + 24 <= st.bas + st.boy; i += 24) {
            long a = e.u32(i);
            if (a >= adlar.boy) continue;
            int b = adlar.bas + (int) a, son = adlar.bas + adlar.boy;
            if (!e.baslar(b, son, "__crc_")) continue;
            int z = b + 6;
            while (z < son && e.d[z] != 0) z++;
            if (z == son) continue;
            String s = Elf.yazi(e.d, b + 6, z);
            if (!sunulan.containsKey(s)) continue;
            int bolum = e.u16(i + 6);
            long deger = e.i64(i + 8);
            if (bolum == 0xFFF1) sunulan.put(s, (int) deger);
            else if (bolum > 0 && bolum < e.adet) {
                long yer = e.i64((int) (e.tablo + bolum * 64L + 24)) + deger;
                if (yer >= 0 && yer + 4 <= e.d.length) sunulan.put(s, e.i32((int) yer));
            }
        }
    }

    private static final class Bolum {
        final int bas, boy;

        Bolum(long bas, long boy) {
            this.bas = (int) bas;
            this.boy = (int) boy;
        }
    }

    /** 64 bit little-endian ELF'in bölüm tablosu. */
    private static final class Elf {
        final byte[] d;
        final Map<String, Bolum> bolumler = new HashMap<>();
        long tablo;
        int adet;

        private Elf(byte[] d) {
            this.d = d;
        }

        static Elf ac(byte[] d) {
            if (d.length < 64 || d[0] != 0x7F || d[1] != 'E' || d[2] != 'L' || d[3] != 'F' || d[4] != 2) return null;
            Elf e = new Elf(d);
            e.tablo = e.i64(40);
            e.adet = e.u16(60);
            int boy = e.u16(58), adBolumu = e.u16(62);
            if (boy != 64 || adBolumu >= e.adet || e.tablo <= 0 || e.tablo > d.length - (long) e.adet * boy) return null;
            Bolum[] b = new Bolum[e.adet];
            for (int i = 0; i < e.adet; i++) {
                int h = (int) e.tablo + i * 64;
                long tur = e.u32(h + 4), bas = e.i64(h + 24), n = e.i64(h + 32);
                if (tur == 8 || tur == 0) continue;   // NOBITS ve NULL dosyada yer tutmaz
                if (bas < 0 || n < 0 || n > d.length || bas > d.length - n) return null;
                b[i] = new Bolum(bas, n);
            }
            Bolum adlar = b[adBolumu];
            if (adlar == null) return e;
            for (int i = 0; i < e.adet; i++) {
                long a = e.u32((int) e.tablo + i * 64);
                if (b[i] == null || a >= adlar.boy) continue;
                int o = adlar.bas + (int) a, z = o;
                while (z < adlar.bas + adlar.boy && d[z] != 0) z++;
                if (z > o && z < adlar.bas + adlar.boy) e.bolumler.put(yazi(d, o, z), b[i]);
            }
            return e;
        }

        int u16(int o) {
            return (d[o] & 0xFF) | (d[o + 1] & 0xFF) << 8;
        }

        int i32(int o) {
            return u16(o) | u16(o + 2) << 16;
        }

        long u32(int o) {
            return i32(o) & 0xFFFFFFFFL;
        }

        long i64(int o) {
            return u32(o) | (long) i32(o + 4) << 32;
        }

        boolean baslar(int o, int son, String s) {
            if (o + s.length() > son) return false;
            for (int i = 0; i < s.length(); i++) if (d[o + i] != s.charAt(i)) return false;
            return true;
        }

        String[] yazilar(Bolum b) {
            return yazi(d, b.bas, b.bas + b.boy).split("\0", -1);
        }

        static String yazi(byte[] d, int bas, int son) {
            return new String(d, bas, son - bas, StandardCharsets.ISO_8859_1);
        }
    }
}
