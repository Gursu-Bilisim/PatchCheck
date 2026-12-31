using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PatchCheck.Cekirdek
{
    public enum Renk
    {
        /// <summary>Uyar.</summary>
        Yesil,
        /// <summary>Android açılır ama recovery /data'yı çözmez, ya da sonuç ölçülmemiştir.</summary>
        Sari,
        /// <summary>Yazma.</summary>
        Kirmizi
    }

    public enum HukumKodu
    {
        /// <summary>İmaj bu ROM'a uyuyor.</summary>
        Uyar,
        /// <summary>Uyar; recovery yer tutucu yama bildiriyor ve bu cihazda ölçüldü.</summary>
        UyarYerTutucu,
        /// <summary>Recovery /data'yı çözmüyor; ROM'un yamasına ve çekirdeğine bağlı değil.</summary>
        RomaBagliDegil,
        /// <summary>Recovery başka cihaz için.</summary>
        YazmaCihaz,
        /// <summary>Recovery'nin cihazı okunamadı ve dosya adında da geçmiyor.</summary>
        YazmaCihazBilinmiyor,
        /// <summary>vendor_boot modülleri başka çekirdek sürümü için.</summary>
        YazmaModul,
        /// <summary>Sürüm aynı, clang farklı: çekirdek yeniden derlenmiş.</summary>
        YazmaDerleyici,
        /// <summary>Başlık v4: bazı modüllerin sembol sağlaması tutmuyor, yüklenmezler.</summary>
        YazmaSembol,
        /// <summary>Recovery'nin Android sürümü ya da yaması ROM'unkinden yüksek; ROM kendi /data'sını açamayabilir.</summary>
        YazmaYuksek,
        /// <summary>Recovery'nin Android sürümü ya da yaması düşük; /data çözülmez, anahtar değişmez.</summary>
        CozmezDusuk,
        CozmezFscrypt,
        /// <summary>Yer tutucu yama, bu cihazda ölçülmedi.</summary>
        YerTutucuOlculmedi,
        /// <summary>Başlık v4: dosyalarda çelişki yok, ama bu başlıkla cihazda ölçüm yapılmadı.</summary>
        V4Olculmedi,
        /// <summary>Android'in alt sürümü farklı, ana sürüm ve yama ayı aynı.</summary>
        AltSurumFarkli,
        /// <summary>Karar için gereken bir değer okunamadı.</summary>
        Belirsiz
    }

    public enum SatirDurumu { Bilgi, Esit, Farkli }

    /// <summary>Ayrıntılar tablosunun bir satırı.</summary>
    public sealed class Karsilastirma
    {
        public string Ad, Rom, Recovery;
        public SatirDurumu Durum;
    }

    public sealed class Hukum
    {
        public HukumKodu Kod;
        public Renk Renk;
        /// <summary>Ne yapmalı, tek cümle.</summary>
        public string Baslik;
        /// <summary>Neden.</summary>
        public List<string> Gerekceler = new List<string>();
        /// <summary>Hükmü değiştirmeyen ek bilgi.</summary>
        public List<string> Notlar = new List<string>();
        /// <summary>Başlık v4: yüklenmeyecek modül sayısı.</summary>
        public int UyusmayanModul;
        public List<Karsilastirma> Tablo = new List<Karsilastirma>();
    }

    /// <summary>
    /// patch-check.ps1'in kuralları, aynı sırayla. Betikten ayrıldığı yerler README.tr.md'de "Betikten farklar"
    /// başlığında yazar. Yeni kural önce betikte ölçülür.
    /// </summary>
    public static class HukumVerici
    {
        /// <summary>
        /// Kural kümesinin sürümü; Ortak\KURALLAR.md'nin başındaki sayıyla aynı olmalı (test denetler). Bir dosya çiftinin
        /// hükmünü değiştirebilecek her değişiklikte ikisi birlikte artar. Android uygulaması da aynı sayıyı taşır.
        /// </summary>
        public const int KURAL_SURUMU = 2;

        /// <summary>Yer tutucu yama yılı (PLATFORM_SECURITY_PATCH := 2099-12-31 ve sonrası).</summary>
        const int YER_TUTUCU_YIL = 2099;

        /// <summary>ROM seçilmeden verilebilen hüküm: yalnızca /data'yı çözmeyen recovery'ler için. Ötekilerde null.</summary>
        public static Hukum RomsuzVer(RecoveryBilgisi rec, CihazTablolari t)
        {
            string aciklama = t.Cozmez(rec.Imaj.Cihaz);
            if (aciklama == null) return null;
            var h = RomaBagliDegil(rec, aciklama);
            TabloyuKur(h, null, rec);
            return h;
        }

        public static Hukum Ver(RomBilgisi rom, RecoveryBilgisi rec, CihazTablolari t)
        {
            var h = CihazaBak(rom, rec);
            if (h == null)
            {
                string cozmez = t.Cozmez(rec.Imaj.Cihaz);
                h = cozmez != null ? RomaBagliDegil(rec, cozmez)
                  : rec.Imaj.VendorBoot ? VendorBoot(rom, rec)
                  : Recovery(rom, rec, t);
            }
            if (rom.Cihazlar.Length == 0) CihazKarsilastirilmadi(h, rom, rec);
            if (rec.Imaj.VendorBoot) KurulumNotu(h, rom);
            TabloyuKur(h, rom, rec);
            return h;
        }

        // ------------------------------------------------------------------ cihaz

        static bool CihazAyni(RomBilgisi rom, string cihaz) =>
            rom.Cihazlar.Any(c => string.Equals(c, cihaz, StringComparison.OrdinalIgnoreCase));

        static Hukum CihazaBak(RomBilgisi rom, RecoveryBilgisi rec)
        {
            if (rom.Cihazlar.Length == 0) return null;
            string c = rec.Imaj.Cihaz;
            if (!string.IsNullOrEmpty(c))
            {
                if (CihazAyni(rom, c)) return null;
                return Yeni(HukumKodu.YazmaCihaz, Renk.Kirmizi,
                    Dil.M("Do not flash: this recovery is for {0}, the ROM is for {1}.", c, rom.Cihaz));
            }
            if (rom.Cihazlar.Any(x => rec.Ad.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)) return null;
            var h = Yeni(HukumKodu.YazmaCihazBilinmiyor, Renk.Kirmizi,
                Dil.M("Do not flash: it is not clear that this recovery is for {0}.", rom.Cihaz));
            h.Gerekceler.Add(Dil.M("The recovery image does not contain a readable device name, and its file name does not mention {0} either. If you are sure it is for this device, add the device name to the file name and check again.", rom.Cihaz));
            return h;
        }

        /// <summary>
        /// Çıplak boot.img ve payload.bin'de cihaz adı yoktur. Başka cihazın recovery'si aynı yama ayıyla "uyar"
        /// çıkabilir, bu yüzden yeşil hüküm sarıya iner.
        /// </summary>
        static void CihazKarsilastirilmadi(Hukum h, RomBilgisi rom, RecoveryBilgisi rec)
        {
            string neden = Dil.M("The device was not compared: {0} does not say which device it is for.", rom.Ad);
            if (h.Renk != Renk.Yesil) { h.Notlar.Add(neden); return; }
            h.Renk = Renk.Sari;
            h.Baslik = Dil.M("The values match. Check yourself that both files are for the same device.");
            h.Gerekceler.Insert(0, neden + " " + Dil.M("If you have the whole ROM zip, choose that instead."));
            if (rec.Imaj.VendorBoot && h.Kod == HukumKodu.Uyar)
                h.Notlar.Add(Dil.M("If they are for the same device: install the ROM, let Android start once, then flash this image to the new slot."));
        }

        static Hukum RomaBagliDegil(RecoveryBilgisi rec, string aciklama)
        {
            var h = Yeni(HukumKodu.RomaBagliDegil, Renk.Yesil, Dil.M("This recovery does not depend on the ROM build."));
            h.Gerekceler.Add(Dil.M("The {0} recovery does not decrypt /data, so the ROM's security patch and kernel do not have to match.", rec.Imaj.Cihaz));
            h.Gerekceler.Add(aciklama + ".");
            h.Gerekceler.Add(Dil.M("On a ROM that encrypts /data, the data partition stays unreadable in this recovery."));
            return h;
        }

        // ------------------------------------------------------------------ vendor_boot

        static Hukum VendorBoot(RomBilgisi rom, RecoveryBilgisi rec)
        {
            var b = rom.Boot;
            var r = rec.Imaj;
            if (r.BaslikSurumu == 4) return VendorBootV4(rom, rec);
            var sifre = SifreKarari(rom, rec);

            Hukum h;
            if (b.Cekirdek == null)
            {
                h = Belirsiz(Dil.M("The kernel version of the ROM could not be read from boot.img, so the modules cannot be compared."));
            }
            else if (r.Modul == null)
            {
                h = Belirsiz(Dil.M("No kernel module was found in this vendor_boot, so it cannot be compared with the ROM kernel."));
            }
            else if (r.Modul != b.Cekirdek)
            {
                h = Yeni(HukumKodu.YazmaModul, Renk.Kirmizi, Dil.M("Do not flash this image on this ROM: Android may not start."));
                h.Gerekceler.Add(Dil.M("The kernel modules in this vendor_boot were built for {0}, the ROM kernel is {1}. Android boots from vendor_boot too.", r.Modul, b.Cekirdek));
            }
            else if (r.ModulDerleyici != null && b.CekirdekDerleyici != null && r.ModulDerleyici != b.CekirdekDerleyici)
            {
                h = Yeni(HukumKodu.YazmaDerleyici, Renk.Kirmizi, Dil.M("Do not flash this image on this ROM: Android may not start."));
                h.Gerekceler.Add(Dil.M("The kernel version is the same, but the ROM kernel was built with clang {0} and the modules with clang {1}. The kernel was rebuilt, and these modules were not tested with it.", b.CekirdekDerleyici, r.ModulDerleyici));
            }
            else if (r.ModulDerleyici == null || b.CekirdekDerleyici == null)
            {
                h = Belirsiz(Dil.M("The kernel version matches, but the compiler could not be read on both sides. A rebuilt kernel with the same version cannot be ruled out."));
            }
            else
            {
                h = sifre.Kod switch
                {
                    HukumKodu.Uyar => Yeni(HukumKodu.Uyar, Renk.Yesil,
                        Dil.M("This image fits. Install the ROM, let Android start once, then flash this image to the new slot.")),
                    HukumKodu.YazmaYuksek => Yeni(HukumKodu.YazmaYuksek, Renk.Kirmizi,
                        Dil.M("Do not flash: with this image the ROM may no longer be able to unlock /data.")),
                    HukumKodu.CozmezDusuk => Yeni(HukumKodu.CozmezDusuk, Renk.Sari,
                        Dil.M("Android starts with this image, but the recovery cannot decrypt /data. Wait for an image built for this ROM.")),
                    HukumKodu.AltSurumFarkli => Yeni(HukumKodu.AltSurumFarkli, Renk.Sari,
                        Dil.M("Android starts with this image, but it is not certain that the recovery decrypts /data.")),
                    _ => Belirsiz(sifre.Neden)
                };
                h.Gerekceler.Insert(0, Dil.M("The kernel modules fit the ROM kernel ({0}, clang {1}).", b.Cekirdek, b.CekirdekDerleyici));
            }
            if (sifre.Neden != null && !h.Gerekceler.Contains(sifre.Neden)) h.Gerekceler.Add(sifre.Neden);
            if (h.Renk == Renk.Kirmizi || h.Kod == HukumKodu.CozmezDusuk)
                h.Notlar.Add(Dil.M("Until there is an image built for this ROM, keep the ROM's own vendor_boot in the new slot."));
            return h;
        }

        // ------------------------------------------------------------------ vendor_boot, başlık v4

        /// <summary>
        /// GKI: çekirdek ile modüllerin sürüm yazısı ROM'un kendi paketinde bile farklıdır, bu yüzden KMI sürümü ve sembol
        /// CRC'leri karşılaştırılır. Cihazda ölçüm yapılmadığı için yeşil yalnızca ROM'un kendi imajına verilir.
        /// </summary>
        static Hukum VendorBootV4(RomBilgisi rom, RecoveryBilgisi rec)
        {
            var r = rec.Imaj;
            var sifre = SifreKarari(rom, rec);
            Hukum h;
            if (rom.VendorBoot?.Ozet != null && rom.VendorBoot.Ozet == r.Ozet)
            {
                h = Yeni(HukumKodu.Uyar, Renk.Yesil, Dil.M("This is the ROM's own vendor_boot, so it fits."));
                h.Gerekceler.Add(Dil.M("The image is identical to the vendor_boot in the ROM package."));
                return h;
            }
            string kmi = ModulKarsilastirici.Kmi(rom.Boot.Cekirdek);
            var baska = r.Moduller.FirstOrDefault(m => m.Surum != null && ModulKarsilastirici.Kmi(m.Surum) != kmi);
            if (rom.Boot.Cekirdek == null || kmi == null)
                h = Belirsiz(Dil.M("The ROM kernel does not have a GKI version, so the modules in this vendor_boot cannot be compared."));
            else if (baska != null)
            {
                h = Yeni(HukumKodu.YazmaModul, Renk.Kirmizi, Dil.M("Do not flash this image on this ROM: Android may not start."));
                h.Gerekceler.Add(Dil.M("The kernel module {0} was built for {1}, the ROM kernel is {2}. Android boots from vendor_boot too.", baska.Ad, baska.Surum, rom.Boot.Cekirdek));
            }
            else if (rom.VendorBoot?.Moduller == null)
                h = Belirsiz(Dil.M("The modules can only be compared with the ROM's own vendor_boot. Choose the whole ROM zip."));
            else
            {
                var m = ModulKarsilastirici.Karsilastir(r.Moduller, rom.VendorBoot.Moduller, rom.Dlkm);
                if (m.Uyusmayan.Count > 0)
                {
                    h = Yeni(HukumKodu.YazmaSembol, Renk.Kirmizi, Dil.M("Do not flash this image on this ROM: some kernel modules will not load."));
                    h.UyusmayanModul = m.Uyusmayan.Count;
                    string adlar = string.Join(", ", m.Uyusmayan.Take(4)) + (m.Uyusmayan.Count > 4 ? ", ..." : "");
                    h.Gerekceler.Add(Dil.M("{0} kernel modules expect symbols that this combination does not provide in the same version ({1}). The kernel refuses such modules; hardware can stop working, or Android may not start.", m.Uyusmayan.Count, adlar));
                }
                else
                {
                    h = sifre.Kod == HukumKodu.YazmaYuksek
                        ? Yeni(HukumKodu.YazmaYuksek, Renk.Kirmizi, Dil.M("Do not flash: with this image the ROM may no longer be able to unlock /data."))
                        : sifre.Kod == HukumKodu.CozmezDusuk
                        ? Yeni(HukumKodu.CozmezDusuk, Renk.Sari, Dil.M("The recovery cannot decrypt /data on this ROM. Wait for an image built for this ROM."))
                        : Yeni(HukumKodu.V4Olculmedi, Renk.Sari, Dil.M("The files match, but this was not measured on a phone: keep the ROM's own vendor_boot.img at hand."));
                    h.Gerekceler.Add(m.HepsiAyni
                        ? Dil.M("The kernel modules are identical to those in the ROM's own vendor_boot.")
                        : m.Eksik
                        ? Dil.M("No conflict was found in the kernel modules, but not every module or symbol could be checked, so the comparison is incomplete.")
                        : Dil.M("The kernel modules differ from the ROM's own ones ({0} of {1} are identical), but the symbols they use have the same versions.", m.Ayni, m.Toplam));
                }
            }
            if (sifre.Neden != null) h.Gerekceler.Add(sifre.Neden);
            h.Notlar.Add(Dil.M("vendor_boot header version 4: these results come from comparing the files. The rule was not measured on a phone."));
            if (r.RecoveryParcasi)
                h.Notlar.Add(Dil.M("In this image the recovery is a separate ramdisk fragment. The result is for flashing the whole image. If only the fragment is flashed (fastboot flash vendor_boot:recovery), the ROM's modules stay in place."));
            return h;
        }

        /// <summary>ROM kurulunca vendor_boot'ta ne kalır.</summary>
        static void KurulumNotu(Hukum h, RomBilgisi rom)
        {
            if (rom.Bolumler == null) return;
            if (rom.Bolumler.Contains("vendor_boot"))
                h.Notlar.Add(Dil.M("Installing this ROM writes its own vendor_boot to the inactive slot. Android starts, and the custom recovery is gone from that slot until you flash it again."));
            else if (h.Kod == HukumKodu.YazmaModul || h.Kod == HukumKodu.YazmaDerleyici || h.Kod == HukumKodu.YazmaSembol)
                h.Notlar.Add(Dil.M("This ROM does not write vendor_boot; the new slot keeps what it has. If that slot holds this image, Android may not start. Flash a vendor_boot that fits the ROM kernel to that slot first."));
            else
                h.Notlar.Add(Dil.M("This ROM does not write vendor_boot; the new slot keeps the vendor_boot it has. Check that image too."));
        }

        // ------------------------------------------------------------------ recovery bölümü

        static Hukum Recovery(RomBilgisi rom, RecoveryBilgisi rec, CihazTablolari t)
        {
            var b = rom.Boot;
            var r = rec.Imaj;
            var romFs = b.RomFstab;
            var recFs = r.RecoveryFstab;

            if (romFs != null && recFs != null && romFs.Fscrypt != recFs.Fscrypt)
            {
                var f = Yeni(HukumKodu.CozmezFscrypt, Renk.Sari, Dil.M("This recovery cannot decrypt /data on this ROM."));
                f.Gerekceler.Add(Dil.M("The ROM encrypts /data with fscrypt {0}, the recovery's fstab says {1}. Use a recovery whose fstab matches the ROM's /data line.", romFs.Fscrypt, recFs.Fscrypt));
                return f;
            }

            var sifre = SifreKarari(rom, rec);
            if (sifre.Kod == HukumKodu.Uyar)
            {
                // Android ve yama başlıktan okunur. Ramdisk okunamadıysa cihaz yalnız dosya adından biliniyordur: yeşil verilmez
                if (!r.RamdiskOkundu)
                    return Belirsiz(Dil.M("The Android version and patch match, but the ramdisk of the recovery could not be read. Its device and encryption settings are unknown."));
                var u = Yeni(HukumKodu.Uyar, Renk.Yesil, Dil.M("This image fits this ROM."));
                u.Gerekceler.Add(sifre.Neden);
                return u;
            }

            if (r.YamaYili >= YER_TUTUCU_YIL)
            {
                string deger = Dil.M("The recovery reports placeholder values on purpose (Android {0}, patch {1}).", r.AndroidSurumu, r.YamaAyi);
                string olcum = t.YerTutucuMetadataOlculdu(r.Cihaz);
                if (olcum == null && romFs != null && !romFs.MetadataSifreleme) olcum = t.YerTutucuOlculdu(r.Cihaz);
                if (olcum != null)
                {
                    var u = Yeni(HukumKodu.UyarYerTutucu, Renk.Yesil, Dil.M("This image fits this ROM."));
                    u.Gerekceler.Add(deger);
                    u.Gerekceler.Add(olcum + ".");
                    u.Notlar.Add(Dil.M("Other ROM builds were not measured."));
                    return u;
                }
                var y = Yeni(HukumKodu.YerTutucuOlculmedi, Renk.Sari, Dil.M("Not measured on this device: back up your data before you use this recovery."));
                y.Gerekceler.Add(deger);
                if (romFs == null)
                    y.Gerekceler.Add(Dil.M("The ROM's fstab could not be read, so it is not known whether it uses metadata encryption. With metadata encryption, a higher value in the recovery can upgrade the key, and Android can then no longer unlock /data."));
                else if (romFs.MetadataSifreleme)
                    y.Gerekceler.Add(Dil.M("This ROM uses metadata encryption. A higher value in the recovery can upgrade the key, and Android can then no longer unlock /data."));
                else
                    y.Gerekceler.Add(Dil.M("This ROM has no metadata encryption, so the patch rule measured on tucana and bramble does not apply as is. Decrypt once in the recovery, then start Android and check that it still unlocks /data."));
                return y;
            }

            Hukum h = sifre.Kod switch
            {
                HukumKodu.YazmaYuksek => Yeni(HukumKodu.YazmaYuksek, Renk.Kirmizi,
                    Dil.M("Do not flash: with this image the ROM may no longer be able to unlock /data.")),
                HukumKodu.CozmezDusuk => Yeni(HukumKodu.CozmezDusuk, Renk.Sari,
                    Dil.M("This recovery cannot decrypt /data on this ROM. Wait for an image built for this ROM.")),
                HukumKodu.AltSurumFarkli => Yeni(HukumKodu.AltSurumFarkli, Renk.Sari,
                    Dil.M("It is not certain that this recovery decrypts /data on this ROM.")),
                _ => Belirsiz(sifre.Neden)
            };
            if (!h.Gerekceler.Contains(sifre.Neden)) h.Gerekceler.Add(sifre.Neden);
            return h;
        }

        // ------------------------------------------------------------------ Android sürümü ve yama

        /// <summary>
        /// Keymaster anahtarı Android sürümüne ve yama ayına bağlar. Düşük değerde begin -62, upgradeKey -38 verir ve
        /// anahtar değişmez (bramble'da ölçüldü); yüksek değerde anahtar yükseltilebilir.
        /// </summary>
        static (HukumKodu Kod, string Neden) SifreKarari(RomBilgisi rom, RecoveryBilgisi rec)
        {
            var b = rom;
            var r = rec.Imaj;
            if (b.YamaAyi == null || b.AndroidSurumu == null)
                return (HukumKodu.Belirsiz, Dil.M("The boot image header of the ROM has no Android version or security patch, so it is not known whether the recovery decrypts /data."));
            if (r.YamaAyi == null || r.AndroidSurumu == null)
                return (HukumKodu.Belirsiz, Dil.M("The recovery image has no Android version or security patch, so it is not known whether it decrypts /data."));

            int yama = string.CompareOrdinal(r.YamaAyi, b.YamaAyi);
            if (r.AndroidSurumu == b.AndroidSurumu && yama == 0)
                return (HukumKodu.Uyar, Dil.M("The Android version ({0}) and the security patch month ({1}) are the same in both.", b.AndroidAna, b.YamaAyi));

            string deger = Dil.M("The recovery reports Android {0} and patch {1}, the ROM Android {2} and patch {3}.", r.AndroidAna, r.YamaTarihi, b.AndroidAna, rom.Yama);
            if (r.AndroidAna > b.AndroidAna || yama > 0)
                return (HukumKodu.YazmaYuksek, deger + " " + Dil.M("Do not decrypt /data with this image: a higher value can upgrade the encryption key, and the ROM can then no longer unlock /data."));
            if (r.AndroidAna < b.AndroidAna || yama < 0)
                return (HukumKodu.CozmezDusuk, deger + " " + Dil.M("With a lower value the key is refused in the recovery and /data stays encrypted. The key is not changed."));
            return (HukumKodu.AltSurumFarkli, Dil.M("The recovery reports Android {0}, the ROM Android {1}. The security patch month is the same.", r.AndroidSurumu, b.AndroidSurumu));
        }

        // ------------------------------------------------------------------ yardımcılar

        static Hukum Yeni(HukumKodu kod, Renk renk, string baslik) => new Hukum { Kod = kod, Renk = renk, Baslik = baslik };

        static Hukum Belirsiz(string neden)
        {
            var h = Yeni(HukumKodu.Belirsiz, Renk.Sari, Dil.M("No verdict: do not flash until this is cleared up."));
            h.Gerekceler.Add(neden);
            return h;
        }

        static void TabloyuKur(Hukum h, RomBilgisi rom, RecoveryBilgisi rec)
        {
            var b = rom?.Boot;
            var r = rec.Imaj;
            void Ekle(string ad, string x, string y, bool? esit = null)
            {
                if (x == null && y == null) return;
                h.Tablo.Add(new Karsilastirma
                {
                    Ad = ad, Rom = x, Recovery = y,
                    Durum = x == null || y == null || esit == null ? SatirDurumu.Bilgi : esit.Value ? SatirDurumu.Esit : SatirDurumu.Farkli
                });
            }
            Ekle(Dil.M("Image"), rom == null ? null : BootAdi(rom), ImajAdi(rec));
            Ekle(Dil.M("Device"), rom?.Cihaz, r.Cihaz, rom != null && CihazAyni(rom, r.Cihaz));
            Ekle(Dil.M("Android version"), rom?.AndroidSurumu, r.AndroidSurumu, rom?.AndroidSurumu == r.AndroidSurumu);
            Ekle(Dil.M("Security patch"), rom?.Yama, r.YamaTarihi, rom?.YamaAyi == r.YamaAyi);
            if (r.Moduller != null)
            {
                string kr = ModulKarsilastirici.Kmi(b?.Cekirdek), km = ModulKarsilastirici.Kmi(r.Modul);
                Ekle(Dil.M("Kernel"), b?.Cekirdek, null);
                Ekle(Dil.M("Kernel interface (KMI)"), kr, km, kr == km);
                Ekle(Dil.M("Modules in vendor_boot"), rom?.VendorBoot?.Moduller?.Count.ToString(), r.Moduller.Count.ToString());
            }
            else if (r.VendorBoot)
            {
                Ekle(Dil.M("Kernel / modules"), b?.Cekirdek, r.Modul, b?.Cekirdek == r.Modul);
                Ekle(Dil.M("Compiler"), Clang(b?.CekirdekDerleyici), Clang(r.ModulDerleyici), b?.CekirdekDerleyici == r.ModulDerleyici);
            }
            else
            {
                // recovery kendi çekirdeğiyle açılır; ROM'unkiyle aynı olması gerekmez
                Ekle(Dil.M("Kernel"), b?.Cekirdek, r.Cekirdek);
                Ekle("fscrypt", b?.RomFstab?.Fscrypt, r.RecoveryFstab?.Fscrypt, b?.RomFstab?.Fscrypt == r.RecoveryFstab?.Fscrypt);
                Ekle(Dil.M("Metadata encryption"), EvetHayir(b?.RomFstab), EvetHayir(r.RecoveryFstab));
            }
            if (rom?.Bolumler != null)
            {
                var ilgili = rom.Bolumler.Where(x => x == "boot" || x == "init_boot" || x == "vendor_boot" || x == "dtbo" || x == "recovery");
                Ekle(Dil.M("Written by the ROM"), Dil.M("{0} partitions, including {1}", rom.Bolumler.Length, string.Join(", ", ilgili)), null);
            }
        }

        static string BootAdi(RomBilgisi rom) => Dil.M("boot, header v{0}", rom.Boot.BaslikSurumu);

        static string ImajAdi(RecoveryBilgisi r)
        {
            string s = r.Imaj.VendorBoot ? Dil.M("vendor_boot, header v{0}", r.Imaj.BaslikSurumu) : Dil.M("recovery, header v{0}", r.Imaj.BaslikSurumu);
            return r.IcAd == null ? s : s + " (" + r.IcAd + ")";
        }

        static string Clang(string s) => s == null ? null : "clang " + s;
        static string EvetHayir(FstabBilgisi f) => f == null ? null : f.MetadataSifreleme ? Dil.M("yes") : Dil.M("no");

        // ------------------------------------------------------------------ metin raporu

        /// <summary>Foruma ya da hata kaydına yapıştırmak için düz metin. Dosya yolları yazılmaz, yalnızca adları.</summary>
        public static string Rapor(Hukum h, RomBilgisi rom, RecoveryBilgisi rec, string surum)
        {
            var s = new StringBuilder();
            s.AppendLine("PatchCheck " + surum + " (Windows, " + Dil.M("rules {0}", KURAL_SURUMU) + ")");
            if (rom != null) s.AppendLine("ROM: " + rom.Ad);
            s.AppendLine("Recovery: " + rec.Ad);
            s.AppendLine();
            s.AppendLine(Dil.M("Result: ") + h.Baslik);
            foreach (var g in h.Gerekceler) s.AppendLine("- " + g);
            foreach (var n in h.Notlar) s.AppendLine("- " + n);
            s.AppendLine();
            foreach (var k in h.Tablo)
            {
                string isaret = k.Durum == SatirDurumu.Esit ? " [=]" : k.Durum == SatirDurumu.Farkli ? " [!]" : "";
                s.AppendLine($"{k.Ad}: ROM {k.Rom ?? "-"} | Recovery {k.Recovery ?? "-"}{isaret}");
            }
            return s.ToString();
        }
    }
}
