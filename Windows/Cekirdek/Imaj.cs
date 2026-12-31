using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PatchCheck.Cekirdek
{
    /// <summary>Kullanıcıya olduğu gibi gösterilecek, çevrilmiş hata iletisi. Bu hata varsa hüküm verilmez.</summary>
    public sealed class UyumHatasi : Exception
    {
        public UyumHatasi(string ileti, Exception ic = null) : base(ileti, ic) { }
    }

    /// <summary>fstab'daki /data satırının şifreleme ayarları.</summary>
    public sealed class FstabBilgisi
    {
        public string Dosya;
        public string DosyaSistemi;
        public string FileEncryption;
        /// <summary>fscrypt sürümü: "v1", "v2", "mixed" ya da "none".</summary>
        public string Fscrypt;
        public bool MetadataSifreleme;
    }

    /// <summary>boot, recovery ya da vendor_boot imajından okunan değerler. Okunamayan değer null'dır.</summary>
    public sealed class ImajBilgisi
    {
        public bool VendorBoot;
        public uint BaslikSurumu;
        public string AndroidSurumu;      // "17.0.0"
        public string YamaAyi;            // "2026-10"
        public string YamaTarihi;         // vendor_boot'ta tam tarih, ötekilerde YamaAyi
        public string Cihaz;
        public string Cekirdek;           // çekirdek sürümü (yalnız boot ve recovery)
        public string CekirdekDerleyici;  // clang sürümü
        public string Modul;              // modüllerin vermagic değeri (yalnız vendor_boot)
        public string ModulDerleyici;
        /// <summary>vendor_boot v4: bütün modüller. v3'te null.</summary>
        public List<Modul> Moduller;
        /// <summary>vendor_boot v4: recovery ayrı bir ramdisk parçasında mı.</summary>
        public bool RecoveryParcasi;
        /// <summary>vendor_boot v4: imajın SHA-256'sı, sondaki boşluk sayılmadan.</summary>
        public string Ozet;
        /// <summary>Ramdisk açılıp cpio olarak okundu mu. boot ve recovery'de v3 ve sonrası ile tanınmayan sıkıştırmada false.</summary>
        public bool RamdiskOkundu;
        public FstabBilgisi RomFstab;
        public FstabBilgisi RecoveryFstab;

        public int AndroidAna => AndroidSurumu != null && int.TryParse(AndroidSurumu.Split('.')[0], out int v) ? v : 0;
        public int YamaYili => YamaAyi != null && YamaAyi.Length >= 4 && int.TryParse(YamaAyi.Substring(0, 4), out int v) ? v : 0;
    }

    /// <summary>
    /// İmaj başlıkları, ramdisk ve çekirdek. Ofsetler ve düzenli ifadeler patch-check.ps1 ile aynıdır.
    /// </summary>
    public static class ImajOkuyucu
    {
        const RegexOptions ESNEK = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex RomFstabYolu = new Regex(@"^(first_stage_ramdisk/|system/etc/|etc/|vendor/etc/)?fstab\.[^/]+$", ESNEK);
        static readonly Regex RecoveryFstabYolu = new Regex(@"^(system/etc/|etc/)?recovery\.fstab$", ESNEK);
        static readonly Regex ModulYolu = new Regex(@"^lib/modules/.*\.ko$", ESNEK);

        public static bool AndroidMi(byte[] d) => Basi(d, "ANDROID!");
        public static bool VendorBootMu(byte[] d) => Basi(d, "VNDRBOOT");

        static bool Basi(byte[] d, string s)
        {
            if (d == null || d.Length < s.Length) return false;
            for (int i = 0; i < s.Length; i++) if (d[i] != s[i]) return false;
            return true;
        }

        static uint U32(byte[] d, int o) => BitConverter.ToUInt32(d, o);

        public static ImajBilgisi Oku(byte[] d)
        {
            if (!AndroidMi(d) && !VendorBootMu(d))
                throw new UyumHatasi(Dil.M("This is not an Android boot, recovery or vendor_boot image."));
            if (d.Length < 4096)
                throw new UyumHatasi(Dil.M("The image is incomplete."));
            return VendorBootMu(d) ? VendorBootOku(d) : BootOku(d);
        }

        // ------------------------------------------------------------------ boot ve recovery

        static ImajBilgisi BootOku(byte[] d)
        {
            uint surum = U32(d, 40);
            if (surum > 4) surum = 0;   // Samsung "mkbootimg --dt": bu ofsette DT boyutu durur, başlık v0'dır
            uint v = U32(d, surum >= 3 ? 16 : 44);
            var b = new ImajBilgisi { BaslikSurumu = surum };
            if (v != 0)   // GKI imajlarında alan boş olabilir; "0.0.0, 2000-00" gerçek bir değer değildir
            {
                uint yama = v & 0x7FF;
                b.AndroidSurumu = $"{(v >> 25) & 0x7F}.{(v >> 18) & 0x7F}.{(v >> 11) & 0x7F}";
                if (yama != 0) b.YamaAyi = b.YamaTarihi = $"{(yama >> 4) + 2000:D4}-{yama & 0xF:D2}";
            }
            BootBolumleri(d, surum);
            CekirdegiOku(d, b);
            if (surum < 3) RamdiskiOku(d, b);
            return b;
        }

        static void BootBolumleri(byte[] d, uint surum)
        {
            if (surum >= 3)
            {
                long son = BolumlerSigiyorMu(d, 4096, 4096, U32(d, 8), U32(d, 12));   // çekirdek, ramdisk
                if (surum == 4 && U32(d, 1580) != 0 && son + U32(d, 1580) > d.Length) throw SigmayanBolum();   // imza sıfır olabilir
                return;
            }
            long sayfa = U32(d, 36);
            uint dt = U32(d, 40);
            BolumlerSigiyorMu(d, sayfa, sayfa, U32(d, 8), U32(d, 16), U32(d, 24), dt > 4 ? dt : 0,   // çekirdek, ramdisk, second, Samsung DT
                surum >= 1 ? U32(d, 1632) : 0, surum == 2 ? U32(d, 1648) : 0);                       // recovery_dtbo, DTB
        }

        /// <summary>
        /// Başlıkta yazan bölümler sırayla, her biri sayfa başında durur ve dosyaya sığmalıdır; sığmıyorsa indirme yarım
        /// kalmıştır. Yeri baştan ayrılmış yarım bir indirmede boy tamdır, eksik yer sıfırdır: baştan sona sıfır olan bölüm de
        /// eksik sayılır. Son bölümden sonraki dolgu aranmaz: imaj onsuz da tamdır, bazı araçlar yazmaz.
        /// </summary>
        /// <returns>Son bölümden sonraki sayfanın yeri.</returns>
        static long BolumlerSigiyorMu(byte[] d, long bas, long sayfa, params uint[] boyutlar)
        {
            if (sayfa == 0) return bas;
            foreach (uint n in boyutlar)
            {
                if (n == 0) continue;
                if (bas + n > d.Length) throw SigmayanBolum();
                if (new ReadOnlySpan<byte>(d, (int)bas, (int)n).IndexOfAnyExcept((byte)0) < 0)
                    throw new UyumHatasi(Dil.M("The image is incomplete: a part of it holds only zeros. Download it again."));
                bas += (n + sayfa - 1) / sayfa * sayfa;
            }
            return bas;
        }

        static UyumHatasi SigmayanBolum() =>
            new UyumHatasi(Dil.M("The image is incomplete: its header lists more data than the file holds. Download it again."));

        /// <summary>
        /// Bölümün kopyası açılır: çözücü bütün imajı alsaydı yarım bir LZ4 bloğunda bölümün sonunu geçip dolguyu okur, veriyi
        /// tam sanırdı. Kopyada dizinin dışına çıkıp hata verir.
        /// </summary>
        static byte[] Ac(byte[] d, int bas, int boyut)
        {
            byte[] b = new byte[boyut];
            Buffer.BlockCopy(d, bas, b, 0, boyut);
            return FoxUnpack3.Decompress(b, 0, boyut);
        }

        static void CekirdegiOku(byte[] d, ImajBilgisi b)
        {
            long boyut = U32(d, 8);
            long sayfa = b.BaslikSurumu >= 3 ? 4096 : U32(d, 36);
            if (boyut == 0 || sayfa + boyut > d.Length) return;
            try
            {
                byte[] k = Ac(d, (int)sayfa, (int)boyut);
                b.Cekirdek = FoxUnpack3.KernelRelease(k);
                b.CekirdekDerleyici = FoxUnpack3.KernelCompiler(k);
            }
            catch (Exception e) when (CozmeHatasi(e)) { }
        }

        static void RamdiskiOku(byte[] d, ImajBilgisi b)
        {
            long cekirdek = U32(d, 8), boyut = U32(d, 16), sayfa = U32(d, 36);
            if (sayfa == 0) return;
            long bas = sayfa + (cekirdek + sayfa - 1) / sayfa * sayfa;
            if (boyut == 0 || bas + boyut > d.Length) return;
            try
            {
                byte[] raw = Ac(d, (int)bas, (int)boyut);
                b.RamdiskOkundu = CpioMu(raw);
                bool prop = false, rom = false, rec = false;
                foreach (var g in CpioGirdileri(raw))
                {
                    if (!g.NormalDosya) continue;
                    if (!prop && (Ayni(g.Ad, "prop.default") || Ayni(g.Ad, "default.prop")))
                    {
                        prop = true;
                        string t = Metin(raw, g);
                        b.Cihaz = CihazAdi(t, "ro.product.device", "ro.product.system.device", "ro.product.vendor.device");
                    }
                    else if (!rom && RomFstabYolu.IsMatch(g.Ad)) { rom = true; b.RomFstab = FstabCoz(g.Ad, Metin(raw, g)); }
                    else if (!rec && RecoveryFstabYolu.IsMatch(g.Ad)) { rec = true; b.RecoveryFstab = FstabCoz(g.Ad, Metin(raw, g)); }
                }
            }
            catch (Exception e) when (CozmeHatasi(e))
            {
                throw new UyumHatasi(Dil.M("The ramdisk of the image could not be unpacked: {0}", e.Message), e);
            }
        }

        // ------------------------------------------------------------------ vendor_boot

        static ImajBilgisi VendorBootOku(byte[] d)
        {
            uint surum = U32(d, 8);
            if (surum != 3 && surum != 4)
                throw new UyumHatasi(Dil.M("vendor_boot header version {0} is not supported.", surum));
            long sayfa = U32(d, 12), boyut = U32(d, 24), baslik = U32(d, 2096);
            long bas = sayfa == 0 ? 0 : (baslik + sayfa - 1) / sayfa * sayfa;
            if (sayfa == 0 || boyut == 0)
                throw new UyumHatasi(Dil.M("The image is incomplete."));
            // ramdisk, DTB; v4'te ayrıca ramdisk parça tablosu ve bootconfig
            BolumlerSigiyorMu(d, bas, sayfa, U32(d, 24), U32(d, 2100), surum == 4 ? U32(d, 2112) : 0, surum == 4 ? U32(d, 2124) : 0);

            var b = new ImajBilgisi { VendorBoot = true, BaslikSurumu = surum };
            if (surum == 4)
            {
                b.Moduller = new List<Modul>();
                int son = d.Length;
                while (son > 0 && d[son - 1] == 0) son--;
                b.Ozet = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new ReadOnlySpan<byte>(d, 0, son)));
            }
            string prop = null;
            try
            {
                foreach (var (pBas, pBoyut, tur) in surum == 4 ? Parcalar(d, bas, boyut, sayfa) : new[] { ((int)bas, (int)boyut, 0) })
                {
                if (tur == 2) b.RecoveryParcasi = true;
                byte[] raw = Ac(d, pBas, pBoyut);
                if (raw.Length >= 110 && !CpioMu(raw)) throw new InvalidDataException("not a cpio archive");
                foreach (var g in CpioGirdileri(raw))
                {
                    if (b.Moduller != null && g.NormalDosya && ModulYolu.IsMatch(g.Ad))
                    {
                        b.Moduller.Add(ModulKarsilastirici.Oku(ModulKarsilastirici.AdiDuzelt(g.Ad), raw, g.Bas, g.Boyut));
                        if (b.Modul == null) b.Modul = b.Moduller[0].Surum;
                        continue;
                    }
                    if (prop == null && Ayni(g.Ad, "prop.default")) prop = Metin(raw, g);
                    // Derleyici bilgisi ilk modülde yoksa sonrakilerde aranır
                    else if ((b.Modul == null || b.ModulDerleyici == null) && ModulYolu.IsMatch(g.Ad))
                    {
                        if (b.Modul == null) b.Modul = SonrakiSozcuk(raw, g, "vermagic=", c => c > 0x20);
                        if (b.ModulDerleyici == null)
                            b.ModulDerleyici = SonrakiSozcuk(raw, g, "clang version ", c => c == '.' || (c >= '0' && c <= '9'));
                    }
                }
                }
            }
            catch (Exception e) when (CozmeHatasi(e))
            {
                throw new UyumHatasi(Dil.M("The ramdisk of the vendor_boot image could not be unpacked: {0}", e.Message), e);
            }
            if (prop == null)
                throw new UyumHatasi(Dil.M("prop.default was not found in the vendor_boot ramdisk, so its Android version and security patch are unknown."));

            b.RamdiskOkundu = true;

            string android = Ozellik(prop, "ro.build.version.release");
            string yama = Ozellik(prop, "ro.build.version.security_patch");
            if (!string.IsNullOrEmpty(android))
            {
                var p = android.Split('.').Concat(new[] { "0", "0" }).ToArray();
                b.AndroidSurumu = $"{p[0]}.{p[1]}.{p[2]}";
            }
            if (!string.IsNullOrEmpty(yama))
            {
                b.YamaTarihi = yama;
                b.YamaAyi = yama.Length >= 7 ? yama.Substring(0, 7) : yama;
            }
            b.Cihaz = CihazAdi(prop, "ro.product.device", "ro.product.system.device", "ro.product.vendor.device");
            return b;
        }

        /// <summary>
        /// Başlık v4'teki ramdisk parçaları: başlangıç, boyut, tür (1 platform, 2 recovery, 3 dlkm). Tablo DTB'den sonra
        /// gelir; her parça ayrı sıkıştırılmıştır.
        /// </summary>
        static (int Bas, int Boyut, int Tur)[] Parcalar(byte[] d, long bas, long boyut, long sayfa)
        {
            long Yuvarla(long n) => (n + sayfa - 1) / sayfa * sayfa;
            long tablo = bas + Yuvarla(boyut) + Yuvarla(U32(d, 2100));
            long adet = U32(d, 2116), girdi = U32(d, 2120);
            if (adet == 0) return new[] { ((int)bas, (int)boyut, 1) };
            if (adet > 64 || girdi < 12 || tablo + adet * girdi > d.Length) throw new InvalidDataException("vendor ramdisk table");
            var l = new (int, int, int)[adet];
            for (int i = 0; i < adet; i++)
            {
                int o = (int)(tablo + i * girdi);
                long n = U32(d, o), of = U32(d, o + 4);
                if (of + n > boyut) throw new InvalidDataException("vendor ramdisk table");
                l[i] = ((int)(bas + of), (int)n, (int)U32(d, o + 8));
            }
            return l;
        }

        // ------------------------------------------------------------------ cpio, prop, fstab

        struct CpioGirdisi { public string Ad; public int Bas, Boyut; public bool NormalDosya; }

        /// <summary>
        /// Arşiv "TRAILER!!!" kaydıyla biter. Bitmiyorsa sıkıştırılmış veri yarım demektir: GZipStream kesik akışta,
        /// FoxUnpack3 de sığmayan LZ4 bloğunda hata vermez. Çağıranlar bu yüzden sonuna kadar okur, erken çıkmaz.
        /// Bir kayıt başlığından (110 bayt) kısa veri de yarımdır: akış daha başında kesilmiştir. Bundan uzun olup cpio ile
        /// başlamayan veri (tanınmayan sıkıştırma) hata değildir, boş döner.
        /// </summary>
        static IEnumerable<CpioGirdisi> CpioGirdileri(byte[] raw)
        {
            if (raw.Length < 110) throw YarimArsiv();
            if (!CpioMu(raw)) yield break;
            int p = 0;
            while (p + 110 <= raw.Length)
            {
                string h = Encoding.ASCII.GetString(raw, p, 110);
                if (!h.StartsWith("07070", StringComparison.Ordinal)) throw YarimArsiv();
                int kip = Convert.ToInt32(h.Substring(14, 8), 16);
                int boyut = Convert.ToInt32(h.Substring(54, 8), 16);
                int ad = Convert.ToInt32(h.Substring(94, 8), 16);
                p += 110;
                if (ad < 1 || boyut < 0 || (long)p + ad > raw.Length) throw YarimArsiv();
                string isim = Encoding.ASCII.GetString(raw, p, ad - 1).TrimStart('/');
                p = (p + ad + 3) & ~3;
                if (isim == "TRAILER!!!") yield break;
                if ((long)p + boyut > raw.Length) throw YarimArsiv();
                yield return new CpioGirdisi { Ad = isim, Bas = p, Boyut = boyut, NormalDosya = (kip & 0xF000) == 0x8000 };
                p = (p + boyut + 3) & ~3;
            }
            throw YarimArsiv();
        }

        static bool CpioMu(byte[] raw) => raw.AsSpan().StartsWith("07070"u8);

        static UyumHatasi YarimArsiv() => new UyumHatasi(Dil.M("The image is incomplete or damaged: its ramdisk ends early. Download it again."));

        static bool Ayni(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        static string Metin(byte[] raw, CpioGirdisi g) => Encoding.ASCII.GetString(raw, g.Bas, g.Boyut);

        static string SonrakiSozcuk(byte[] d, CpioGirdisi g, string on, Func<byte, bool> gecerli)
        {
            byte[] desen = Encoding.ASCII.GetBytes(on);
            int son = g.Bas + g.Boyut;
            int bas = g.Bas;
            while (true)
            {
                int i = d.AsSpan(bas, son - bas).IndexOf(desen);
                if (i < 0) return null;
                int a = bas + i + desen.Length, z = a;
                while (z < son && gecerli(d[z])) z++;
                if (z > a) return Encoding.ASCII.GetString(d, a, z - a);
                bas = a;
            }
        }

        static string Ozellik(string prop, string ad)
        {
            var m = Regex.Match(prop, "^" + Regex.Escape(ad) + "=(.*)$", RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }

        /// <summary>
        /// Sırayla ilk cihaz adı. "generic" cihaz adı değildir: LineageOS'un kendi vendor_boot'unda
        /// ro.product.system.device=generic yazar, gerçek ad ro.product.vendor.device'tadır.
        /// </summary>
        static string CihazAdi(string prop, params string[] anahtarlar)
        {
            foreach (var a in anahtarlar)
            {
                string s = Ozellik(prop, a);
                if (!string.IsNullOrEmpty(s) && !s.StartsWith("generic", StringComparison.OrdinalIgnoreCase)) return s;
            }
            return null;
        }

        public static FstabBilgisi FstabCoz(string dosya, string metin)
        {
            var fs = new List<string>();
            var fe = new List<string>();
            bool meta = false;
            foreach (var ham in metin.Split('\n'))
            {
                string s = ham.Trim();
                if (s.Length == 0 || s[0] == '#') continue;
                var c = Regex.Split(s, @"\s+");
                if (c.Length < 5 || c[1] != "/data") continue;
                if (!fs.Contains(c[2])) fs.Add(c[2]);
                foreach (var o in c[4].Split(','))
                {
                    if (o.StartsWith("fileencryption=", StringComparison.OrdinalIgnoreCase))
                    {
                        string deger = o.Substring(15);
                        if (!fe.Contains(deger)) fe.Add(deger);
                    }
                    else if (o.StartsWith("metadata_encryption", StringComparison.OrdinalIgnoreCase) ||
                             o.StartsWith("keydirectory=", StringComparison.OrdinalIgnoreCase)) meta = true;
                }
            }
            if (fs.Count == 0) return null;
            int v2 = fe.Count(x => x.IndexOf(":v2", StringComparison.OrdinalIgnoreCase) >= 0);
            return new FstabBilgisi
            {
                Dosya = dosya,
                DosyaSistemi = string.Join("+", fs),
                FileEncryption = fe.Count > 0 ? string.Join(" | ", fe) : null,
                Fscrypt = fe.Count == 0 ? "none" : v2 == fe.Count ? "v2" : v2 == 0 ? "v1" : "mixed",
                MetadataSifreleme = meta
            };
        }

        /// <summary>
        /// Bozuk sıkıştırılmış veride çözücülerin atabildiği hatalar. FoxLzma düz Exception atar; bellek yetmemesi ve
        /// iptal bunların dışındadır ve yukarı geçer.
        /// </summary>
        static bool CozmeHatasi(Exception e) => !(e is OutOfMemoryException) && !(e is OperationCanceledException) && !(e is UyumHatasi);
    }
}
