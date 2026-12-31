using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace PatchCheck.Testler
{
    /// <summary>Kuralları gerçek ROM olmadan denemek için küçük imajlar, zip'ler ve payload.bin üretir.</summary>
    static class SahteImaj
    {
        public const string BANNER = "\0\0Linux version {0} (build@host) (Android clang version {1} (r1)) #1 SMP\n\0";

        static void U32(byte[] d, int o, uint v) => BitConverter.GetBytes(v).CopyTo(d, o);
        static int Yuvarla(int n, int s) => (n + s - 1) / s * s;

        static uint OsSurumu(string android, string yama)
        {
            if (android == null) return 0;
            uint a = uint.Parse(android.Split('.')[0]);
            uint b = android.Contains('.') ? uint.Parse(android.Split('.')[1]) : 0;
            uint y = uint.Parse(yama.Substring(0, 4)) - 2000, m = uint.Parse(yama.Substring(5, 2));
            return (a << 25) | (b << 18) | (y << 4) | m;
        }

        public static byte[] Cpio(params (string Ad, string Icerik)[] dosyalar) =>
            CpioHam(Array.ConvertAll(dosyalar, x => (x.Ad, Encoding.ASCII.GetBytes(x.Icerik))));

        static byte[] CpioHam((string Ad, byte[] Icerik)[] dosyalar)
        {
            var m = new MemoryStream();
            void Ekle(string ad, byte[] ic, int kip)
            {
                string h = "070701" + "00000001" + kip.ToString("X8") + "00000000" + "00000000" + "00000001" + "00000000" +
                           ic.Length.ToString("X8") + "00000000" + "00000000" + "00000000" + "00000000" + (ad.Length + 1).ToString("X8") + "00000000";
                m.Write(Encoding.ASCII.GetBytes(h + ad + "\0"));
                while (m.Length % 4 != 0) m.WriteByte(0);
                m.Write(ic);
                while (m.Length % 4 != 0) m.WriteByte(0);
            }
            foreach (var (ad, ic) in dosyalar) Ekle(ad, ic, 0x81A4);
            Ekle("TRAILER!!!", Array.Empty<byte>(), 0);
            return m.ToArray();
        }

        public static byte[] Gzip(byte[] d)
        {
            var m = new MemoryStream();
            using (var g = new GZipStream(m, CompressionLevel.Optimal, true)) g.Write(d);
            return m.ToArray();
        }

        public static byte[] GzipYarim(byte[] d) { byte[] g = Gzip(d); return g[..(g.Length * 2 / 3)]; }

        /// <summary>Arka arkaya sıkıştırılmamış LZ4 legacy blokları. Yarım: son bloğun boyu verinin sonunu aşar.</summary>
        public static byte[] Lz4Legacy(byte[] d, int blok = 256, bool yarim = false)
        {
            var m = new MemoryStream();
            m.Write(new byte[] { 0x02, 0x21, 0x4C, 0x18 });
            for (int p = 0; p < d.Length; p += blok)
            {
                int n = Math.Min(blok, d.Length - p);
                var b = new MemoryStream();
                b.WriteByte((byte)(n < 15 ? n << 4 : 0xF0));
                if (n >= 15) { int k = n - 15; for (; k >= 255; k -= 255) b.WriteByte(255); b.WriteByte((byte)k); }
                b.Write(d, p, n);
                m.Write(BitConverter.GetBytes((uint)b.Length));
                m.Write(b.ToArray());
            }
            byte[] s = m.ToArray();
            return yarim ? s[..^40] : s;
        }

        static void Dolu(byte[] d, int bas, int boy) { for (int i = 0; i < boy; i++) d[bas + i] = 0xD7; }

        /// <summary>Sıkıştırılmamış tek bloklu LZ4 frame (blok ve içerik özeti yok).</summary>
        public static byte[] Lz4Frame(byte[] d)
        {
            var m = new MemoryStream();
            m.Write(new byte[] { 0x04, 0x22, 0x4D, 0x18, 0x60, 0x70, 0 });
            m.Write(BitConverter.GetBytes(0x80000000u | (uint)d.Length));
            m.Write(d);
            m.Write(new byte[4]);
            return m.ToArray();
        }

        /// <summary>
        /// Başlık v2 (ya da 4'ten büyük başlıkla Samsung --dt; o değer DT'nin boyudur) boot veya recovery imajı.
        /// Paket: ramdisk'in sıkıştırılmış hâli, verilmezse gzip. Dtb: v2'nin son bölümünün boyu.
        /// </summary>
        public static byte[] BootV2(string android, string yama, byte[] ramdisk, string cekirdek = "4.14.1", string clang = "17.0.0", uint baslik = 2, byte[] paket = null, int dtb = 0)
        {
            byte[] k = Encoding.ASCII.GetBytes(string.Format(BANNER, cekirdek, clang)), r = paket ?? Gzip(ramdisk);
            const int S = 4096;
            int son = baslik > 4 ? (int)baslik : dtb;
            byte[] d = new byte[S + Yuvarla(k.Length, S) + Yuvarla(r.Length, S) + Yuvarla(son, S)];
            if (baslik == 2) U32(d, 1648, (uint)dtb);
            if (son > 0) Dolu(d, d.Length - Yuvarla(son, S), son);
            Encoding.ASCII.GetBytes("ANDROID!").CopyTo(d, 0);
            U32(d, 8, (uint)k.Length); U32(d, 16, (uint)r.Length); U32(d, 36, S); U32(d, 40, baslik); U32(d, 44, OsSurumu(android, yama));
            k.CopyTo(d, S);
            r.CopyTo(d, S + Yuvarla(k.Length, S));
            return d;
        }

        public static byte[] BootV3(string android, string yama, string cekirdek, string clang, uint baslik = 3)
        {
            string b = clang == null ? "\0\0Linux version " + cekirdek + " (build@host) (gcc) #1\n\0" : string.Format(BANNER, cekirdek, clang);
            byte[] k = Encoding.ASCII.GetBytes(b);
            byte[] d = new byte[4096 * 2];
            Encoding.ASCII.GetBytes("ANDROID!").CopyTo(d, 0);
            U32(d, 8, (uint)k.Length); U32(d, 16, OsSurumu(android, yama)); U32(d, 40, baslik);
            k.CopyTo(d, 4096);
            return d;
        }

        public static byte[] VendorBoot(string cihaz, string android, string yama, string vermagic, string clang, uint baslik = 3, string ekProp = "", Func<byte[], byte[]> paketle = null, int dtb = 0)
        {
            var l = new List<(string, string)>
            {
                ("prop.default", $"ro.build.version.release={android}\nro.build.version.security_patch={yama}\n{(cihaz == null ? "" : "ro.product.device=" + cihaz + "\n")}{ekProp}")
            };
            if (vermagic != null)
                l.Add(("lib/modules/a.ko", "\0vermagic=" + vermagic + " SMP preempt\0" + (clang != null ? "Android clang version " + clang + " (r1)\0" : "")));
            byte[] r = (paketle ?? Gzip)(Cpio(l.ToArray()));
            byte[] d = new byte[4096 + Yuvarla(r.Length, 4096) + Yuvarla(dtb, 4096)];
            U32(d, 2100, (uint)dtb);
            Dolu(d, d.Length - Yuvarla(dtb, 4096), dtb);
            Encoding.ASCII.GetBytes("VNDRBOOT").CopyTo(d, 0);
            U32(d, 8, baslik); U32(d, 12, 4096); U32(d, 24, (uint)r.Length); U32(d, 2096, 2112);
            r.CopyTo(d, 4096);
            return d;
        }

        /// <summary>En küçük 64 bit ELF modülü: .modinfo, __ksymtab_strings ve __versions bölümleri. Sunulan sembol
        /// "ad=7" yazılırsa CRC'si __crc_ sembolüyle, yalnız "ad" yazılırsa CRC'siz eklenir.</summary>
        public static byte[] Ko(string ad, string surum, (string Sembol, uint Crc)[] ister, params string[] sunar)
        {
            // Birden çok bloğa yayılması için: gerçek modüller de 4096 bayttan büyüktür
            byte[] dolgu = new byte[9000];
            var ver = new MemoryStream();
            foreach (var (s, c) in ister)
            {
                byte[] g = new byte[64];
                U32(g, 0, c);
                Encoding.ASCII.GetBytes(s).CopyTo(g, 8);
                ver.Write(g);
            }
            var crc = new MemoryStream();
            var sym = new MemoryStream();
            var str = new MemoryStream();
            str.WriteByte(0);
            foreach (var x in sunar)
            {
                int k = x.IndexOf('=');
                if (k < 0) continue;
                byte[] g = new byte[24];
                U32(g, 0, (uint)str.Length); g[6] = 5; U32(g, 8, (uint)crc.Length);   // 5: __kcrctab bölümü
                sym.Write(g);
                str.Write(Encoding.ASCII.GetBytes("__crc_" + x.Substring(0, k) + "\0"));
                crc.Write(BitConverter.GetBytes(uint.Parse(x.Substring(k + 1))));
            }
            var bolum = new (string Ad, byte[] Veri)[]
            {
                ("", Array.Empty<byte>()),
                (".modinfo", Encoding.ASCII.GetBytes("name=" + ad + "\0vermagic=" + surum + " SMP preempt mod_unload modversions aarch64\0")),
                ("__ksymtab_strings", Encoding.ASCII.GetBytes(string.Concat(System.Linq.Enumerable.Select(sunar, x => x.Split('=')[0] + "\0")))),
                ("__versions", ver.ToArray()),
                (".shstrtab", Encoding.ASCII.GetBytes("\0.modinfo\0__ksymtab_strings\0__versions\0.shstrtab\0__kcrctab\0.symtab\0.strtab\0")),
                ("__kcrctab", crc.ToArray()),
                (".symtab", sym.ToArray()),
                (".strtab", str.ToArray())
            };
            var m = new MemoryStream();
            m.Write(new byte[64]);
            m.Write(dolgu);
            var yer = new long[bolum.Length];
            for (int i = 1; i < bolum.Length; i++) { yer[i] = m.Length; m.Write(bolum[i].Veri); while (m.Length % 8 != 0) m.WriteByte(0); }
            long so = m.Length;
            string adlar = Encoding.ASCII.GetString(bolum[4].Veri);
            for (int i = 0; i < bolum.Length; i++)
            {
                byte[] h = new byte[64];
                if (i > 0)
                {
                    U32(h, 0, (uint)adlar.IndexOf("\0" + bolum[i].Ad + "\0", StringComparison.Ordinal) + 1);
                    U32(h, 4, 1);
                    BitConverter.GetBytes(yer[i]).CopyTo(h, 24);
                    BitConverter.GetBytes((long)bolum[i].Veri.Length).CopyTo(h, 32);
                }
                m.Write(h);
            }
            byte[] d = m.ToArray();
            new byte[] { 0x7F, (byte)'E', (byte)'L', (byte)'F', 2, 1, 1 }.CopyTo(d, 0);
            BitConverter.GetBytes(so).CopyTo(d, 40);
            d[58] = 64; d[60] = (byte)bolum.Length; d[62] = 4;
            return d;
        }

        /// <summary>Başlık v4: platform parçası (recovery ile), dlkm parçası ve istenirse ayrı recovery parçası.</summary>
        public static byte[] VendorBootV4(string cihaz, string android, string yama, (string Ad, byte[] Ko)[] moduller, bool recoveryParcasi = false, string ek = "", Func<byte[], byte[]> modulPaketi = null, int bootconfig = 0)
        {
            byte[] Paket(params (string, byte[])[] l) => Gzip(CpioHam(l));
            byte[] ModulPaketi((string, byte[])[] l) => (modulPaketi ?? Gzip)(CpioHam(l));
            var prop = ("prop.default", Encoding.ASCII.GetBytes($"ro.product.system.device=generic\nro.build.version.release={android}\nro.build.version.security_patch={yama}\nro.product.vendor.device={cihaz}\n{ek}"));
            var p = new List<(byte[] Veri, uint Tur)>();
            p.Add((recoveryParcasi ? Paket(("init", new byte[4])) : Paket(prop), 1));
            p.Add((ModulPaketi(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(moduller, x => ("lib/modules/" + x.Ad, x.Ko)))), 3));
            if (recoveryParcasi) p.Add((Paket(prop), 2));
            int ram = 0;
            foreach (var x in p) ram += x.Veri.Length;
            const int S = 2048;
            int bas = Yuvarla(2128, S), tablo = bas + Yuvarla(ram, S) + S;
            byte[] d = new byte[tablo + S + Yuvarla(bootconfig, S)];
            U32(d, 2124, (uint)bootconfig);
            Dolu(d, tablo + S, bootconfig);
            Dolu(d, tablo - S, 16);   // DTB
            Encoding.ASCII.GetBytes("VNDRBOOT").CopyTo(d, 0);
            U32(d, 8, 4); U32(d, 12, S); U32(d, 24, (uint)ram); U32(d, 2096, 2128); U32(d, 2100, 16);
            U32(d, 2112, (uint)p.Count * 108); U32(d, 2116, (uint)p.Count); U32(d, 2120, 108);
            int of = 0;
            for (int i = 0; i < p.Count; i++)
            {
                p[i].Veri.CopyTo(d, bas + of);
                U32(d, tablo + i * 108, (uint)p[i].Veri.Length); U32(d, tablo + i * 108 + 4, (uint)of); U32(d, tablo + i * 108 + 8, p[i].Tur);
                of += p[i].Veri.Length;
            }
            return d;
        }

        /// <summary>
        /// Küçük bir ext4 imajı: kökte modul0.ko, modul1.ko ... Her dosya iki parçaya bölünüp ters sırada yazılır, çünkü gerçek
        /// vendor_dlkm imajlarında parçalı dosyalar vardır.
        /// </summary>
        public static byte[] Dlkm(params byte[][] moduller)
        {
            const int B = 4096, INODE = 256;
            int blok = 4;   // 0 üst blok, 1 grup tanımı, 2 inode tablosu, 3 kök dizin
            int toplam = blok;
            foreach (var m in moduller) toplam += Math.Max(2, Yuvarla(m.Length, B) / B);
            byte[] d = new byte[toplam * B];
            void U16(int o, int v) => BitConverter.GetBytes((ushort)v).CopyTo(d, o);
            U32(d, 1024 + 20, 0); U32(d, 1024 + 24, 2); U32(d, 1024 + 40, 16);
            U16(1024 + 56, 0xEF53); U16(1024 + 88, INODE); U32(d, 1024 + 96, 0x40);
            U32(d, B + 8, 2);
            void Inode(int no, int kip, int boyut, params (int Mantiksal, int Uzunluk, int Fiziksel)[] ext)
            {
                int i = 2 * B + (no - 1) * INODE;
                U16(i, kip); U32(d, i + 4, (uint)boyut); U32(d, i + 32, 0x80000);
                U16(i + 40, 0xF30A); U16(i + 42, ext.Length); U16(i + 44, 4);
                for (int k = 0; k < ext.Length; k++)
                {
                    int e = i + 52 + k * 12;
                    U32(d, e, (uint)ext[k].Mantiksal); U16(e + 4, ext[k].Uzunluk); U32(d, e + 8, (uint)ext[k].Fiziksel);
                }
            }
            Inode(2, 0x41ED, B, (0, 1, 3));
            int p = 3 * B;
            for (int m = 0; m < moduller.Length; m++)
            {
                byte[] v = moduller[m];
                int n = Math.Max(2, Yuvarla(v.Length, B) / B);
                // ilk blok en sona, kalanı başa
                Inode(11 + m, 0x81A4, v.Length, (0, 1, blok + n - 1), (1, n - 1, blok));
                Buffer.BlockCopy(v, 0, d, (blok + n - 1) * B, Math.Min(B, v.Length));
                if (v.Length > B) Buffer.BlockCopy(v, B, d, blok * B, v.Length - B);
                blok += n;
                string ad = "modul" + m + ".ko";
                U32(d, p, (uint)(11 + m)); U16(p + 4, m == moduller.Length - 1 ? 4 * B - p : 24); d[p + 6] = (byte)ad.Length; d[p + 7] = 1;
                Encoding.ASCII.GetBytes(ad).CopyTo(d, p + 8);
                p += 24;
            }
            return d;
        }

        public static byte[] Zip(params (string Ad, byte[] Icerik)[] dosyalar)
        {
            var m = new MemoryStream();
            using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
                foreach (var (ad, ic) in dosyalar)
                {
                    var g = z.CreateEntry(ad, CompressionLevel.NoCompression);
                    g.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);   // her üretimde aynı dosya çıksın
                    using var s = g.Open();
                    s.Write(ic);
                }
            return m.ToArray();
        }

        public static byte[] Metadata(string cihaz, string yama, int sdk = 0) =>
            Encoding.ASCII.GetBytes($"ota-type=AB\npost-security-patch-level={yama}\npre-device={cihaz}\n" + (sdk > 0 ? $"post-sdk-level={sdk}\n" : ""));

        // ------------------------------------------------------------------ payload.bin

        static void Var(Stream s, ulong v) { while (v >= 0x80) { s.WriteByte((byte)(v | 0x80)); v >>= 7; } s.WriteByte((byte)v); }
        static void AlanV(Stream s, int no, ulong v) { Var(s, (ulong)no << 3); Var(s, v); }
        static void AlanB(Stream s, int no, byte[] b) { Var(s, (ulong)no << 3 | 2); Var(s, (ulong)b.Length); s.Write(b); }

        /// <summary>Her bölüm tek işlemle yazılır. Tur: 0 ham, 1 bzip2, 8 xz; başka değer artımlı paket demektir.</summary>
        public static byte[] Payload(params (string Ad, byte[] Imaj, int Tur, byte[] Veri)[] bolumler)
        {
            var man = new MemoryStream();
            var veri = new MemoryStream();
            AlanV(man, 3, 4096);
            foreach (var (ad, imaj, tur, v) in bolumler)
            {
                var p = new MemoryStream();
                AlanB(p, 1, Encoding.UTF8.GetBytes(ad));
                var bilgi = new MemoryStream();
                AlanV(bilgi, 1, (ulong)imaj.Length); AlanB(bilgi, 2, SHA256.HashData(imaj));
                AlanB(p, 7, bilgi.ToArray());
                var aralik = new MemoryStream();
                AlanV(aralik, 1, 0); AlanV(aralik, 2, (ulong)(imaj.Length + 4095) / 4096);
                var op = new MemoryStream();
                AlanV(op, 1, (ulong)tur); AlanV(op, 2, (ulong)veri.Length); AlanV(op, 3, (ulong)v.Length); AlanB(op, 6, aralik.ToArray());
                AlanB(p, 8, op.ToArray());
                AlanB(man, 13, p.ToArray());
                veri.Write(v);
            }
            var o = new MemoryStream();
            o.Write(Encoding.ASCII.GetBytes("CrAU"));
            void BE(ulong x, int n) { for (int i = n - 1; i >= 0; i--) o.WriteByte((byte)(x >> (8 * i))); }
            BE(2, 8); BE((ulong)man.Length, 8); BE(0, 4);
            o.Write(man.ToArray());
            o.Write(veri.ToArray());
            return o.ToArray();
        }
    }
}
