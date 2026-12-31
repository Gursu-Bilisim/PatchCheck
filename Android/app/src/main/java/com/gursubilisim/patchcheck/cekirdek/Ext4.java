package com.gursubilisim.patchcheck.cekirdek;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Deque;
import java.util.HashSet;
import java.util.List;
import java.util.Locale;
import java.util.Set;

/** vendor_dlkm imajındaki (ext4) modüller. Dosyalar parçalı durabildiği için extent'ler izlenir. */
final class Ext4 {
    private static final int UST = 1024;   // superblock
    private final Veri v;
    private final long blok, inodeGrup, tanimlar;
    private final int inodeBoyu, tanimBoyu;
    private final boolean bit64;

    private Ext4(Veri v) throws IOException {
        this.v = v;
        long us = v.u32(UST + 24);
        if (us > 6) throw new IOException("ext4");
        blok = 1024L << us;
        inodeGrup = v.u32(UST + 40);
        inodeBoyu = v.u16(UST + 88);
        bit64 = (v.u32(UST + 96) & 0x80) != 0;
        tanimBoyu = bit64 ? v.u16(UST + 254) : 32;
        tanimlar = (v.u32(UST + 20) + 1) * blok;
        if (inodeGrup == 0 || inodeBoyu < 128 || tanimBoyu < 32) throw new IOException("ext4");
    }

    /** Bütün modüller; imaj ext4 değilse (erofs gibi) ya da bozuksa null. */
    static List<Modul> moduller(Veri v, Iptal iptal) {
        if (v.boy() <= 2048 || v.u16(UST + 56) != 0xEF53) return null;
        try {
            return new Ext4(v).topla(iptal);
        } catch (Durduran e) {
            throw e;
        } catch (IOException | RuntimeException e) {
            return null;
        }
    }

    private long inode(long no) {
        long t = tanimlar + (no - 1) / inodeGrup * tanimBoyu;
        long tablo = v.u32(t + 8) | (bit64 && tanimBoyu >= 64 ? v.u32(t + 40) << 32 : 0);
        return tablo * blok + (no - 1) % inodeGrup * inodeBoyu;
    }

    private byte[] icerik(long no) throws IOException {
        long i = inode(no), boy = v.u32(i + 4) | v.u32(i + 108) << 32;
        if (boy < 0 || boy > v.boy()) throw new IOException("ext4: size");
        byte[] o = new byte[(int) boy];
        if (boy == 0) return o;
        if ((v.u32(i + 32) & 0x80000) == 0) throw new IOException("ext4: inode without extents");
        extentler(i + 40, o, 0);
        return o;
    }

    private void extentler(long h, byte[] o, int derinlik) throws IOException {
        if (v.u16(h) != 0xF30A || derinlik > 5) throw new IOException("ext4: extent");
        int n = v.u16(h + 2), kat = v.u16(h + 6);
        for (int k = 0; k < n; k++) {
            long e = h + 12 + k * 12L;
            if (kat > 0) {
                extentler((v.u32(e + 4) | (long) v.u16(e + 8) << 32) * blok, o, derinlik + 1);
                continue;
            }
            int uz = v.u16(e + 4);
            if (uz > 32768) continue;   // ayrılmış ama yazılmamış: sıfır
            long hedef = v.u32(e) * blok, kaynak = (v.u32(e + 8) | (long) v.u16(e + 6) << 32) * blok;
            long b = Math.min(uz * blok, o.length - hedef);
            if (b > 0) v.oku(kaynak, o, (int) hedef, (int) b);
        }
    }

    private List<Modul> topla(Iptal iptal) throws IOException {
        List<Modul> l = new ArrayList<>();
        Deque<Long> sira = new ArrayDeque<>();
        Set<Long> gorulen = new HashSet<>();
        sira.push(2L);
        while (!sira.isEmpty()) {
            long no = sira.pop();
            if (!gorulen.add(no)) continue;
            byte[] ham = icerik(no);
            Veri z = Veri.dizi(ham);
            for (int p = 0; p + 8 <= ham.length; ) {
                iptal.denetle();
                long c = z.u32(p);
                int uz = z.u16(p + 4), adBoyu = z.u8(p + 6);
                if (uz < 8 || p + uz > ham.length || 8 + adBoyu > uz) throw new IOException("ext4: directory");
                if (c != 0 && adBoyu > 0) {
                    String s = new String(ham, p + 8, adBoyu, StandardCharsets.UTF_8);
                    int tur = v.u16(inode(c)) & 0xF000;
                    if (tur == 0x4000 && !s.equals(".") && !s.equals("..")) sira.push(c);
                    else if (tur == 0x8000 && s.toLowerCase(Locale.ROOT).endsWith(".ko")) l.add(Modul.oku(s, icerik(c)));
                }
                p += uz;
            }
        }
        return l;
    }
}
