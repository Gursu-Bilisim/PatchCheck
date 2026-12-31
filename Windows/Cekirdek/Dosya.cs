using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;

namespace PatchCheck.Cekirdek
{
    public enum DosyaTuru
    {
        Bilinmiyor,
        /// <summary>İçinde payload.bin (A/B) ya da kökünde boot.img (A-only) olan zip.</summary>
        RomPaketi,
        Payload,
        /// <summary>İçinde recovery imajı olan zip ya da tar.</summary>
        RecoveryPaketi,
        VendorBootImaji,
        /// <summary>"ANDROID!" başlıklı imaj: ROM'un boot.img'i de recovery de olabilir, kullanıcı seçer.</summary>
        AndroidImaji
    }

    public sealed class RomBilgisi
    {
        public string Yol;
        public string Ad => Path.GetFileName(Yol);
        /// <summary>Paketin yazıldığı cihaz adları (metadata, pre-device). Çıplak boot.img ve payload.bin'de boş.</summary>
        public string[] Cihazlar = Array.Empty<string>();
        /// <summary>Paketin güvenlik yaması, tam tarih (metadata, post-security-patch-level).</summary>
        public string YamaTarihi;
        public ImajBilgisi Boot;
        /// <summary>payload.bin'deki bölümler; başka dosyalarda null.</summary>
        public string[] Bolumler;
        public bool ImajlariKaydedilebilir;
        /// <summary>Paketin Android API düzeyi (metadata, post-sdk-level); yoksa 0.</summary>
        public int Sdk;
        /// <summary>Başlık v4: ROM'un kendi vendor_boot'u ve vendor_dlkm'deki modüller. Yoksa ya da okunamadıysa null.</summary>
        public ImajBilgisi VendorBoot;
        public List<Modul> Dlkm;

        // Başlık v4'te boot imajının Android sürümü ve yaması boş olabilir (Pixel 6); o zaman paketin metadata'sı kullanılır
        public string AndroidSurumu => Boot?.AndroidSurumu ?? SdkSurumu(Sdk);
        public string YamaAyi => Boot?.YamaAyi ?? (YamaTarihi != null && YamaTarihi.Length >= 7 ? YamaTarihi.Substring(0, 7) : null);
        public int AndroidAna => AndroidSurumu != null && int.TryParse(AndroidSurumu.Split('.')[0], out int v) ? v : 0;

        /// <summary>API 31 ve 32 ikisi de Android 12'dir; 33'ten sonra her API düzeyi bir ana sürümdür.</summary>
        static string SdkSurumu(int sdk) => sdk >= 33 ? (sdk - 20) + ".0.0" : sdk >= 31 ? "12.0.0" : sdk == 30 ? "11.0.0" : null;
        public string Cihaz => Cihazlar.Length > 0 ? string.Join(" / ", Cihazlar) : null;
        /// <summary>Gösterilecek yama: varsa tam tarih, yoksa boot başlığındaki ay.</summary>
        public string Yama => YamaTarihi ?? Boot?.YamaAyi;
    }

    public sealed class RecoveryBilgisi
    {
        public string Yol;
        public string Ad => Path.GetFileName(Yol);
        /// <summary>Zip ya da tar içindeki imajın adı; dosya imajın kendisiyse null.</summary>
        public string IcAd;
        public ImajBilgisi Imaj;
    }

    /// <summary>Dosyaları içeriğinden tanır ve okur. Diske yazmaz; imajları ImajKaydedici yazar.</summary>
    public static class DosyaOkuyucu
    {
        const string PAYLOAD = "payload.bin";
        const string METADATA = "META-INF/com/android/metadata";
        const long EN_BUYUK_IMAJ = 1L << 30;

        // ------------------------------------------------------------------ tanıma

        public static DosyaTuru Tani(string yol)
        {
            byte[] b = Hatali(() =>
            {
                using var s = Ac(yol);
                return Oku(s, 512);
            });
            if (ImajOkuyucu.VendorBootMu(b)) return DosyaTuru.VendorBootImaji;
            if (ImajOkuyucu.AndroidMi(b)) return DosyaTuru.AndroidImaji;
            if (b.Length >= 4 && b[0] == 'C' && b[1] == 'r' && b[2] == 'A' && b[3] == 'U') return DosyaTuru.Payload;
            if (b.Length >= 2 && b[0] == 'P' && b[1] == 'K')
                return Hatali(() =>
                {
                    using var z = ZipFile.OpenRead(yol);
                    if (z.GetEntry(PAYLOAD) != null || z.GetEntry("boot.img") != null) return DosyaTuru.RomPaketi;
                    return RecoveryGirdisi(z) != null ? DosyaTuru.RecoveryPaketi : DosyaTuru.Bilinmiyor;
                });
            if (TarMi(b))
                return Hatali(() => TardanOku(yol, out _) != null ? DosyaTuru.RecoveryPaketi : DosyaTuru.Bilinmiyor);
            return DosyaTuru.Bilinmiyor;
        }

        /// <summary>
        /// "ANDROID!" imajı için kullanıcıya önerilecek seçenek. Kesin değildir: recovery'si boot bölümünde olan
        /// cihazlarda ROM'un boot.img'inde de recovery.fstab bulunur.
        /// </summary>
        public static bool RecoveryOlabilir(string yol)
        {
            string ad = Path.GetFileName(yol).ToLowerInvariant();
            if (new[] { "recovery", "fox", "twrp", "pbrp", "shrp" }.Any(ad.Contains)) return true;
            if (ad.Contains("boot")) return false;
            try { return ImajOkuyucu.Oku(File.ReadAllBytes(yol)).RecoveryFstab != null; }
            catch (Exception e) when (e is IOException || e is UyumHatasi || e is UnauthorizedAccessException) { return false; }
        }

        // ------------------------------------------------------------------ ROM

        public static RomBilgisi RomOku(string yol, CancellationToken iptal) => Hatali(() =>
        {
            var r = new RomBilgisi { Yol = yol };
            switch (Tani(yol))
            {
                case DosyaTuru.AndroidImaji:
                    r.Boot = ImajOkuyucu.Oku(File.ReadAllBytes(yol));
                    return r;
                case DosyaTuru.Payload:
                    using (var s = Ac(yol)) BootuPayloaddanOku(r, s, iptal);
                    if (V4ModulleriGerekli(r)) using (var s = Ac(yol)) ModulleriPayloaddanOku(r, s, iptal);
                    r.ImajlariKaydedilebilir = true;
                    return r;
                case DosyaTuru.RomPaketi:
                    using (var z = ZipFile.OpenRead(yol))
                    {
                        MetadataOku(z, r);
                        var boot = z.GetEntry("boot.img");
                        if (boot != null)
                        {
                            r.Boot = ImajOkuyucu.Oku(GirdiOku(boot, iptal));
                            var vb = z.GetEntry("vendor_boot.img");
                            if (r.Boot.BaslikSurumu >= 4 && vb != null) r.VendorBoot = VendorBootDene(GirdiOku(vb, iptal));
                        }
                        else
                        {
                            using (var s = z.GetEntry(PAYLOAD).Open()) BootuPayloaddanOku(r, s, iptal);
                            if (V4ModulleriGerekli(r)) using (var s = z.GetEntry(PAYLOAD).Open()) ModulleriPayloaddanOku(r, s, iptal);
                        }
                    }
                    r.ImajlariKaydedilebilir = true;
                    return r;
                default:
                    throw new UyumHatasi(Dil.M("This file is not a ROM package: it has neither payload.bin nor boot.img at its root."));
            }
        });

        static void MetadataOku(ZipArchive z, RomBilgisi r)
        {
            var g = z.GetEntry(METADATA);
            if (g == null) return;
            using var o = new StreamReader(g.Open());
            foreach (var ham in o.ReadToEnd().Split('\n'))
            {
                string s = ham.Trim();
                if (r.YamaTarihi == null && s.StartsWith("post-security-patch-level=", StringComparison.Ordinal))
                    r.YamaTarihi = s.Substring(s.IndexOf('=') + 1).Trim();
                else if (r.Sdk == 0 && s.StartsWith("post-sdk-level=", StringComparison.Ordinal))
                    int.TryParse(s.Substring(s.IndexOf('=') + 1), out r.Sdk);
                else if (r.Cihazlar.Length == 0 && s.StartsWith("pre-device=", StringComparison.Ordinal))
                    // AOSP birden çok cihaz adını '|' ile ayırır
                    r.Cihazlar = s.Substring(s.IndexOf('=') + 1).Split(new[] { '|', ',' }, StringSplitOptions.RemoveEmptyEntries)
                                  .Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
            }
            if (string.IsNullOrEmpty(r.YamaTarihi)) r.YamaTarihi = null;
        }

        static void BootuPayloaddanOku(RomBilgisi r, Stream s, CancellationToken iptal)
        {
            var hepsi = PayloaddanCikar(s, new[] { "boot" }, iptal);
            r.Bolumler = hepsi.Select(p => p.Name).ToArray();
            var boot = hepsi.FirstOrDefault(p => p.Name == "boot");
            if (boot == null) throw new UyumHatasi(Dil.M("payload.bin has no boot partition."));
            r.Boot = ImajOkuyucu.Oku(boot.Data);
        }

        static bool V4ModulleriGerekli(RomBilgisi r) => r.Boot.BaslikSurumu >= 4 && r.Bolumler.Contains("vendor_boot");

        /// <summary>
        /// Recovery'si ayrı bölümde olan cihazlarda vendor_boot'ta prop.default yoktur ve imaj okunamaz; bu, ROM'un
        /// öteki imajlarla denetlenmesine engel değildir.
        /// </summary>
        static ImajBilgisi VendorBootDene(byte[] d)
        {
            try { return ImajOkuyucu.Oku(d); }
            catch (UyumHatasi) { return null; }
        }

        static void ModulleriPayloaddanOku(RomBilgisi r, Stream s, CancellationToken iptal)
        {
            foreach (var p in PayloaddanCikar(s, new[] { "vendor_boot", "vendor_dlkm" }, iptal))
            {
                if (p.Data == null) continue;
                if (p.Name == "vendor_boot") r.VendorBoot = VendorBootDene(p.Data);
                else r.Dlkm = ModulKarsilastirici.ImajdanOku(p.Data);
            }
        }

        static FoxPartition[] PayloaddanCikar(Stream s, string[] bolumler, CancellationToken iptal) => PayloadHatali(() =>
        {
            var hepsi = FoxPayload2.Extract(new IptalliAkis(s, iptal), bolumler);
            // Manifest'te özet yoksa imaj doğrulanamaz; doğrulanmamış imajla hüküm verilmez
            var ozetsiz = hepsi.FirstOrDefault(p => p.Data != null && (p.Hash == null || p.Hash.Length != 32));
            if (ozetsiz != null) throw new UyumHatasi(Dil.M("The payload manifest has no SHA-256 for {0}, so the image cannot be verified.", ozetsiz.Name));
            return hepsi;
        });

        /// <summary>payload.bin okurken çıkan hataları kullanıcıya gösterilecek iletiye çevirir.</summary>
        internal static FoxPartition[] PayloadHatali(Func<FoxPartition[]> is_)
        {
            try { return is_(); }
            catch (EndOfStreamException e) { throw new UyumHatasi(Dil.M("payload.bin is incomplete. Download the ROM again."), e); }
            catch (InvalidDataException e) when (e.Message.Contains("incremental"))
            {
                throw new UyumHatasi(Dil.M("This is an incremental package: it only holds the differences to another build. Use the full package."), e);
            }
            catch (InvalidDataException e) when (e.Message.Contains("SHA-256"))
            {
                throw new UyumHatasi(Dil.M("The package is damaged: an image does not match the SHA-256 in its manifest. Download the ROM again."), e);
            }
            // Bozuk veride çözücüler dizin dışına çıkabilir
            catch (Exception e) when (e is InvalidDataException || e is IndexOutOfRangeException || e is ArgumentException || e is OverflowException)
            {
                throw new UyumHatasi(Dil.M("payload.bin could not be read: {0}", e.Message), e);
            }
        }

        // ------------------------------------------------------------------ recovery

        public static RecoveryBilgisi RecoveryOku(string yol, CancellationToken iptal) => Hatali(() =>
        {
            var r = new RecoveryBilgisi { Yol = yol };
            byte[] d;
            switch (Tani(yol))
            {
                case DosyaTuru.AndroidImaji:
                case DosyaTuru.VendorBootImaji:
                    d = File.ReadAllBytes(yol);
                    break;
                case DosyaTuru.RecoveryPaketi:
                    if (TarMi(BasiniOku(yol))) d = TardanOku(yol, out r.IcAd);
                    else
                        using (var z = ZipFile.OpenRead(yol))
                        {
                            var g = RecoveryGirdisi(z);
                            r.IcAd = g.FullName;
                            d = GirdiOku(g, iptal);
                        }
                    break;
                default:
                    throw new UyumHatasi(Dil.M("No recovery image was found in this file."));
            }
            iptal.ThrowIfCancellationRequested();
            r.Imaj = ImajOkuyucu.Oku(d);
            return r;
        });

        /// <summary>Önce recovery.img, sonra başlığı ANDROID! ya da VNDRBOOT olan ilk .img.</summary>
        static ZipArchiveEntry RecoveryGirdisi(ZipArchive z)
        {
            var imajlar = z.Entries.Where(e => e.FullName.EndsWith(".img", StringComparison.OrdinalIgnoreCase))
                                   .OrderBy(e => string.Equals(e.FullName, "recovery.img", StringComparison.OrdinalIgnoreCase) ? 0 : 1);
            foreach (var e in imajlar)
            {
                using var s = e.Open();
                byte[] b = Oku(s, 8);
                if (ImajOkuyucu.AndroidMi(b) || ImajOkuyucu.VendorBootMu(b)) return e;
            }
            return null;
        }

        static bool TarMi(byte[] b) => b.Length >= 262 && Encoding.ASCII.GetString(b, 257, 5) == "ustar";

        /// <summary>Samsung (Odin) paketleri: tar içinde recovery.img ya da vendor_boot.img, çıplak ya da .lz4.</summary>
        static byte[] TardanOku(string yol, out string icAd)
        {
            icAd = null;
            using var s = Ac(yol);
            using var t = new TarReader(s);
            TarEntry e;
            while ((e = t.GetNextEntry()) != null)
            {
                string ad = Path.GetFileName(e.Name).ToLowerInvariant();
                if (e.DataStream == null || e.Length > EN_BUYUK_IMAJ) continue;
                if (ad != "recovery.img" && ad != "recovery.img.lz4" && ad != "vendor_boot.img" && ad != "vendor_boot.img.lz4") continue;
                byte[] d = Oku(e.DataStream, e.Length);
                if (ad.EndsWith(".lz4", StringComparison.Ordinal)) d = FoxUnpack3.Decompress(d, 0, d.Length);
                if (!ImajOkuyucu.AndroidMi(d) && !ImajOkuyucu.VendorBootMu(d)) continue;
                icAd = e.Name;
                return d;
            }
            return null;
        }

        // ------------------------------------------------------------------ yardımcılar

        internal static FileStream Ac(string yol) => new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);

        static byte[] BasiniOku(string yol) { using var s = Ac(yol); return Oku(s, 512); }

        /// <summary>En çok n bayt okur; akış daha kısaysa olanı döndürür.</summary>
        static byte[] Oku(Stream s, long n)
        {
            byte[] b = new byte[n];
            int r = 0, k;
            while (r < b.Length && (k = s.Read(b, r, b.Length - r)) > 0) r += k;
            if (r < b.Length) Array.Resize(ref b, r);
            return b;
        }

        static byte[] GirdiOku(ZipArchiveEntry g, CancellationToken iptal)
        {
            if (g.Length > EN_BUYUK_IMAJ) throw new UyumHatasi(Dil.M("{0} is too large to be a boot or recovery image.", g.FullName));
            byte[] d;
            using (var s = g.Open()) d = Oku(new IptalliAkis(s, iptal), g.Length);
            if (d.Length != g.Length || Crc32(d) != g.Crc32)
                throw new UyumHatasi(Dil.M("The zip is damaged: the checksum of {0} does not match. Download it again.", g.FullName));
            return d;
        }

        static readonly uint[] crcTablosu = CrcTablosu();
        static uint[] CrcTablosu()
        {
            var t = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[i] = c;
            }
            return t;
        }
        static uint Crc32(byte[] d) => ~CrcEkle(CRC_BAS, d, d.Length);

        internal const uint CRC_BAS = 0xFFFFFFFF;
        internal static uint CrcEkle(uint c, byte[] d, int n)
        {
            for (int i = 0; i < n; i++) c = crcTablosu[(c ^ d[i]) & 0xFF] ^ (c >> 8);
            return c;
        }

        /// <summary>Dosya ve zip hatalarını kullanıcıya gösterilecek iletiye çevirir.</summary>
        internal static T Hatali<T>(Func<T> is_)
        {
            try { return is_(); }
            catch (Exception e) when (e is UyumHatasi || e is OperationCanceledException) { throw; }
            catch (FileNotFoundException e) { throw new UyumHatasi(Dil.M("The file was not found: {0}", e.FileName), e); }
            catch (UnauthorizedAccessException e) { throw new UyumHatasi(Dil.M("Access was denied: {0}", e.Message), e); }
            catch (InvalidDataException e) { throw new UyumHatasi(Dil.M("The file is damaged or incomplete: {0}", e.Message), e); }
            catch (IOException e) { throw new UyumHatasi(Dil.M("The file could not be read or written: {0}", e.Message), e); }
            catch (OutOfMemoryException e) { throw new UyumHatasi(Dil.M("There is not enough memory to read this file."), e); }
        }

        /// <summary>Uzun süren okumayı iptal edebilmek için: her okumadan önce iptal istendi mi diye bakar.</summary>
        sealed class IptalliAkis : Stream
        {
            readonly Stream s;
            readonly CancellationToken iptal;
            public IptalliAkis(Stream s, CancellationToken iptal) { this.s = s; this.iptal = iptal; }
            public override int Read(byte[] b, int o, int n) { iptal.ThrowIfCancellationRequested(); return s.Read(b, o, n); }
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override long Seek(long o, SeekOrigin k) => throw new NotSupportedException();
            public override void SetLength(long v) => throw new NotSupportedException();
            public override void Write(byte[] b, int o, int n) => throw new NotSupportedException();
        }
    }
}
