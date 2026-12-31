package com.gursubilisim.patchcheck.cekirdek;

import java.util.List;
import java.util.Objects;

/** Ortak/KURALLAR.md'deki hüküm sırası. Bir kural burada değişmez: önce ölçülür, sonra belge ve kural sürümü değişir. */
public final class HukumVerici {
    /** KURALLAR.md'nin başındaki sayı; test ikisini karşılaştırır. */
    public static final int KURAL_SURUMU = 2;

    /** Yer tutucu yama yılı (PLATFORM_SECURITY_PATCH := 2099-12-31 ve sonrası). */
    private static final int YER_TUTUCU_YIL = 2099;

    private HukumVerici() {
    }

    /** ROM seçilmeden verilebilen hüküm: yalnız /data'yı çözmeyen recovery'ler için. Ötekilerde null. */
    public static Hukum romsuzVer(RecoveryBilgisi rec, CihazTablolari t) {
        Metin aciklama = t.cozmez(rec.imaj.cihaz);
        if (aciklama == null) return null;
        Hukum h = romaBagliDegil(rec, aciklama);
        tablo(h, null, rec);
        return h;
    }

    public static Hukum ver(RomBilgisi rom, RecoveryBilgisi rec, CihazTablolari t) {
        Hukum h = cihazaBak(rom, rec);
        if (h == null) {
            Metin cozmez = t.cozmez(rec.imaj.cihaz);
            h = cozmez != null ? romaBagliDegil(rec, cozmez)
                    : !rec.imaj.vendorBoot ? recovery(rom, rec, t)
                    : rec.imaj.baslikSurumu == 4 ? vendorBootV4(rom, rec) : vendorBootV3(rom, rec);
        }
        if (rom.cihazlar.length == 0) cihazKarsilastirilmadi(h, rom, rec);
        if (rec.imaj.vendorBoot) kurulumNotu(h, rom);
        tablo(h, rom, rec);
        return h;
    }

    // ------------------------------------------------------------------ cihaz

    private static boolean cihazAyni(RomBilgisi rom, String cihaz) {
        for (String c : rom.cihazlar) if (c.equalsIgnoreCase(cihaz)) return true;
        return false;
    }

    private static boolean icerir(String s, String aranan) {
        for (int i = 0; i + aranan.length() <= s.length(); i++) if (s.regionMatches(true, i, aranan, 0, aranan.length())) return true;
        return false;
    }

    private static Hukum cihazaBak(RomBilgisi rom, RecoveryBilgisi rec) {
        if (rom.cihazlar.length == 0) return null;
        String c = rec.imaj.cihaz;
        if (c != null) return cihazAyni(rom, c) ? null : new Hukum(HukumKodu.YazmaCihaz, Renk.Kirmizi, Ileti.B_BASKA_CIHAZ, c, rom.cihaz());
        for (String x : rom.cihazlar) if (icerir(rec.ad, x)) return null;
        return new Hukum(HukumKodu.YazmaCihazBilinmiyor, Renk.Kirmizi, Ileti.B_CIHAZ_BILINMIYOR, rom.cihaz())
                .neden(Ileti.N_CIHAZ_BILINMIYOR, rom.cihaz());
    }

    /** Başka cihazın recovery'si aynı yama ayıyla "uyar" çıkabilir, bu yüzden yeşil hüküm sarıya iner. */
    private static void cihazKarsilastirilmadi(Hukum h, RomBilgisi rom, RecoveryBilgisi rec) {
        Metin neden = Metin.al(Ileti.N_CIHAZ_KARSILASTIRILMADI, rom.ad);
        if (h.renk != Renk.Yesil) {
            h.notlar.add(neden);
            return;
        }
        h.renk = Renk.Sari;
        h.baslik = Metin.al(Ileti.B_CIHAZI_DENETLEYIN);
        h.gerekceler.add(0, neden.ekle(Metin.al(Ileti.N_ZIP_SECIN)));
        if (rec.imaj.vendorBoot && h.kod == HukumKodu.Uyar) h.not(Ileti.N_AYNI_CIHAZSA);
    }

    private static Hukum romaBagliDegil(RecoveryBilgisi rec, Metin aciklama) {
        Hukum h = new Hukum(HukumKodu.RomaBagliDegil, Renk.Yesil, Ileti.B_ROMA_BAGLI_DEGIL).neden(Ileti.N_COZMEZ, rec.imaj.cihaz);
        h.gerekceler.add(aciklama);
        return h.neden(Ileti.N_VERI_OKUNAMAZ);
    }

    // ------------------------------------------------------------------ vendor_boot, başlık v3

    private static Hukum vendorBootV3(RomBilgisi rom, RecoveryBilgisi rec) {
        ImajBilgisi b = rom.boot, r = rec.imaj;
        Sifre sifre = sifre(rom, rec);
        Hukum h;
        if (b.cekirdek == null) h = belirsiz(Metin.al(Ileti.N_CEKIRDEK_OKUNAMADI));
        else if (r.modul == null) h = belirsiz(Metin.al(Ileti.N_MODUL_YOK));
        else if (!r.modul.equals(b.cekirdek))
            h = new Hukum(HukumKodu.YazmaModul, Renk.Kirmizi, Ileti.B_ANDROID_ACILMAZ).neden(Ileti.N_MODUL_BASKA, r.modul, b.cekirdek);
        else if (r.modulDerleyici == null || b.cekirdekDerleyici == null) h = belirsiz(Metin.al(Ileti.N_DERLEYICI_OKUNAMADI));
        else if (!r.modulDerleyici.equals(b.cekirdekDerleyici))
            h = new Hukum(HukumKodu.YazmaDerleyici, Renk.Kirmizi, Ileti.B_ANDROID_ACILMAZ)
                    .neden(Ileti.N_DERLEYICI_BASKA, b.cekirdekDerleyici, r.modulDerleyici);
        else {
            h = sifreHukmu(sifre, Ileti.B_VENDOR_BOOT_UYAR, Ileti.B_VENDOR_BOOT_DUSUK, Ileti.B_VENDOR_BOOT_ALT_SURUM);
            h.gerekceler.add(0, Metin.al(Ileti.N_MODUL_UYAR, b.cekirdek, b.cekirdekDerleyici));
        }
        if (!h.gerekceler.contains(sifre.neden)) h.gerekceler.add(sifre.neden);
        if (h.renk == Renk.Kirmizi || h.kod == HukumKodu.CozmezDusuk) h.not(Ileti.N_KENDI_VENDOR_BOOTU);
        return h;
    }

    // ------------------------------------------------------------------ vendor_boot, başlık v4

    /** Cihazda ölçüm yapılmadığı için yeşil yalnız ROM'un kendi imajına verilir. */
    private static Hukum vendorBootV4(RomBilgisi rom, RecoveryBilgisi rec) {
        ImajBilgisi r = rec.imaj, kendi = rom.vendorBoot;
        if (kendi != null && kendi.ozet != null && kendi.ozet.equals(r.ozet))
            return new Hukum(HukumKodu.Uyar, Renk.Yesil, Ileti.B_KENDI_IMAJI).neden(Ileti.N_KENDI_IMAJI);

        String kmi = ModulKarsilastirici.kmi(rom.boot.cekirdek);
        Sifre sifre = sifre(rom, rec);
        Modul baska = null;
        for (Modul m : r.moduller)
            if (m.surum != null && !Objects.equals(ModulKarsilastirici.kmi(m.surum), kmi)) {
                baska = m;
                break;
            }
        Hukum h;
        if (kmi == null) h = belirsiz(Metin.al(Ileti.N_GKI_DEGIL));
        else if (baska != null)
            h = new Hukum(HukumKodu.YazmaModul, Renk.Kirmizi, Ileti.B_ANDROID_ACILMAZ)
                    .neden(Ileti.N_KMI_BASKA, baska.ad, baska.surum, rom.boot.cekirdek);
        else if (kendi == null || kendi.moduller == null) h = belirsiz(Metin.al(Ileti.N_ROM_VENDOR_BOOT_YOK));
        else {
            ModulKarsilastirici.Sonuc m = ModulKarsilastirici.karsilastir(r.moduller, kendi.moduller, rom.dlkm);
            if (!m.uyusmayan.isEmpty()) {
                h = new Hukum(HukumKodu.YazmaSembol, Renk.Kirmizi, Ileti.B_MODUL_YUKLENMEZ)
                        .neden(Ileti.N_SEMBOL, m.uyusmayan.size(), ilkler(m.uyusmayan, 4));
                h.uyusmayanModul = m.uyusmayan.size();
            } else {
                h = sifre.kod == HukumKodu.YazmaYuksek ? new Hukum(HukumKodu.YazmaYuksek, Renk.Kirmizi, Ileti.B_YUKSEK)
                        : sifre.kod == HukumKodu.CozmezDusuk ? new Hukum(HukumKodu.CozmezDusuk, Renk.Sari, Ileti.B_V4_DUSUK)
                        : new Hukum(HukumKodu.V4Olculmedi, Renk.Sari, Ileti.B_V4_OLCULMEDI);
                if (m.hepsiAyni) h.neden(Ileti.N_MODULLER_AYNI);
                else if (m.eksik) h.neden(Ileti.N_KARSILASTIRMA_EKSIK);
                else h.neden(Ileti.N_CRC_TUTUYOR, m.ayni, m.toplam);
            }
        }
        h.gerekceler.add(sifre.neden);
        h.not(Ileti.N_V4_KURALI);
        if (r.recoveryParcasi) h.not(Ileti.N_RECOVERY_PARCASI);
        return h;
    }

    private static String ilkler(List<String> l, int n) {
        StringBuilder s = new StringBuilder();
        for (int i = 0; i < Math.min(n, l.size()); i++) s.append(i == 0 ? "" : ", ").append(l.get(i));
        return l.size() > n ? s + ", ..." : s.toString();
    }

    /** ROM kurulunca vendor_boot'ta ne kalır. */
    private static void kurulumNotu(Hukum h, RomBilgisi rom) {
        if (rom.bolumler == null) return;
        if (rom.bolumler.contains("vendor_boot")) h.not(Ileti.N_VENDOR_BOOT_YAZAR);
        else if (h.kod == HukumKodu.YazmaModul || h.kod == HukumKodu.YazmaDerleyici || h.kod == HukumKodu.YazmaSembol)
            h.not(Ileti.N_VENDOR_BOOT_YAZMAZ_UYMAZ);
        else h.not(Ileti.N_VENDOR_BOOT_YAZMAZ);
    }

    // ------------------------------------------------------------------ recovery bölümü

    private static Hukum recovery(RomBilgisi rom, RecoveryBilgisi rec, CihazTablolari t) {
        ImajBilgisi r = rec.imaj;
        FstabBilgisi romFs = rom.boot.romFstab, recFs = r.recoveryFstab;
        if (romFs != null && recFs != null && !romFs.fscrypt.equals(recFs.fscrypt))
            return new Hukum(HukumKodu.CozmezFscrypt, Renk.Sari, Ileti.B_FSCRYPT).neden(Ileti.N_FSCRYPT, romFs.fscrypt, recFs.fscrypt);

        Sifre sifre = sifre(rom, rec);
        if (sifre.kod != HukumKodu.Uyar && r.yamaYili() >= YER_TUTUCU_YIL) return yerTutucu(romFs, r, t);
        // Android ve yama başlıktan okunur. Ramdisk okunamadıysa cihaz yalnız dosya adından biliniyordur: yeşil verilmez
        if (sifre.kod == HukumKodu.Uyar && !r.ramdiskOkundu) return belirsiz(Metin.al(Ileti.N_RAMDISK_OKUNAMADI));
        Hukum h = sifreHukmu(sifre, Ileti.B_RECOVERY_UYAR, Ileti.B_RECOVERY_DUSUK, Ileti.B_RECOVERY_ALT_SURUM);
        if (!h.gerekceler.contains(sifre.neden)) h.gerekceler.add(sifre.neden);
        return h;
    }

    private static Hukum yerTutucu(FstabBilgisi romFs, ImajBilgisi r, CihazTablolari t) {
        Metin olcum = t.yerTutucuMetadata(r.cihaz);
        if (olcum == null && romFs != null && !romFs.metadataSifreleme) olcum = t.yerTutucu(r.cihaz);
        if (olcum != null) {
            Hukum h = new Hukum(HukumKodu.UyarYerTutucu, Renk.Yesil, Ileti.B_RECOVERY_UYAR).neden(Ileti.N_YER_TUTUCU, r.androidSurumu, r.yamaAyi);
            h.gerekceler.add(olcum);
            return h.not(Ileti.N_BASKA_ROM_OLCULMEDI);
        }
        return new Hukum(HukumKodu.YerTutucuOlculmedi, Renk.Sari, Ileti.B_YEDEKLEYIN)
                .neden(Ileti.N_YER_TUTUCU, r.androidSurumu, r.yamaAyi)
                .neden(romFs == null ? Ileti.N_FSTAB_OKUNAMADI : romFs.metadataSifreleme ? Ileti.N_METADATA_VAR : Ileti.N_METADATA_YOK);
    }

    // ------------------------------------------------------------------ Android sürümü ve yama

    private static final class Sifre {
        final HukumKodu kod;
        final Metin neden;

        Sifre(HukumKodu kod, Metin neden) {
            this.kod = kod;
            this.neden = neden;
        }
    }

    /**
     * Keymaster anahtarı Android sürümüne ve yama ayına bağlar. Düşük değerde anahtar reddedilir ve değişmez; yüksek
     * değerde yükseltilebilir, ROM kendi /data'sını açamaz. Bu yüzden yükseğe önce bakılır.
     */
    private static Sifre sifre(RomBilgisi rom, RecoveryBilgisi rec) {
        ImajBilgisi r = rec.imaj;
        String android = rom.androidSurumu(), yama = rom.yamaAyi();
        if (yama == null || android == null) return new Sifre(HukumKodu.Belirsiz, Metin.al(Ileti.N_ROM_YAMASI_YOK));
        if (r.yamaAyi == null || r.androidSurumu == null) return new Sifre(HukumKodu.Belirsiz, Metin.al(Ileti.N_RECOVERY_YAMASI_YOK));

        int fark = r.yamaAyi.compareTo(yama), ana = Integer.compare(r.androidAna(), rom.androidAna());
        if (fark == 0 && r.androidSurumu.equals(android)) return new Sifre(HukumKodu.Uyar, Metin.al(Ileti.N_YAMA_AYNI, rom.androidAna(), yama));
        if (ana == 0 && fark == 0) return new Sifre(HukumKodu.AltSurumFarkli, Metin.al(Ileti.N_ALT_SURUM, r.androidSurumu, android));
        Metin deger = Metin.al(Ileti.N_DEGERLER, r.androidAna(), r.yamaTarihi, rom.androidAna(), rom.yama());
        return ana > 0 || fark > 0 ? new Sifre(HukumKodu.YazmaYuksek, deger.ekle(Metin.al(Ileti.N_YUKSEK)))
                : new Sifre(HukumKodu.CozmezDusuk, deger.ekle(Metin.al(Ileti.N_DUSUK)));
    }

    private static Hukum sifreHukmu(Sifre s, Ileti uyar, Ileti dusuk, Ileti altSurum) {
        switch (s.kod) {
            case Uyar:
                return new Hukum(s.kod, Renk.Yesil, uyar);
            case YazmaYuksek:
                return new Hukum(s.kod, Renk.Kirmizi, Ileti.B_YUKSEK);
            case CozmezDusuk:
                return new Hukum(s.kod, Renk.Sari, dusuk);
            case AltSurumFarkli:
                return new Hukum(s.kod, Renk.Sari, altSurum);
            default:
                return belirsiz(s.neden);
        }
    }

    private static Hukum belirsiz(Metin neden) {
        Hukum h = new Hukum(HukumKodu.Belirsiz, Renk.Sari, Ileti.B_BELIRSIZ);
        h.gerekceler.add(neden);
        return h;
    }

    // ------------------------------------------------------------------ ayrıntılar

    private static void tablo(Hukum h, RomBilgisi rom, RecoveryBilgisi rec) {
        ImajBilgisi b = rom == null ? null : rom.boot, r = rec.imaj;
        Metin imaj = Metin.al(r.vendorBoot ? Ileti.D_VENDOR_BOOT : Ileti.D_RECOVERY, r.baslikSurumu);
        satir(h, Ileti.T_IMAJ, b == null ? null : Metin.al(Ileti.D_BOOT, b.baslikSurumu), rec.icAd == null ? imaj : imaj.ekle(duz("(" + rec.icAd + ")")), null);
        satir(h, Ileti.T_CIHAZ, rom == null ? null : rom.cihaz(), r.cihaz, rom != null && cihazAyni(rom, r.cihaz));
        karsilastir(h, Ileti.T_ANDROID, rom == null ? null : rom.androidSurumu(), r.androidSurumu);
        satir(h, Ileti.T_YAMA, rom == null ? null : rom.yama(), r.yamaTarihi, rom != null && Objects.equals(rom.yamaAyi(), r.yamaAyi));
        String cekirdek = b == null ? null : b.cekirdek;
        if (r.moduller != null) {
            satir(h, Ileti.T_CEKIRDEK, cekirdek, null, null);
            karsilastir(h, Ileti.T_KMI, ModulKarsilastirici.kmi(cekirdek), ModulKarsilastirici.kmi(r.modul));
            boolean var = rom != null && rom.vendorBoot != null && rom.vendorBoot.moduller != null;
            satir(h, Ileti.T_MODUL_SAYISI, var ? String.valueOf(rom.vendorBoot.moduller.size()) : null, String.valueOf(r.moduller.size()), null);
        } else if (r.vendorBoot) {
            karsilastir(h, Ileti.T_CEKIRDEK_MODUL, cekirdek, r.modul);
            karsilastir(h, Ileti.T_DERLEYICI, clang(b == null ? null : b.cekirdekDerleyici), clang(r.modulDerleyici));
        } else {
            // recovery kendi çekirdeğiyle açılır; ROM'unkiyle aynı olması gerekmez
            satir(h, Ileti.T_CEKIRDEK, cekirdek, r.cekirdek, null);
            FstabBilgisi x = b == null ? null : b.romFstab, y = r.recoveryFstab;
            karsilastir(h, Ileti.T_FSCRYPT, x == null ? null : x.fscrypt, y == null ? null : y.fscrypt);
            satir(h, Ileti.T_METADATA, evetHayir(x), evetHayir(y), null);
        }
        if (rom != null && rom.bolumler != null) {
            StringBuilder s = new StringBuilder();
            for (String x : rom.bolumler)
                if (x.equals("boot") || x.equals("init_boot") || x.equals("vendor_boot") || x.equals("dtbo") || x.equals("recovery"))
                    s.append(s.length() == 0 ? "" : ", ").append(x);
            satir(h, Ileti.T_ROM_YAZAR, Metin.al(Ileti.D_BOLUMLER, rom.bolumler.size(), s), null, null);
        }
    }

    private static void karsilastir(Hukum h, Ileti ad, String rom, String recovery) {
        satir(h, ad, rom, recovery, Objects.equals(rom, recovery));
    }

    private static void satir(Hukum h, Ileti ad, String rom, String recovery, Boolean ayni) {
        satir(h, ad, duz(rom), duz(recovery), ayni);
    }

    private static void satir(Hukum h, Ileti ad, Metin rom, Metin recovery, Boolean ayni) {
        if (rom == null && recovery == null) return;
        h.tablo.add(new Hukum.Satir(Metin.al(ad), rom, recovery, rom == null || recovery == null ? null : ayni));
    }

    private static Metin duz(String s) {
        return s == null ? null : Metin.duz(s);
    }

    private static String clang(String s) {
        return s == null ? null : "clang " + s;
    }

    private static Metin evetHayir(FstabBilgisi f) {
        return f == null ? null : Metin.al(f.metadataSifreleme ? Ileti.D_EVET : Ileti.D_HAYIR);
    }

    // ------------------------------------------------------------------ rapor

    /** Foruma ya da hata kaydına yapıştırmak için düz metin; Windows uygulamasının raporuyla aynı düzende. */
    public static String rapor(Hukum h, RomBilgisi rom, RecoveryBilgisi rec, String surum, Metin.Kaynak k) {
        StringBuilder s = new StringBuilder();
        s.append("PatchCheck ").append(surum).append(" (Android, ").append(Metin.al(Ileti.R_KURAL, KURAL_SURUMU).yaz(k)).append(")\n");
        if (rom != null) s.append("ROM: ").append(rom.ad).append('\n');
        s.append("Recovery: ").append(rec.ad).append("\n\n");
        s.append(Metin.al(Ileti.R_SONUC, h.baslik).yaz(k)).append('\n');
        for (Metin g : h.gerekceler) s.append("- ").append(g.yaz(k)).append('\n');
        for (Metin n : h.notlar) s.append("- ").append(n.yaz(k)).append('\n');
        s.append('\n');
        for (Hukum.Satir x : h.tablo) {
            s.append(x.ad.yaz(k)).append(": ROM ").append(x.rom == null ? "-" : x.rom.yaz(k));
            s.append(" | Recovery ").append(x.recovery == null ? "-" : x.recovery.yaz(k));
            s.append(x.ayni == null ? "" : x.ayni ? " [=]" : " [!]").append('\n');
        }
        return s.toString();
    }
}
