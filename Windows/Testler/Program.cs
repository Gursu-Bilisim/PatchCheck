using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using PatchCheck.Cekirdek;

namespace PatchCheck.Testler
{
    /// <summary>
    /// Kullanım:
    ///   PatchCheck.Testler                      sahte imajlarla kural testleri
    ///   PatchCheck.Testler [klasör]             ayrıca Ortak\gercek-ornekler.json'daki gerçek ROM ve recovery dosyaları
    ///   PatchCheck.Testler --ornek-yaz [klasör] kural testlerinin sahte dosyalarını ve beklenen hükümleri yazar
    ///                                           (Ortak\sahte-ornekler; Android uygulaması aynı dosyalarla sınanır)
    ///   PatchCheck.Testler --kod [rom] [rec]    tek çift için hüküm kodunu ve raporu yazar (betikle karşılaştırmak için)
    /// </summary>
    public static class Program
    {
        // 4096 baytlık "PatchCheck deneme verisi. " tekrarı: update_engine'in yazdığı gibi xz (CRC yok) ve bzip2
        const string XZ = "/Td6WFoAAAD/EtlBAgAhARYAAAB0L+Wj4A//ADVdACgYSoZFKdXUFLQjPgK/nipK/Vorihs9SbB/GkXh1j4dDG/0TXCpKeXwgCk9B/5x+xS3QzcAAAAAAAABSYAgAAAA1ZDW+qgACvwCAAAAAABZWg==";
        const string BZ2 = "QlpoOTFBWSZTWa2CHwoAAdgXgEABCABAAC5rHQAgAJAoaaYABNVUG1NPU2o9TshWYK5QrKFZgrhCuuYK/QViCvMFaQrEFYQrUFbQr7BWoK2hW0K8QVmojSFbgrpCv4u5IpwoSFbBD4UA";

        static int gecen, kalan;
        static string gecici;

        public static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Dil.Ayarla("tr");
            if (args.Length == 3 && args[0] == "--kod") return KodYaz(args[1], args[2]);
            if (args.Length == 2 && args[0] == "--ornek-yaz")
            {
                ornekKlasoru = args[1];
                args = Array.Empty<string>();
                Directory.CreateDirectory(ornekKlasoru);
            }

            gecici = Path.Combine(Path.GetTempPath(), "patchcheck-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(gecici);
            try
            {
                VendorBootKurallari();
                VendorBootV4Kurallari();
                RecoveryKurallari();
                CihazKurallari();
                DosyaTanima();
                BozukDosyalar();
                EksikDosyalar();
                Ceviri();
                if (ornekKlasoru != null)
                    File.WriteAllText(Path.Combine(ornekKlasoru, "beklenen.json"), JsonSerializer.Serialize(
                        new Dictionary<string, object> { ["kuralSurumu"] = HukumVerici.KURAL_SURUMU, ["ornekler"] = ornekler },
                        new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
                else if (OrtakBul() is string ortak) OrtakOrnekler(ortak);
                if (args.Length > 0) GercekDosyalar(args[0]);
            }
            finally { Directory.Delete(gecici, true); }
            Console.WriteLine();
            Console.WriteLine($"{gecen} test geçti, {kalan} test kaldı.");
            return kalan == 0 ? 0 : 1;
        }

        static int KodYaz(string rom, string rec)
        {
            try
            {
                var t = CihazTablolari.Yukle();
                var r = DosyaOkuyucu.RomOku(rom, CancellationToken.None);
                var c = DosyaOkuyucu.RecoveryOku(rec, CancellationToken.None);
                var h = HukumVerici.Ver(r, c, t);
                Console.WriteLine("KOD " + h.Kod);
                Console.WriteLine(HukumVerici.Rapor(h, r, c, "test"));
                return 0;
            }
            catch (UyumHatasi e) { Console.WriteLine("HATA " + e.Message); return 1; }
        }

        // ------------------------------------------------------------------ iki uygulamanın ortak örnekleri

        sealed class Ornek { public byte[] Rom, Recovery; public string RecoveryAdi, Renk; }
        static string ornekKlasoru;
        static Ornek sonGirdi;
        static readonly List<Dictionary<string, object>> ornekler = new List<Dictionary<string, object>>();

        static void OrnekYaz(string ad, string beklenen, Ornek g)
        {
            string no = (ornekler.Count + 1).ToString("D2");
            string k = Path.Combine(ornekKlasoru, no);
            Directory.CreateDirectory(k);
            var o = new Dictionary<string, object> { ["no"] = no, ["ad"] = ad };
            if (g.Rom != null)
            {
                string r = g.Rom.Length > 1 && g.Rom[0] == 'P' && g.Rom[1] == 'K' ? "rom.zip" : g.Rom.Length > 1 && g.Rom[0] == 'C' ? "payload.bin" : "boot.img";
                File.WriteAllBytes(Path.Combine(k, r), g.Rom);
                o["rom"] = no + "/" + r;
            }
            if (g.Recovery != null)
            {
                File.WriteAllBytes(Path.Combine(k, g.RecoveryAdi), g.Recovery);
                o["recovery"] = no + "/" + g.RecoveryAdi;
            }
            o["beklenen"] = beklenen;
            if (g.Renk != null) o["renk"] = g.Renk;
            ornekler.Add(o);
        }

        static string OrtakBul()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "Ortak", "KURALLAR.md"))) return Path.Combine(d.FullName, "Ortak");
            return null;
        }

        /// <summary>Ortak klasöründeki hazır dosyalar: Android uygulamasının testi de aynı dosyaları ve hükümleri okur.</summary>
        static void OrtakOrnekler(string ortak)
        {
            Console.WriteLine("ortak örnekler: " + ortak);
            var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(ortak, "KURALLAR.md")), @"Kural sürümü: (\d+)");
            Denetle("KURALLAR.md ile kodun kural sürümü aynı", HukumVerici.KURAL_SURUMU.ToString(), m.Groups[1].Value);
            string k = Path.Combine(ortak, "sahte-ornekler");
            using var j = JsonDocument.Parse(File.ReadAllText(Path.Combine(k, "beklenen.json")));
            Denetle("örnekler bu kural sürümüyle yazılmış", HukumVerici.KURAL_SURUMU, j.RootElement.GetProperty("kuralSurumu").GetInt32());
            var kodlar = new HashSet<string>();
            foreach (var o in j.RootElement.GetProperty("ornekler").EnumerateArray())
            {
                string Yol(string a) => o.TryGetProperty(a, out var v) ? Path.Combine(k, v.GetString()) : null;
                string rom = Yol("rom"), rec = Yol("recovery"), kod, renk = null;
                try
                {
                    var r = rom == null ? null : DosyaOkuyucu.RomOku(rom, CancellationToken.None);
                    var c = rec == null ? null : DosyaOkuyucu.RecoveryOku(rec, CancellationToken.None);
                    var t = CihazTablolari.Yukle();
                    var h = c == null ? null : r == null ? HukumVerici.RomsuzVer(c, t) : HukumVerici.Ver(r, c, t);
                    kod = h?.Kod.ToString() ?? "Okunur";
                    renk = h?.Renk.ToString();
                }
                catch (UyumHatasi) { kod = "Hata"; }
                kodlar.Add(kod);
                string beklenenRenk = o.TryGetProperty("renk", out var br) ? br.GetString() : null;
                Denetle(o.GetProperty("no").GetString() + " " + o.GetProperty("ad").GetString(), o.GetProperty("beklenen").GetString() + " " + beklenenRenk, kod + " " + renk);
            }
            Denetle("her hüküm kodunun örneği var", "", string.Join(",", Enum.GetNames<HukumKodu>().Where(x => !kodlar.Contains(x))));
        }

        static void Denetle(string ad, object beklenen, object olan)
        {
            if (sonGirdi != null && ornekKlasoru != null)
            {
                string kod = beklenen is HukumKodu hk ? hk.ToString() : beklenen is ValueTuple<HukumKodu, Renk> ikili ? ikili.Item1.ToString() : null;
                if (kod != null) OrnekYaz(ad, kod, sonGirdi);
            }
            sonGirdi = null;
            bool iyi = Equals(beklenen, olan);
            if (iyi) gecen++; else kalan++;
            Console.WriteLine((iyi ? "  geçti  " : "  KALDI  ") + ad + (iyi ? "" : $": beklenen {beklenen}, çıkan {olan}"));
        }

        static string Yaz(string ad, byte[] d)
        {
            string y = Path.Combine(gecici, ad);
            File.WriteAllBytes(y, d);
            return y;
        }

        static Hukum HukumAl(byte[] rom, byte[] rec, string recAdi = "recovery.img")
        {
            var r = DosyaOkuyucu.RomOku(Yaz("rom.bin", rom), CancellationToken.None);
            var c = DosyaOkuyucu.RecoveryOku(Yaz(recAdi, rec), CancellationToken.None);
            var h = HukumVerici.Ver(r, c, CihazTablolari.Yukle());
            sonGirdi = new Ornek { Rom = rom, Recovery = rec, RecoveryAdi = recAdi, Renk = h.Renk.ToString() };
            return h;
        }

        static string HataAl(Action a)
        {
            try { a(); return null; }
            catch (UyumHatasi e) { return e.Message; }
        }

        // ------------------------------------------------------------------ kurallar

        const string CEKIRDEK = "4.19.325-cip136-st20-g2af5306961ae";

        static byte[] BrambleRom(string android = "17", string yama = "2026-10", string cekirdek = CEKIRDEK, string clang = "22.0.2", bool vendorBoot = true)
        {
            var boot = SahteImaj.BootV3(android, yama, cekirdek, clang);
            var b = new List<(string, byte[], int, byte[])> { ("boot", boot, 0, boot) };
            if (vendorBoot) { var v = new byte[4096]; b.Add(("vendor_boot", v, 0, v)); }
            return SahteImaj.Zip(("META-INF/com/android/metadata", SahteImaj.Metadata("bramble", yama + "-01")), ("payload.bin", SahteImaj.Payload(b.ToArray())));
        }

        static byte[] Fox(string android = "17", string yama = "2026-10-01", string modul = CEKIRDEK, string clang = "22.0.2") =>
            SahteImaj.VendorBoot("bramble", android, yama, modul, clang);

        static void VendorBootKurallari()
        {
            Console.WriteLine("vendor_boot kuralları");
            Denetle("aynı modül, derleyici, Android ve yama", HukumKodu.Uyar, HukumAl(BrambleRom(), Fox()).Kod);
            Denetle("modül sürümü farklı", HukumKodu.YazmaModul, HukumAl(BrambleRom(cekirdek: "4.19.325-cip137"), Fox()).Kod);
            Denetle("sürüm aynı, clang farklı", HukumKodu.YazmaDerleyici, HukumAl(BrambleRom(clang: "21.0.0"), Fox()).Kod);
            Denetle("recovery yaması düşük", HukumKodu.CozmezDusuk, HukumAl(BrambleRom(yama: "2026-12"), Fox()).Kod);
            Denetle("recovery yaması yüksek", HukumKodu.YazmaYuksek, HukumAl(BrambleRom(yama: "2026-09"), Fox()).Kod);
            Denetle("recovery Android'i düşük", HukumKodu.CozmezDusuk, HukumAl(BrambleRom(), Fox(android: "16")).Kod);
            Denetle("recovery Android'i yüksek", HukumKodu.YazmaYuksek, HukumAl(BrambleRom(android: "16"), Fox()).Kod);
            Denetle("Android düşük, yama yüksek", HukumKodu.YazmaYuksek, HukumAl(BrambleRom(yama: "2026-09"), Fox(android: "16")).Kod);
            Denetle("vendor_boot'ta modül yok: uyar denmez", HukumKodu.Belirsiz, HukumAl(BrambleRom(), Fox(modul: null)).Kod);
            Denetle("modülde clang bilgisi yok: uyar denmez", HukumKodu.Belirsiz, HukumAl(BrambleRom(), Fox(clang: null)).Kod);
            Denetle("ROM başlığında yama yok: uyar denmez", HukumKodu.Belirsiz, HukumAl(SahteImaj.BootV3(null, null, CEKIRDEK, "22.0.2"), Fox()).Kod);
            Denetle("paket vendor_boot yazıyor: iki kurulum notu yok", 1, HukumAl(BrambleRom(), Fox()).Notlar.Count);
            Denetle("vendor_boot v5 desteklenmiyor", true,
                HataAl(() => DosyaOkuyucu.RecoveryOku(Yaz("v5.img", SahteImaj.VendorBoot("x", "17", "2026-10-01", "1", "1", 5)), CancellationToken.None)) != null);
        }

        const string GKI = "6.1.162-android14-11-g2728c769a566";

        static void VendorBootV4Kurallari()
        {
            Console.WriteLine("vendor_boot v4 kuralları");
            (string, uint)[] I(params (string, uint)[] x) => x;
            // pil.ko "gbms" sunar; vendor_dlkm'deki sarj.ko onu CRC 7 ile ister. Çekirdek "printk"i CRC 1 ile verir.
            (string, byte[])[] M(uint gbms = 7, uint printk = 1, string surum = GKI + "-maybe-dirty", string sunar = null, string ek = "") => new[]
            {
                ("pil.ko", SahteImaj.Ko("pil", surum + ek, I(("printk", printk)), sunar ?? "gbms=" + gbms, "yalniz=5")),
                ("fps.ko", SahteImaj.Ko("fps", surum, I(("gbms", gbms))))
            };
            var sarj = SahteImaj.Ko("sarj", GKI, I(("gbms", 7), ("printk", 1), ("yalniz", 5)));
            byte[] VB((string, byte[])[] m, string android = "17", string yama = "2026-12-01", bool parca = false, string ek = "") => SahteImaj.VendorBootV4("oriole", android, yama, m, parca, ek);
            byte[] Rom(byte[] dlkm, string cekirdek = GKI + "-ab16965227")
            {
                var boot = SahteImaj.BootV3(null, null, cekirdek, "17.0.2", 4);
                var vb = VB(M());
                return SahteImaj.Zip(("META-INF/com/android/metadata", SahteImaj.Metadata("oriole", "2026-12-01", 37)),
                    ("payload.bin", SahteImaj.Payload(("boot", boot, 0, boot), ("vendor_boot", vb, 0, vb), ("vendor_dlkm", dlkm, 0, dlkm))));
            }
            var dl = SahteImaj.Dlkm(sarj);
            var okunan = ModulKarsilastirici.ImajdanOku(SahteImaj.Dlkm(sarj, SahteImaj.Ko("led", GKI, I(("printk", 1)))));
            Denetle("ext4'te parçalı modüller okunuyor", "modul0.ko:True:gbms+printk+yalniz modul1.ko:True:printk",
                okunan == null ? "null" : string.Join(" ", okunan.Select(m => $"{m.Ad}:{m.Okundu}:{string.Join("+", m.Istekler.Keys)}")));
            var rom = Rom(dl);
            var kendi = HukumAl(rom, VB(M()));
            Denetle("ROM'un kendi imajı", (HukumKodu.Uyar, Renk.Yesil), (kendi.Kod, kendi.Renk));
            var ozel = HukumAl(rom, VB(M(), ek: "ro.fox=1\n"));
            Denetle("modüller aynı, recovery başka: yeşil verilmez", (HukumKodu.V4Olculmedi, Renk.Sari), (ozel.Kod, ozel.Renk));
            Denetle("modüller farklı derleme, CRC'ler aynı", HukumKodu.V4Olculmedi, HukumAl(rom, VB(M(ek: "-x"))).Kod);
            Denetle("vendor_dlkm modülünün istediği CRC farklı", HukumKodu.YazmaSembol, HukumAl(rom, VB(M(gbms: 8))).Kod);
            Denetle("çekirdek sembolünün CRC'si farklı", HukumKodu.YazmaSembol, HukumAl(rom, VB(M(printk: 2))).Kod);
            Denetle("vendor_dlkm'in istediği sembol imajda yok", HukumKodu.YazmaSembol, HukumAl(rom, VB(M(sunar: "baska=1"))).Kod);
            // "yalniz"ı vendor_boot içinde kullanan yok; doğru CRC yalnızca sunan modülden okunabilir (gerçekte max77779-fg-i2c)
            var baskaCrc = new[] { ("pil.ko", SahteImaj.Ko("pil", GKI, I(("printk", 1)), "gbms=7", "yalniz=6")), ("fps.ko", SahteImaj.Ko("fps", GKI, I(("gbms", 7)))) };
            Denetle("CRC yalnızca sunan modülde yazıyor", HukumKodu.YazmaSembol, HukumAl(rom, VB(baskaCrc)).Kod);
            Denetle("KMI farklı", HukumKodu.YazmaModul, HukumAl(rom, VB(M(surum: "6.1.99-android14-12-g1"))).Kod);
            Denetle("GKI olmayan çekirdek", HukumKodu.Belirsiz, HukumAl(Rom(dl, "6.1.162-ozel"), VB(M(ek: "-x"))).Kod);
            Denetle("yama düşük", HukumKodu.CozmezDusuk, HukumAl(rom, VB(M(), yama: "2026-10-01")).Kod);
            Denetle("Android yüksek (ROM sürümü metadata'dan)", HukumKodu.YazmaYuksek, HukumAl(rom, VB(M(), android: "18")).Kod);
            Denetle("ayrı recovery parçası okunuyor", HukumKodu.V4Olculmedi, HukumAl(rom, VB(M(), parca: true)).Kod);
            Denetle("vendor_dlkm okunamıyor: eksik karşılaştırma söyleniyor", true,
                HukumAl(Rom(new byte[8192]), VB(M(ek: "-x"))).Gerekceler.Contains(Dil.M("No conflict was found in the kernel modules, but not every module or symbol could be checked, so the comparison is incomplete.")));
            Denetle("çıplak boot.img: modüller karşılaştırılamaz", HukumKodu.Belirsiz, HukumAl(SahteImaj.BootV3(null, null, GKI, "17.0.2", 4), VB(M())).Kod);
        }

        const string FSTAB_V2_META = "/dev/block/by-name/userdata /data f2fs noatime wait,fileencryption=aes-256-xts:aes-256-cts:v2,keydirectory=/metadata/vold/metadata_encryption\n";
        const string FSTAB_V2 = "/dev/block/by-name/userdata /data f2fs noatime wait,fileencryption=aes-256-xts:aes-256-cts:v2\n";
        const string FSTAB_V1 = "# yorum\n/dev/block/by-name/userdata /data ext4 noatime wait,fileencryption=ice\n";

        static byte[] AOnlyRom(string cihaz, string android, string yama, string fstab) => SahteImaj.Zip(
            ("META-INF/com/android/metadata", SahteImaj.Metadata(cihaz, yama + "-01")),
            ("boot.img", SahteImaj.BootV2(android, yama, fstab == null ? SahteImaj.Cpio() : SahteImaj.Cpio(("fstab.qcom", fstab)))));

        static byte[] Rec(string cihaz, string android, string yama, string fstab, uint baslik = 2) => SahteImaj.BootV2(android, yama,
            SahteImaj.Cpio(("prop.default", cihaz == null ? "a=b\n" : $"ro.product.device={cihaz}\n"), ("system/etc/recovery.fstab", fstab)), "4.14.99", "17.0.0", baslik);

        static void RecoveryKurallari()
        {
            Console.WriteLine("recovery kuralları");
            var rom = AOnlyRom("tucana", "16", "2026-10", FSTAB_V2_META);
            Denetle("aynı Android ve yama", HukumKodu.Uyar, HukumAl(rom, Rec("tucana", "16", "2026-10", FSTAB_V2_META)).Kod);
            Denetle("düşük yama", HukumKodu.CozmezDusuk, HukumAl(rom, Rec("tucana", "16", "2026-09", FSTAB_V2_META)).Kod);
            Denetle("yüksek yama", HukumKodu.YazmaYuksek, HukumAl(rom, Rec("tucana", "16", "2026-12", FSTAB_V2_META)).Kod);
            Denetle("alt sürüm farklı", HukumKodu.AltSurumFarkli, HukumAl(rom, Rec("tucana", "16.1", "2026-10", FSTAB_V2_META)).Kod);
            Denetle("fscrypt v1 / v2", HukumKodu.CozmezFscrypt, HukumAl(rom, Rec("tucana", "16", "2026-10", FSTAB_V1)).Kod);
            Denetle("ROM şifresiz (none), recovery fscrypt v2", HukumKodu.CozmezFscrypt,
                HukumAl(AOnlyRom("tucana", "16", "2026-10", "/dev/block/by-name/userdata /data f2fs noatime wait\n"), rec: Rec("tucana", "16", "2026-10", FSTAB_V2_META)).Kod);
            Denetle("recovery'de /data satırı yok: fscrypt karşılaştırılmaz", HukumKodu.Uyar, HukumAl(rom, Rec("tucana", "16", "2026-10", "# boş\n")).Kod);
            Denetle("yer tutucu, beryllium, ROM'un fstab'ı okunamıyor", HukumKodu.YerTutucuOlculmedi,
                HukumAl(AOnlyRom("beryllium", "17", "2026-10", "# boş\n"), Rec("beryllium", "99.87", "2099-12", FSTAB_V2)).Kod);
            Denetle("yer tutucu, ölçülmemiş, metadata şifrelemeli", HukumKodu.YerTutucuOlculmedi, HukumAl(rom, Rec("tucana", "99.87", "2099-12", FSTAB_V2_META)).Kod);
            Denetle("yer tutucu, ölçülmemiş, metadata şifrelemesiz", HukumKodu.YerTutucuOlculmedi,
                HukumAl(AOnlyRom("tucana", "16", "2026-10", FSTAB_V2), Rec("tucana", "99.87", "2099-12", FSTAB_V2)).Kod);
            Denetle("yer tutucu, gts7xlwifi", HukumKodu.UyarYerTutucu,
                HukumAl(AOnlyRom("gts7xlwifi", "17", "2026-10", FSTAB_V2_META), Rec("gts7xlwifi", "99.87", "2127-12", FSTAB_V2_META)).Kod);
            Denetle("yer tutucu, beryllium, metadata şifrelemesiz", HukumKodu.UyarYerTutucu,
                HukumAl(AOnlyRom("beryllium", "17", "2026-10", FSTAB_V2), Rec("beryllium", "99.87", "2099-12", FSTAB_V2)).Kod);
            Denetle("yer tutucu, beryllium, metadata şifrelemeli ROM", HukumKodu.YerTutucuOlculmedi,
                HukumAl(AOnlyRom("beryllium", "17", "2026-10", FSTAB_V2_META), Rec("beryllium", "99.87", "2099-12", FSTAB_V2_META)).Kod);
            Denetle("jackpotlte (Samsung --dt başlığı)", HukumKodu.RomaBagliDegil,
                HukumAl(AOnlyRom("jackpotlte", "15", "2026-10", FSTAB_V1), Rec("jackpotlte", "12", "2099-12", FSTAB_V1, 5000)).Kod);
            var jp = DosyaOkuyucu.RecoveryOku(Yaz("jp.img", Rec("jackpotlte", "12", "2099-12", FSTAB_V1, 5000)), CancellationToken.None);
            sonGirdi = new Ornek { Recovery = Rec("jackpotlte", "12", "2099-12", FSTAB_V1, 5000), RecoveryAdi = "recovery.img", Renk = "Yesil" };
            Denetle("jackpotlte, ROM seçilmeden", HukumKodu.RomaBagliDegil, HukumVerici.RomsuzVer(jp, CihazTablolari.Yukle())?.Kod);
        }

        static void CihazKurallari()
        {
            Console.WriteLine("cihaz kuralları");
            var rec = Rec("tucana", "16", "2026-10", FSTAB_V2_META);
            Denetle("başka cihaz", HukumKodu.YazmaCihaz, HukumAl(AOnlyRom("umi", "16", "2026-10", FSTAB_V2_META), rec).Kod);
            Denetle("pre-device'ta birden çok ad", HukumKodu.Uyar, HukumAl(AOnlyRom("umi|tucana", "16", "2026-10", FSTAB_V2_META), rec).Kod);
            var adsiz = Rec(null, "16", "2026-10", FSTAB_V2_META);
            var rom = AOnlyRom("tucana", "16", "2026-10", FSTAB_V2_META);
            Denetle("cihaz okunamıyor, adda da yok", HukumKodu.YazmaCihazBilinmiyor, HukumAl(rom, adsiz).Kod);
            Denetle("cihaz okunamıyor, adda var", HukumKodu.Uyar, HukumAl(rom, adsiz, "OrangeFox-Tucana.img").Kod);
            var lineage = SahteImaj.VendorBoot(null, "17", "2026-10-01", CEKIRDEK, "22.0.2", 3, "ro.product.system.device=generic\nro.product.vendor.device=bramble\n");
            Denetle("ROM'un kendi vendor_boot'u: generic cihaz adı sayılmıyor", HukumKodu.Uyar, HukumAl(BrambleRom(), lineage).Kod);
            var ciplak = HukumAl(SahteImaj.BootV2("16", "2026-10", SahteImaj.Cpio(("fstab.qcom", FSTAB_V2_META))), rec);
            Denetle("çıplak boot.img: cihaz karşılaştırılamıyor, yeşil verilmiyor", (HukumKodu.Uyar, Renk.Sari), (ciplak.Kod, ciplak.Renk));
            Denetle("tam paket: yeşil", Renk.Yesil, HukumAl(rom, rec).Renk);
            Denetle("jackpotlte recovery, tucana ROM", HukumKodu.YazmaCihaz, HukumAl(rom, Rec("jackpotlte", "12", "2099-12", FSTAB_V1, 5000)).Kod);
        }

        // ------------------------------------------------------------------ dosyalar

        static void DosyaTanima()
        {
            Console.WriteLine("dosya tanıma");
            var rec = Rec("tucana", "16", "2026-10", FSTAB_V2_META);
            Denetle("A/B paketi", DosyaTuru.RomPaketi, DosyaOkuyucu.Tani(Yaz("a.zip", BrambleRom())));
            Denetle("A-only paketi", DosyaTuru.RomPaketi, DosyaOkuyucu.Tani(Yaz("a.zip", AOnlyRom("tucana", "16", "2026-10", FSTAB_V2))));
            Denetle("OrangeFox zip", DosyaTuru.RecoveryPaketi, DosyaOkuyucu.Tani(Yaz("a.zip", SahteImaj.Zip(("recovery.img", rec)))));
            Denetle("recovery'si olmayan zip", DosyaTuru.Bilinmiyor, DosyaOkuyucu.Tani(Yaz("a.zip", SahteImaj.Zip(("a.txt", new byte[9]))))); 
            Denetle("vendor_boot", DosyaTuru.VendorBootImaji, DosyaOkuyucu.Tani(Yaz("a.img", Fox())));
            Denetle("ANDROID!", DosyaTuru.AndroidImaji, DosyaOkuyucu.Tani(Yaz("a.img", rec)));
            Denetle("payload.bin", DosyaTuru.Payload, DosyaOkuyucu.Tani(Yaz("payload.bin", SahteImaj.Payload(("boot", rec, 0, rec)))));
            Denetle("boş dosya", DosyaTuru.Bilinmiyor, DosyaOkuyucu.Tani(Yaz("bos", Array.Empty<byte>())));

            var tar = new MemoryStream();
            using (var w = new System.Formats.Tar.TarWriter(tar, System.Formats.Tar.TarEntryFormat.Ustar, true))
                w.WriteEntry(new System.Formats.Tar.UstarTarEntry(System.Formats.Tar.TarEntryType.RegularFile, "recovery.img") { DataStream = new MemoryStream(rec) });
            Denetle("Samsung tar", DosyaTuru.RecoveryPaketi, DosyaOkuyucu.Tani(Yaz("a.tar", tar.ToArray())));

            // xz ve bzip2 işlemleri: çözülen imaj manifest'teki özetle karşılaştırılır
            byte[] veri = System.Text.Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("PatchCheck deneme verisi. ", 200))).Take(4096).ToArray();
            string rom = Yaz("p.bin", SahteImaj.Payload(("boot", veri, 8, Convert.FromBase64String(XZ)), ("dtbo", veri, 1, Convert.FromBase64String(BZ2))));
            string klasor = Path.Combine(gecici, "kayit");
            List<ImajKaydedici.Sonuc> Kaydet(string yol, params string[] ad) => ImajKaydedici.Kaydet(yol, klasor, ad, null, CancellationToken.None);
            var l = Kaydet(rom, "boot", "dtbo");
            Denetle("xz ve bzip2 çözüldü, iki imaj yazıldı", "boot.img,dtbo.img", string.Join(",", l.Where(x => x.Yazildi).Select(x => Path.GetFileName(x.Yol)).OrderBy(x => x)));
            Denetle("yazılan içerik doğru", true, File.ReadAllBytes(Path.Combine(klasor, "boot.img")).SequenceEqual(veri));
            Denetle("var olan dosyanın üzerine yazılmıyor", 0, Kaydet(rom, "boot", "dtbo").Count(x => x.Yazildi));
            KaydetmeKurallari(veri);
        }

        static void KaydetmeKurallari(byte[] veri)
        {
            Console.WriteLine("imaj kaydetme");
            byte[] buyuk = Enumerable.Range(0, 3 * 4096).Select(i => (byte)(i * 7)).ToArray();
            string rom = Yaz("k.bin", SahteImaj.Payload(("abl", veri, 0, veri), ("system", buyuk, 0, buyuk), ("vbmeta", veri, 0, veri), ("boot", veri, 8, Convert.FromBase64String(XZ))));
            var liste = ImajKaydedici.Listele(rom);
            Denetle("liste: önerilenler önce, sonra sistem, sonra cihaz yazılımı", "boot+ vbmeta+ system abl", string.Join(" ", liste.Select(x => x.Ad + (x.Onerilen ? "+" : ""))));
            Denetle("listede boyut", 12288L, liste.First(x => x.Ad == "system").Boyut);

            string k = Path.Combine(gecici, "secmeli");
            ImajKaydedici.Kaydet(rom, k, new[] { "system" }, null, CancellationToken.None);
            Denetle("yalnızca seçilen yazılıyor", "system.img", string.Join(",", Directory.GetFiles(k).Select(Path.GetFileName)));
            Denetle("seçilenin içeriği doğru", true, File.ReadAllBytes(Path.Combine(k, "system.img")).SequenceEqual(buyuk));

            var bozuk = SahteImaj.Payload(("boot", veri, 0, veri), ("system", buyuk, 0, buyuk));
            bozuk[^10] ^= 1;
            string b = Path.Combine(gecici, "bozuk");
            Denetle("bozuk pakette hata", Dil.M("The package is damaged: an image does not match the SHA-256 in its manifest. Download the ROM again."),
                HataAl(() => ImajKaydedici.Kaydet(Yaz("k2.bin", bozuk), b, new[] { "boot", "system" }, null, CancellationToken.None)));
            Denetle("hatadan sonra yarım dosya ve boş klasör kalmıyor", false, Directory.Exists(b));

            using var iptal = new CancellationTokenSource();
            iptal.Cancel();
            bool durdu = false;
            try { ImajKaydedici.Kaydet(rom, b, new[] { "boot" }, null, iptal.Token); } catch (OperationCanceledException) { durdu = true; }
            Denetle("iptalde duruyor ve iz bırakmıyor", (true, false), (durdu, Directory.Exists(b)));

            string zip = Yaz("k.zip", SahteImaj.Zip(("boot.img", veri), ("recovery.img", buyuk), ("alt/gizli.img", veri), ("a.txt", veri)));
            Denetle("A-only zip: kökteki imajlar", "boot recovery", string.Join(" ", ImajKaydedici.Listele(zip).Select(x => x.Ad)));
            string kz = Path.Combine(gecici, "zipten");
            ImajKaydedici.Kaydet(zip, kz, new[] { "recovery" }, null, CancellationToken.None);
            Denetle("A-only zip: seçilen yazıldı", true, File.ReadAllBytes(Path.Combine(kz, "recovery.img")).SequenceEqual(buyuk) && Directory.GetFiles(kz).Length == 1);

            Denetle("klasör dışına çıkan ad reddediliyor", true, HataAl(() =>
                ImajKaydedici.Kaydet(Yaz("k3.bin", SahteImaj.Payload(("../kacak", veri, 0, veri))), b, new[] { "../kacak" }, null, CancellationToken.None)) != null && !File.Exists(Path.Combine(gecici, "kacak.img")));
        }

        static void BozukDosyalar()
        {
            Console.WriteLine("bozuk dosyalar: hüküm yok, hata var");
            byte[] boot = SahteImaj.BootV3("17", "2026-10", CEKIRDEK, "22.0.2");
            int sira = 0;
            string[] adlar = { "sağlam payload", "kesik payload", "bir biti bozuk payload", "artımlı paket", "sonu kesik zip", "zip içinde bozuk boot.img", "boot bölümü olmayan payload" };
            string Hata(byte[] d)
            {
                string h = HataAl(() => DosyaOkuyucu.RomOku(Yaz("b.bin", d), CancellationToken.None));
                if (ornekKlasoru != null) OrnekYaz(adlar[sira], h == null ? "Okunur" : "Hata", new Ornek { Rom = d });
                sira++;
                return h;
            }

            var p = SahteImaj.Payload(("boot", boot, 0, boot));
            Denetle("sağlam payload", null, Hata(p));
            Denetle("kesik payload", Dil.M("payload.bin is incomplete. Download the ROM again."), Hata(p.Take(p.Length - 5000).ToArray()));
            var bozuk = (byte[])p.Clone(); bozuk[^100] ^= 1;
            Denetle("bir biti bozuk payload", Dil.M("The package is damaged: an image does not match the SHA-256 in its manifest. Download the ROM again."), Hata(bozuk));
            Denetle("artımlı paket", Dil.M("This is an incremental package: it only holds the differences to another build. Use the full package."),
                Hata(SahteImaj.Payload(("boot", boot, 4, boot))));
            var z = AOnlyRom("tucana", "16", "2026-10", FSTAB_V2);
            Denetle("sonu kesik zip", true, Hata(z.Take(z.Length / 2).ToArray()) != null);
            int i = new ReadOnlySpan<byte>(z).IndexOf("ANDROID!"u8);
            var zb = (byte[])z.Clone(); zb[i + 5000] ^= 1;
            Denetle("zip içinde bozuk boot.img", true, Hata(zb) != null);
            Denetle("boot bölümü olmayan payload", Dil.M("payload.bin has no boot partition."), Hata(SahteImaj.Payload(("system", boot, 0, boot))));
            using var iptal = new CancellationTokenSource();
            iptal.Cancel();
            bool durdu = false;
            try { DosyaOkuyucu.RomOku(Yaz("b.bin", p), iptal.Token); } catch (OperationCanceledException) { durdu = true; }
            Denetle("iptal", true, durdu);
        }

        /// <summary>
        /// Yarım inmiş imajlar (kural sürümü 2). Yarım dosya her bölümde ayrı denenir: okunan bölümler başta durduğu için
        /// eskiden sonu eksik bir imaj yeşil alabiliyordu.
        /// </summary>
        static void EksikDosyalar()
        {
            Console.WriteLine("eksik imajlar: hüküm yok, hata var");
            string yarim = Dil.M("The image is incomplete: its header lists more data than the file holds. Download it again.");
            string arsiv = Dil.M("The image is incomplete or damaged: its ramdisk ends early. Download it again.");
            void Hatali(string ad, string ileti, byte[] rom, byte[] rec, string recAdi = "recovery.img")
            {
                string h = HataAl(() =>
                {
                    DosyaOkuyucu.RomOku(Yaz("rom.bin", rom), CancellationToken.None);
                    if (rec != null) DosyaOkuyucu.RecoveryOku(Yaz(recAdi, rec), CancellationToken.None);
                });
                if (ornekKlasoru != null) OrnekYaz(ad, "Hata", new Ornek { Rom = rom, Recovery = rec, RecoveryAdi = recAdi });
                if (ileti == null) Denetle(ad, true, h != null); else Denetle(ad, ileti, h);
            }
            byte[] Kes(byte[] d, int kalan) => d.Take(kalan).ToArray();
            const string FOX = "OrangeFox-Tucana.img";
            var rom = AOnlyRom("tucana", "16", "2026-10", FSTAB_V2);
            var arsivi = SahteImaj.Cpio(("prop.default", "ro.product.device=tucana\n"), ("system/etc/recovery.fstab", FSTAB_V2), ("sbin/dolgu", string.Concat(Enumerable.Range(0, 400).Select(x => x * 7919 % 10007))));
            byte[] V2(byte[] paket = null, uint baslik = 2, int dtb = 0) => SahteImaj.BootV2("16", "2026-10", arsivi, "4.14.99", "17.0.0", baslik, paket, dtb);

            // Bölümler: çekirdek 4096'da, ramdisk 8192'de başlar
            Hatali("recovery ramdisk'in ortasında kesik", yarim, rom, Kes(V2(), 8192 + 300), FOX);
            var dtbli = V2(dtb: 5000);
            Denetle("recovery DTB ile tam", HukumKodu.Uyar, HukumAl(rom, dtbli, FOX).Kod);
            Hatali("recovery DTB'nin ortasında kesik", yarim, rom, Kes(dtbli, dtbli.Length - 4096), FOX);
            Denetle("recovery'nin yalnız sondaki dolgusu eksik: tam sayılır", HukumKodu.Uyar, HukumAl(rom, Kes(dtbli, dtbli.Length - (8192 - 5000)), FOX).Kod);
            var dt = V2(baslik: 5000);
            Denetle("Samsung DT ile tam", HukumKodu.Uyar, HukumAl(rom, dt, FOX).Kod);
            Hatali("Samsung DT'nin ortasında kesik", yarim, rom, Kes(dt, dt.Length - 4096), FOX);

            // Dosya tam boyda, sıkıştırılmış veri yarım
            Hatali("recovery'nin gzip akışı yarım", arsiv, rom, V2(SahteImaj.GzipYarim(arsivi)), FOX);
            Denetle("LZ4 legacy ramdisk", HukumKodu.Uyar, HukumAl(rom, V2(SahteImaj.Lz4Legacy(arsivi)), FOX).Kod);
            Hatali("LZ4 legacy: son blok sığmıyor", arsiv, rom, V2(SahteImaj.Lz4Legacy(arsivi, yarim: true)), FOX);
            Hatali("LZ4 legacy: tam blok sınırında bitiyor", arsiv, rom, V2(SahteImaj.Lz4Legacy(Kes(arsivi, 1024))), FOX);
            var bozuk = V2();
            for (int i = 0; i < 40; i++) bozuk[8192 + 200 + i] ^= 0xFF;
            Hatali("recovery'nin gzip verisi bozuk, cihaz yalnız dosya adında", null, rom, bozuk, FOX);

            byte[] Vb(Func<byte[], byte[]> p = null, int dtb = 0) => SahteImaj.VendorBoot("bramble", "17", "2026-10-01", CEKIRDEK, "22.0.2", ekProp: string.Concat(Enumerable.Range(0, 400).Select(x => x * 7919 % 10007)) + "\n", paketle: p, dtb: dtb);
            var vb = Vb(dtb: 5000);
            Denetle("vendor_boot v3 DTB ile tam", HukumKodu.Uyar, HukumAl(BrambleRom(), vb).Kod);
            Hatali("vendor_boot v3 DTB'nin ortasında kesik", yarim, BrambleRom(), Kes(vb, vb.Length - 4096));
            Hatali("vendor_boot v3 ramdisk'in ortasında kesik", yarim, BrambleRom(), Kes(vb, 4096 + 300));
            Hatali("vendor_boot v3'ün gzip akışı yarım", arsiv, BrambleRom(), Vb(SahteImaj.GzipYarim));

            var v4rom = SahteImaj.Zip(("META-INF/com/android/metadata", SahteImaj.Metadata("oriole", "2026-12-01", 37)), ("boot.img", SahteImaj.BootV3(null, null, GKI, "17.0.2", 4)));
            var mod = new[] { ("pil.ko", SahteImaj.Ko("pil", GKI, new[] { ("printk", 1u) }, "gbms=7")), ("fps.ko", SahteImaj.Ko("fps", GKI, new[] { ("gbms", 7u) })) };
            var v4 = SahteImaj.VendorBootV4("oriole", "17", "2026-12-01", mod, bootconfig: 77);
            Hatali("vendor_boot v4 bootconfig'in ortasında kesik", yarim, v4rom, Kes(v4, v4.Length - 2048 + 40));
            Hatali("vendor_boot v4 modül parçası yarım", arsiv, v4rom, SahteImaj.VendorBootV4("oriole", "17", "2026-12-01", mod, modulPaketi: SahteImaj.GzipYarim));

            Hatali("ROM'un çıplak boot.img'si çekirdekte kesik", yarim, Kes(SahteImaj.BootV3("17", "2026-10", CEKIRDEK + new string('x', 200), "22.0.2"), 4096 + 100), null);

            // Akış daha başında kesik: açılan veri bir cpio kaydından kısa
            byte[] gz = SahteImaj.Gzip(arsivi);
            Hatali("recovery'nin gzip akışı ilk 12 baytta bitiyor", arsiv, rom, V2(Kes(gz, 12)), FOX);
            Hatali("LZ4 legacy: yalnız imza ve blok boyu", arsiv, rom, V2(Kes(SahteImaj.Lz4Legacy(arsivi), 8)), FOX);
            Hatali("LZMA başlığının ortasında bitiyor", arsiv, rom, V2(new byte[] { 0x5D, 0, 0, 0x80, 0, 1, 2, 3, 4, 5, 6, 7 }), FOX);
            Hatali("vendor_boot v4 modül parçası ilk 12 baytta bitiyor", arsiv, v4rom, SahteImaj.VendorBootV4("oriole", "17", "2026-12-01", mod, modulPaketi: x => Kes(SahteImaj.Gzip(x), 12)));
            // Gerçek arşivler sıfırla doldurulur; eksik baytların yerinde imajın dolgusu durduğu için blok tam görünür
            var dolgulu = arsivi.Concat(new byte[512]).ToArray();
            Denetle("LZ4 frame ramdisk", HukumKodu.Uyar, HukumAl(rom, V2(SahteImaj.Lz4Frame(dolgulu)), FOX).Kod);
            Hatali("LZ4 frame: blok ramdisk'in sonunu aşıyor", null, rom, V2(SahteImaj.Lz4Frame(dolgulu)[..^60]), FOX);

            // Yeri baştan ayrılmış yarım indirme: boy tam, eksik yer sıfır
            string sifir = Dil.M("The image is incomplete: a part of it holds only zeros. Download it again.");
            byte[] Sifirla(byte[] d, int bas) { var y = (byte[])d.Clone(); Array.Clear(y, bas, y.Length - bas); return y; }
            Hatali("recovery ramdisk'ten başlayarak sıfır", sifir, rom, Sifirla(V2(), 8192), FOX);
            Hatali("recovery ramdisk'in içinden başlayarak sıfır", null, rom, Sifirla(V2(), 8192 + 300), FOX);
            Hatali("recovery'nin yalnız DTB'si sıfır", sifir, rom, Sifirla(dtbli, dtbli.Length - 8192), FOX);
            Hatali("vendor_boot v3'ün DTB'si sıfır", sifir, BrambleRom(), Sifirla(vb, vb.Length - 8192));
            Hatali("vendor_boot v4'ün bootconfig'i sıfır", sifir, v4rom, Sifirla(v4, v4.Length - 2048));
            Hatali("vendor_boot v4'ün modül parçası sıfır", null, v4rom, SahteImaj.VendorBootV4("oriole", "17", "2026-12-01", mod, modulPaketi: x => new byte[600]));
            Hatali("ROM'un çıplak boot.img'sinin çekirdeği sıfır", sifir, Sifirla(SahteImaj.BootV3("17", "2026-10", CEKIRDEK, "22.0.2"), 4096), null);
            byte[] imzali = SahteImaj.BootV3(null, null, GKI, "17.0.2", 4).Concat(new byte[4096]).ToArray();
            BitConverter.GetBytes(4096u).CopyTo(imzali, 1580);
            Denetle("boot v4'ün imza alanı sıfır: eksik sayılmaz", HukumKodu.Belirsiz, HukumAl(imzali, v4).Kod);
            Hatali("boot v4'ün imza alanında kesik", yarim, Kes(imzali, imzali.Length - 100), v4);
            // TRAILER'dan sonraki dolgu eşleşmeyle yazılmış; sıfırlanınca uzaklık 0 olur, LZ4'te geçersizdir
            byte[] lz = SahteImaj.Lz4Legacy(arsivi, arsivi.Length), kuyruk = { 1, 0, 0x50, 0, 0, 0, 0, 0 };   // uzaklık 1, sonra 5 düz bayt
            byte[] Lz(byte[] k) { var y = lz.Concat(k).ToArray(); BitConverter.GetBytes((uint)(y.Length - 8)).CopyTo(y, 4); return y; }
            Denetle("LZ4: dolgu eşleşmeyle yazılmış", HukumKodu.Uyar, HukumAl(rom, V2(Lz(kuyruk)), FOX).Kod);
            Hatali("LZ4: uzaklık 0", null, rom, V2(Lz(new byte[] { 0, 0, 0x50, 0, 0, 0, 0, 0 })), FOX);

            // Ramdisk okunamıyorsa yeşil verilmez; dosya sağlam olabileceği için hata da denmez
            byte[] bilinmeyen = new byte[] { 0x28, 0xB5, 0x2F, 0xFD }.Concat(Enumerable.Range(0, 300).Select(x => (byte)(x * 37 + 11))).ToArray();
            Denetle("ramdisk'in sıkıştırması tanınmıyor", HukumKodu.Belirsiz, HukumAl(rom, V2(bilinmeyen), FOX).Kod);
            Denetle("ramdisk'in sıkıştırması tanınmıyor, yama yüksek", HukumKodu.YazmaYuksek,
                HukumAl(AOnlyRom("tucana", "16", "2026-09", FSTAB_V2), V2(bilinmeyen), FOX).Kod);
            Denetle("ramdisk'in sıkıştırması tanınmıyor, cihaz dosya adında yok", HukumKodu.YazmaCihazBilinmiyor, HukumAl(rom, V2(bilinmeyen)).Kod);
        }

        static void Ceviri()
        {
            Console.WriteLine("çeviri");
            Denetle("Türkçe seçildi", "tr", Dil.Kod);
            Denetle("hüküm başlığı çevrili", false, Dil.M("This image fits this ROM.") == "This image fits this ROM.");
        }

        // ------------------------------------------------------------------ gerçek dosyalar

        static void GercekDosyalar(string klasor)
        {
            Console.WriteLine("gerçek dosyalar: " + klasor);
            using var s = typeof(Program).Assembly.GetManifestResourceStream("gercek-ornekler.json");
            using var j = JsonDocument.Parse(s);
            string Bul(string desen)
            {
                var sec = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
                // "klasör/dosya" deseni: dosya o adlı klasörün içinde aranır
                int k = desen.LastIndexOf('/');
                string ust = k < 0 ? null : desen.Substring(0, k);
                return Directory.EnumerateFiles(klasor, desen.Substring(k + 1), sec)
                    .Where(x => ust == null || string.Equals(Path.GetFileName(Path.GetDirectoryName(x)), ust, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(x => x.Length).FirstOrDefault();
            }
            foreach (var o in j.RootElement.GetProperty("ornekler").EnumerateArray())
            {
                string dr = o.GetProperty("rom").GetString(), dc = o.GetProperty("recovery").GetString();
                string rom = Bul(dr), rec = Bul(dc), ad = dr + " + " + dc;
                if (rom == null || rec == null) { Console.WriteLine("  atlandı " + ad + ": dosya yok"); continue; }
                var t = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    var h = HukumVerici.Ver(DosyaOkuyucu.RomOku(rom, CancellationToken.None), DosyaOkuyucu.RecoveryOku(rec, CancellationToken.None), CihazTablolari.Yukle());
                    Denetle($"{ad} ({t.Elapsed.TotalSeconds:F1} sn)", o.GetProperty("beklenen").GetString(), h.Kod.ToString());
                    if (o.TryGetProperty("uyusmayan", out var u)) Denetle("  yüklenmeyecek modül sayısı", u.GetInt32(), h.UyusmayanModul);
                }
                catch (UyumHatasi e) { Denetle(ad, o.GetProperty("beklenen").GetString(), e.Message); }
            }

            string kesik = Bul(j.RootElement.GetProperty("kesikPayload").GetString());
            if (kesik != null)
            {
                byte[] bas = new byte[9 << 20];
                using (var z = ZipFile.OpenRead(kesik))
                using (var p = z.GetEntry("payload.bin").Open()) p.ReadExactly(bas);
                Denetle("payload.bin'in ilk 9 MB'ı", Dil.M("payload.bin is incomplete. Download the ROM again."),
                    HataAl(() => DosyaOkuyucu.RomOku(Yaz("payload.bin", bas), CancellationToken.None)));
            }

            var im = j.RootElement.GetProperty("imajlar");
            string kaynak = Bul(im.GetProperty("rom").GetString());
            if (kaynak != null)
            {
                string hedef = Path.Combine(gecici, "imajlar");
                ImajKaydedici.Kaydet(kaynak, hedef, im.GetProperty("sha256").EnumerateObject().Select(p => p.Name).ToList(), null, CancellationToken.None);
                foreach (var p in im.GetProperty("sha256").EnumerateObject())
                {
                    using var f = File.OpenRead(Path.Combine(hedef, p.Name + ".img"));
                    Denetle(p.Name + ".img SHA-256", p.Value.GetString(), Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant().Substring(0, 16));
                }
            }
        }
    }
}
