using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace PatchCheck.Cekirdek
{
    /// <summary>ROM paketinden çıkarılabilen bir imaj.</summary>
    public sealed class PaketImaji
    {
        public string Ad;
        public long Boyut;
        /// <summary>Root yaması, geri dönüş ve recovery için gereken küçük imajlar; listede işaretli gelir.</summary>
        public bool Onerilen;
        /// <summary>Kısa açıklama; bilinmiyorsa boş.</summary>
        public string Aciklama = "";
    }

    /// <summary>
    /// ROM paketindeki imajları listeler ve seçilenleri diske yazar. İmajlar bellekte toplanmaz: system gibi bölümler
    /// 1 GB'tan büyüktür. Önce ".yarim" uzantısıyla yazılır, doğrulanınca asıl adını alır; hata ya da iptal olursa silinir.
    /// </summary>
    public static class ImajKaydedici
    {
        /// <summary>update_engine'in blok boyu. Yanlış olsaydı imajın SHA-256'sı tutmazdı.</summary>
        const int BLOK = 4096;
        const string YARIM = ".yarim";

        static readonly string[] onerilenler = { "boot", "init_boot", "vendor_boot", "vendor_kernel_boot", "recovery", "dtbo", "vbmeta", "vbmeta_system", "vbmeta_vendor" };
        static readonly string[] sistem = { "system", "system_ext", "system_other", "system_dlkm", "vendor", "vendor_dlkm", "product", "odm", "odm_dlkm", "my_product" };

        public sealed class Sonuc { public string Yol; public bool Yazildi; }

        // ------------------------------------------------------------------ listeleme

        public static List<PaketImaji> Listele(string romYolu) => DosyaOkuyucu.Hatali(() =>
        {
            var l = new List<PaketImaji>();
            PaketiAc(romYolu, s => { foreach (var p in Manifest(s)) l.Add(Yeni(p.Name, p.Size, true)); },
                             z => { foreach (var g in KokImajlari(z)) l.Add(Yeni(Ad(g), g.Length, false)); });
            return l.OrderBy(x => x.Onerilen ? Array.IndexOf(onerilenler, x.Ad) : Array.IndexOf(sistem, x.Ad) >= 0 ? 100 : 200)
                    .ThenBy(x => x.Ad, StringComparer.Ordinal).ToList();
        });

        static PaketImaji Yeni(string ad, long boyut, bool payload)
        {
            string a = ad switch
            {
                "boot" => Dil.M("Kernel"),
                "init_boot" => Dil.M("Generic ramdisk"),
                "vendor_boot" => Dil.M("Vendor ramdisk; holds the recovery on some devices"),
                "vendor_kernel_boot" => Dil.M("Kernel modules"),
                "recovery" => Dil.M("The ROM's own recovery"),
                "dtbo" => Dil.M("Device tree overlay"),
                "vbmeta" or "vbmeta_system" or "vbmeta_vendor" => Dil.M("Verified boot"),
                _ => Array.IndexOf(sistem, ad) >= 0 ? Dil.M("System partition") : payload ? Dil.M("Device firmware") : ""
            };
            return new PaketImaji { Ad = ad, Boyut = boyut, Onerilen = Array.IndexOf(onerilenler, ad) >= 0, Aciklama = a };
        }

        /// <summary>Paketin türüne göre payload akışını ya da kökünde .img olan zip'i verir.</summary>
        static void PaketiAc(string yol, Action<Stream> payload, Action<ZipArchive> zip)
        {
            if (DosyaOkuyucu.Tani(yol) == DosyaTuru.Payload)
            {
                using var s = DosyaOkuyucu.Ac(yol);
                payload(s);
                return;
            }
            using var z = ZipFile.OpenRead(yol);
            var g = z.GetEntry("payload.bin");
            if (g == null || z.GetEntry("boot.img") != null) { zip(z); return; }
            using var a = g.Open();
            payload(a);
        }

        static IEnumerable<ZipArchiveEntry> KokImajlari(ZipArchive z) =>
            z.Entries.Where(e => e.FullName.IndexOf('/') < 0 && e.FullName.EndsWith(".img", StringComparison.OrdinalIgnoreCase));

        static string Ad(ZipArchiveEntry g) => g.FullName.Substring(0, g.FullName.Length - 4);

        /// <summary>Bölümler ve işlemleri. Hiçbir bölüm istenmediği için akış, verinin başında kalır.</summary>
        static FoxPartition[] Manifest(Stream s) => DosyaOkuyucu.PayloadHatali(() => FoxPayload2.Extract(s, Array.Empty<string>()));

        // ------------------------------------------------------------------ kaydetme

        /// <summary>
        /// Seçilen imajları yazar. Var olan dosyanın üzerine yazılmaz. payload.bin'deki imaj manifest'teki SHA-256 ile,
        /// zip'teki imaj CRC ile doğrulanır. İlerleme 0-1 arasıdır.
        /// </summary>
        public static List<Sonuc> Kaydet(string romYolu, string klasor, IEnumerable<string> adlar, IProgress<double> ilerleme, CancellationToken iptal) => DosyaOkuyucu.Hatali(() =>
        {
            var secilen = new HashSet<string>(adlar);
            var l = new List<Sonuc>();
            string Hedef(string ad) => Path.Combine(klasor, ad + ".img");
            // Paketten gelen ad yola dönüşüyor: klasörün dışına çıkmamalı
            var gecersiz = secilen.FirstOrDefault(a => a.Length == 0 || a.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || a.IndexOf('/') >= 0 || a.IndexOf('\\') >= 0 || a.StartsWith("."));
            if (gecersiz != null) throw new UyumHatasi(Dil.M("The package has an image with an invalid name: {0}", gecersiz));
            foreach (var a in secilen.Where(a => File.Exists(Hedef(a))).ToList()) { l.Add(new Sonuc { Yol = Hedef(a) }); secilen.Remove(a); }
            if (secilen.Count == 0) return l;

            bool klasorVardi = Directory.Exists(klasor);
            Directory.CreateDirectory(klasor);
            var yarimlar = new List<string>();
            try
            {
                PaketiAc(romYolu, s => PayloadKaydet(s, secilen, klasor, Hedef, yarimlar, ilerleme, iptal),
                                  z => ZipKaydet(z, secilen, klasor, Hedef, yarimlar, ilerleme, iptal));
            }
            catch
            {
                foreach (var y in yarimlar) try { File.Delete(y); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
                // Bu işlemin açtığı klasör boş kaldıysa bırakılmaz
                try { if (!klasorVardi && !Directory.EnumerateFileSystemEntries(klasor).Any()) Directory.Delete(klasor); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
                throw;
            }
            foreach (var a in secilen) l.Add(new Sonuc { Yol = Hedef(a), Yazildi = true });
            return l;
        });

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling = true)]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        static extern bool GetDiskFreeSpaceExW(string klasor, out ulong bana, out ulong toplam, out ulong bos);

        /// <summary>
        /// Klasörün bulunduğu diskteki boş yer. Sürücü harfine bakılmaz: klasör başka bir diske bağlı ya da ağ yolu olabilir.
        /// Öğrenilemezse -1.
        /// </summary>
        static long BosYer(string klasor)
        {
            if (OperatingSystem.IsWindows()) return GetDiskFreeSpaceExW(klasor, out ulong bana, out _, out _) ? (long)Math.Min(bana, long.MaxValue) : -1;
            try { return new DriveInfo(klasor).AvailableFreeSpace; }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException) { return -1; }
        }

        static void YerVarMi(string klasor, long gereken)
        {
            long bos = BosYer(klasor);
            if (bos >= 0 && bos < gereken) throw new UyumHatasi(Dil.M("There is not enough free space in {0}: {1} is needed, {2} is free.", klasor, BoyutMetni(gereken), BoyutMetni(bos)));
        }

        public static string BoyutMetni(long b) =>
            b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB" : b >= 1L << 20 ? $"{b / (double)(1L << 20):0.#} MB" : $"{Math.Max(1, b >> 10)} KB";

        sealed class Sayac
        {
            readonly IProgress<double> hedef;
            readonly double toplam;
            long biten;
            public Sayac(IProgress<double> hedef, double toplam) { this.hedef = hedef; this.toplam = Math.Max(1, toplam); }
            public void Ekle(long n) => hedef?.Report(Math.Min(1, Interlocked.Add(ref biten, n) / toplam));
        }

        static void PayloadKaydet(Stream s, HashSet<string> secilen, string klasor, Func<string, string> hedef, List<string> yarimlar, IProgress<double> ilerleme, CancellationToken iptal)
        {
            var bolumler = Manifest(s).Where(p => secilen.Contains(p.Name)).ToList();
            var isler = new List<FoxOp>();
            foreach (var p in bolumler)
            {
                if (p.Hash == null || p.Hash.Length != 32) throw new UyumHatasi(Dil.M("The payload manifest has no SHA-256 for {0}, so the image cannot be verified.", p.Name));
                foreach (var o in p.Ops)
                {
                    if (o.Type == 6 || o.Type == 7) continue;   // sıfır bloklar: dosya zaten sıfırla başlar
                    if (o.Type != 0 && o.Type != 1 && o.Type != 8) throw new UyumHatasi(Dil.M("This is an incremental package: it only holds the differences to another build. Use the full package."));
                    isler.Add(o);
                }
            }
            isler.Sort((a, b) => a.Off.CompareTo(b.Off));
            YerVarMi(klasor, bolumler.Sum(p => p.Size));
            // Çözme sürenin çoğunu alır; doğrulama okumadan ibarettir ve dörtte bir ağırlıkla sayılır
            var sayac = new Sayac(ilerleme, isler.Sum(o => o.Len) + bolumler.Sum(p => p.Size) / 4.0);

            var dosyalar = new Dictionary<FoxPartition, SafeFileHandle>();
            var gorevler = new List<Task>();
            using var hatada = CancellationTokenSource.CreateLinkedTokenSource(iptal);
            using var sira = new SemaphoreSlim(Math.Max(2, Environment.ProcessorCount));
            try
            {
                foreach (var p in bolumler)
                {
                    string y = hedef(p.Name) + YARIM;
                    yarimlar.Add(y);
                    dosyalar[p] = File.OpenHandle(y, FileMode.Create, FileAccess.ReadWrite, FileShare.None, FileOptions.None);
                    RandomAccess.SetLength(dosyalar[p], p.Size);
                }
                long yer = 0;
                byte[] atla = new byte[1 << 20];
                foreach (var o in isler)
                {
                    if (o.Off < yer) throw new UyumHatasi(Dil.M("payload.bin could not be read: {0}", "offset"));
                    while (yer < o.Off)
                    {
                        hatada.Token.ThrowIfCancellationRequested();
                        int k = s.Read(atla, 0, (int)Math.Min(atla.Length, o.Off - yer));
                        if (k <= 0) throw new UyumHatasi(Dil.M("payload.bin is incomplete. Download the ROM again."));
                        yer += k;
                    }
                    byte[] ham = new byte[o.Len];
                    try { s.ReadExactly(ham); }
                    catch (EndOfStreamException e) { throw new UyumHatasi(Dil.M("payload.bin is incomplete. Download the ROM again."), e); }
                    yer += o.Len;
                    // Aynı anda en çok işlemci sayısı kadar parça bellekte durur
                    sira.Wait(hatada.Token);
                    gorevler.Add(Task.Run(() =>
                    {
                        try { IslemiYaz(o, ham, dosyalar[o.Part]); sayac.Ekle(o.Len); }
                        catch { hatada.Cancel(); throw; }
                        finally { sira.Release(); }
                    }));
                }
                GorevleriBekle(gorevler);
                foreach (var p in bolumler)
                    if (!OzetAl(dosyalar[p], p.Size, sayac, iptal).AsSpan().SequenceEqual(p.Hash))
                        throw new UyumHatasi(Dil.M("The package is damaged: an image does not match the SHA-256 in its manifest. Download the ROM again."));
            }
            catch (OperationCanceledException) when (!iptal.IsCancellationRequested)
            {
                GorevleriBekle(gorevler);   // asıl hata bir görevde
                throw;
            }
            finally
            {
                try { Task.WaitAll(gorevler.ToArray()); } catch (AggregateException) { }   // dosyalar kapanmadan önce hepsi bitmeli
                foreach (var d in dosyalar.Values) d.Dispose();
            }
            foreach (var p in bolumler) { iptal.ThrowIfCancellationRequested(); File.Move(hedef(p.Name) + YARIM, hedef(p.Name)); }
        }

        static void GorevleriBekle(List<Task> l)
        {
            try { Task.WaitAll(l.ToArray()); }
            catch (AggregateException a)
            {
                var e = a.Flatten().InnerExceptions.FirstOrDefault(x => !(x is OperationCanceledException)) ?? a.InnerException;
                if (e is InvalidDataException || e is IndexOutOfRangeException || e is ArgumentException || e is OverflowException)
                    throw new UyumHatasi(Dil.M("payload.bin could not be read: {0}", e.Message), e);
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e).Throw();
            }
        }

        static void IslemiYaz(FoxOp o, byte[] ham, SafeFileHandle f)
        {
            long toplam = 0;
            for (int i = 1; i < o.Ext.Count; i += 2) toplam += o.Ext[i] * BLOK;
            byte[] d = o.Type == 0 ? ham : o.Type == 1 ? FoxBz2.Decode(ham, checked((int)toplam)) : FoxXz.Decode(ham, checked((int)toplam));
            long bas = 0;
            for (int i = 0; i < o.Ext.Count; i += 2)
            {
                long yer = o.Ext[i] * BLOK, uz = o.Ext[i + 1] * BLOK;
                long n = Math.Min(Math.Min(uz, d.Length - bas), o.Part.Size - yer);
                if (n > 0) RandomAccess.Write(f, new ReadOnlySpan<byte>(d, (int)bas, (int)n), yer);
                bas += uz;
            }
        }

        static byte[] OzetAl(SafeFileHandle f, long boyut, Sayac sayac, CancellationToken iptal)
        {
            using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] t = new byte[1 << 20];
            for (long y = 0; y < boyut;)
            {
                iptal.ThrowIfCancellationRequested();
                int k = RandomAccess.Read(f, t, y);
                if (k <= 0) break;
                h.AppendData(t, 0, k);
                y += k;
                sayac.Ekle(k / 4);
            }
            return h.GetHashAndReset();
        }

        static void ZipKaydet(ZipArchive z, HashSet<string> secilen, string klasor, Func<string, string> hedef, List<string> yarimlar, IProgress<double> ilerleme, CancellationToken iptal)
        {
            var g = KokImajlari(z).Where(x => secilen.Contains(Ad(x))).ToList();
            YerVarMi(klasor, g.Sum(x => x.Length));
            var sayac = new Sayac(ilerleme, g.Sum(x => x.Length));
            byte[] t = new byte[1 << 20];
            foreach (var x in g)
            {
                string y = hedef(Ad(x)) + YARIM;
                yarimlar.Add(y);
                uint crc = DosyaOkuyucu.CRC_BAS;
                long n = 0;
                using (var s = x.Open())
                using (var f = new FileStream(y, FileMode.Create, FileAccess.Write))
                {
                    int k;
                    while ((k = s.Read(t, 0, t.Length)) > 0)
                    {
                        iptal.ThrowIfCancellationRequested();
                        f.Write(t, 0, k);
                        crc = DosyaOkuyucu.CrcEkle(crc, t, k);
                        n += k;
                        sayac.Ekle(k);
                    }
                }
                if (n != x.Length || ~crc != x.Crc32) throw new UyumHatasi(Dil.M("The zip is damaged: the checksum of {0} does not match. Download it again.", x.FullName));
            }
            foreach (var x in g) File.Move(hedef(Ad(x)) + YARIM, hedef(Ad(x)));
        }
    }
}
