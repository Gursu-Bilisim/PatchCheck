using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PatchCheck.Cekirdek
{
    /// <summary>Bir çekirdek modülünün (.ko) yüklenip yüklenmeyeceğini belirleyen bilgileri.</summary>
    public sealed class Modul
    {
        public string Ad;
        public string Ozet;
        /// <summary>vermagic'teki çekirdek sürümü. GKI'da çekirdeğinkiyle birebir aynı olması gerekmez.</summary>
        public string Surum;
        /// <summary>Kullandığı semboller ve beklediği CRC (__versions). Çekirdek CRC tutmazsa modülü yüklemez.</summary>
        public Dictionary<string, uint> Istekler = new Dictionary<string, uint>();
        /// <summary>Öteki modüllere sunduğu semboller ve CRC'leri (__crc_ sembolleri). CRC okunamadıysa null.</summary>
        public Dictionary<string, uint?> Sunulan = new Dictionary<string, uint?>();
        /// <summary>false: ELF okunamadı ya da sembol sürümü yok; karşılaştırmada kullanılamaz.</summary>
        public bool Okundu;
    }

    /// <summary>İki imajın modüllerinin karşılaştırması.</summary>
    public sealed class ModulSonucu
    {
        public int Toplam, Ayni;
        public bool HepsiAyni;
        /// <summary>Yüklenmeyecek modüller ve ilk uyuşmayan sembolleri.</summary>
        public List<string> Uyusmayan = new List<string>();
        /// <summary>vendor_dlkm okunamadı ya da bazı sembollerin doğru CRC'si bilinmiyor: çelişki yok demek yetmez.</summary>
        public bool Eksik;
    }

    /// <summary>
    /// Başlık v4 (GKI) için modül karşılaştırması. Orada vermagic yanıltır: Pixel 6'nın LineageOS 24.0 paketinde
    /// ROM'un kendi vendor_boot'undaki 204 modülde üç ayrı sürüm yazar ve yalnız biri çekirdeğinkiyle aynıdır.
    /// Belirleyici olan sembol CRC'leridir.
    /// </summary>
    public static class ModulKarsilastirici
    {
        static readonly Regex KmiDeseni = new Regex(@"^(\d+)\.(\d+)\.\d+-(android\d+)-(\d+)", RegexOptions.CultureInvariant);

        /// <summary>"6.1.162-android14-11-g..." içinden "6.1-android14-11"; GKI çekirdeği değilse null.</summary>
        public static string Kmi(string surum)
        {
            var m = surum == null ? Match.Empty : KmiDeseni.Match(surum);
            return m.Success ? $"{m.Groups[1]}.{m.Groups[2]}-{m.Groups[3]}-{m.Groups[4]}" : null;
        }

        /// <summary>
        /// Recovery imajı yazılınca telefonda bulunacak modül takımını denetler: recovery'nin vendor_boot modülleri ile
        /// ROM'un vendor_dlkm modülleri. ROM'un vendor_boot modülleri çekirdek sembollerinin doğru CRC'sini gösterir.
        /// </summary>
        public static ModulSonucu Karsilastir(List<Modul> recovery, List<Modul> romVendorBoot, List<Modul> romDlkm)
        {
            var s = new ModulSonucu { Toplam = recovery.Count };
            var romAd = romVendorBoot.GroupBy(m => m.Ad).ToDictionary(g => g.Key, g => g.First().Ozet);
            s.Ayni = recovery.Count(m => romAd.TryGetValue(m.Ad, out var o) && o == m.Ozet);
            s.HepsiAyni = s.Ayni == recovery.Count && recovery.Count == romVendorBoot.Count;
            if (s.HepsiAyni) return s;

            // vendor_dlkm'de de duran vendor_boot modülleri erken aşamada zaten yüklenmiştir
            var recAd = new HashSet<string>(recovery.Select(m => m.Ad));
            var dlkm = (romDlkm ?? new List<Modul>()).Where(m => !recAd.Contains(m.Ad)).ToList();
            s.Eksik = romDlkm == null || recovery.Concat(romVendorBoot).Concat(dlkm).Any(m => !m.Okundu);

            // Yeni takımda sembolleri sunanlar: recovery'nin modülleri, sonra ROM'un vendor_dlkm'i. Kalanını çekirdek sunar
            // ya da artık kimse sunmaz (yalnız ROM'un vendor_boot'unda vardı).
            var sunan = new Dictionary<string, uint?>();
            foreach (var m in recovery.Concat(dlkm)) foreach (var x in m.Sunulan) sunan.TryAdd(x.Key, x.Value);
            var romVbSunar = new HashSet<string>(romVendorBoot.SelectMany(m => m.Sunulan.Keys));
            // Çekirdeğin sembolleri: doğru CRC, ROM'un kendi modüllerinin beklediği değerdir
            var cekirdek = new Dictionary<string, uint>();
            foreach (var m in romVendorBoot.Concat(dlkm)) foreach (var i in m.Istekler) cekirdek.TryAdd(i.Key, i.Value);

            foreach (var m in recovery.Concat(dlkm))
            {
                bool uymaz = false;
                foreach (var i in m.Istekler)
                {
                    uint? dogru;
                    if (sunan.TryGetValue(i.Key, out var c)) dogru = c;
                    else if (romVbSunar.Contains(i.Key)) { uymaz = true; break; }
                    else dogru = cekirdek.TryGetValue(i.Key, out uint k) ? k : (uint?)null;
                    if (dogru == null) s.Eksik = true;
                    else if (dogru != i.Value) { uymaz = true; break; }
                }
                if (uymaz) s.Uyusmayan.Add(m.Ad);
            }
            return s;
        }

        // ------------------------------------------------------------------ ELF

        /// <summary>data[bas..bas+boyut) aralığındaki 64 bit ELF modülünü okur.</summary>
        public static Modul Oku(string ad, byte[] d, int bas, int boyut)
        {
            var m = new Modul { Ad = ad };
            var v = new ReadOnlySpan<byte>(d, bas, boyut);
            m.Ozet = Convert.ToHexString(SHA256.HashData(v));
            var bolumler = Bolumler(v);
            if (bolumler == null) return m;
            if (bolumler.TryGetValue(".modinfo", out var mi))
            {
                string t = Encoding.ASCII.GetString(v.Slice(mi.Bas, mi.Boyut));
                foreach (var s in t.Split('\0'))
                {
                    if (m.Surum == null && s.StartsWith("vermagic=", StringComparison.Ordinal)) m.Surum = s.Substring(9).Split(' ')[0];
                }
            }
            if (bolumler.TryGetValue("__ksymtab_strings", out var ks))
                foreach (var x in Encoding.ASCII.GetString(v.Slice(ks.Bas, ks.Boyut)).Split('\0')) if (x.Length > 0) m.Sunulan[x] = null;
            CrcleriOku(v, bolumler, m);
            if (bolumler.TryGetValue("__versions", out var ve) && ve.Boyut > 0 && ve.Boyut % 64 == 0)
            {
                m.Okundu = true;
                for (int i = ve.Bas; i < ve.Bas + ve.Boyut; i += 64)
                {
                    var adi = v.Slice(i + 8, 56);
                    int z = adi.IndexOf((byte)0);
                    if (z > 0) adi = adi.Slice(0, z);
                    foreach (byte b in adi) if (b < 0x21 || b > 0x7E) { m.Okundu = false; break; }
                    if (!m.Okundu) { m.Istekler.Clear(); break; }
                    m.Istekler[Encoding.ASCII.GetString(adi)] = BitConverter.ToUInt32(v.Slice(i, 4));
                }
            }
            return m;
        }

        /// <summary>
        /// Sunulan sembollerin CRC'leri: "__crc_ad" sembolü ya değerin kendisidir (SHN_ABS) ya da __kcrctab bölümündeki yerini
        /// gösterir. Pixel 6'nın iki ROM'unda 2141 sembolün hepsi, onları kullanan modüllerin beklediği değerle aynı çıktı.
        /// </summary>
        static void CrcleriOku(ReadOnlySpan<byte> v, Dictionary<string, (int Bas, int Boyut)> b, Modul m)
        {
            if (m.Sunulan.Count == 0 || !b.TryGetValue(".symtab", out var st) || !b.TryGetValue(".strtab", out var ad)) return;
            long so = BitConverter.ToInt64(v.Slice(40, 8));
            int n = BitConverter.ToUInt16(v.Slice(60, 2));
            var adlar = v.Slice(ad.Bas, ad.Boyut);
            for (int i = st.Bas; i + 24 <= st.Bas + st.Boyut; i += 24)
            {
                uint a = BitConverter.ToUInt32(v.Slice(i, 4));
                if (a >= adlar.Length || !adlar.Slice((int)a).StartsWith("__crc_"u8)) continue;
                var s = adlar.Slice((int)a + 6);
                int z = s.IndexOf((byte)0);
                string x = z > 0 ? Encoding.ASCII.GetString(s.Slice(0, z)) : "";
                if (!m.Sunulan.ContainsKey(x)) continue;
                int bolum = BitConverter.ToUInt16(v.Slice(i + 6, 2));
                long deger = BitConverter.ToInt64(v.Slice(i + 8, 8));
                if (bolum == 0xFFF1) m.Sunulan[x] = (uint)deger;
                else if (bolum > 0 && bolum < n)
                {
                    long yer = BitConverter.ToInt64(v.Slice((int)(so + bolum * 64L + 24), 8)) + deger;
                    if (yer >= 0 && yer + 4 <= v.Length) m.Sunulan[x] = BitConverter.ToUInt32(v.Slice((int)yer, 4));
                }
            }
        }

        static Dictionary<string, (int Bas, int Boyut)> Bolumler(ReadOnlySpan<byte> v)
        {
            if (v.Length < 64 || v[0] != 0x7F || v[1] != 'E' || v[2] != 'L' || v[3] != 'F' || v[4] != 2) return null;
            long so = BitConverter.ToInt64(v.Slice(40, 8));
            int es = BitConverter.ToUInt16(v.Slice(58, 2)), n = BitConverter.ToUInt16(v.Slice(60, 2)), si = BitConverter.ToUInt16(v.Slice(62, 2));
            if (es != 64 || si >= n || so <= 0 || so + (long)n * es > v.Length) return null;
            var ham = new (uint Ad, uint Tur, long Bas, long Boyut)[n];
            for (int i = 0; i < n; i++)
            {
                var h = v.Slice((int)so + i * es, es);
                ham[i] = (BitConverter.ToUInt32(h.Slice(0, 4)), BitConverter.ToUInt32(h.Slice(4, 4)), BitConverter.ToInt64(h.Slice(24, 8)), BitConverter.ToInt64(h.Slice(32, 8)));
                if (ham[i].Tur == 8 || ham[i].Tur == 0) continue;   // NOBITS ve NULL dosyada yer tutmaz
                if (ham[i].Bas < 0 || ham[i].Boyut < 0 || ham[i].Bas + ham[i].Boyut > v.Length) return null;
            }
            var r = new Dictionary<string, (int, int)>();
            var st = v.Slice((int)ham[si].Bas, (int)ham[si].Boyut);
            foreach (var h in ham)
            {
                if (h.Ad >= st.Length || h.Tur == 8) continue;
                var a = st.Slice((int)h.Ad);
                int z = a.IndexOf((byte)0);
                if (z > 0) r[Encoding.ASCII.GetString(a.Slice(0, z))] = ((int)h.Bas, (int)h.Boyut);
            }
            return r;
        }

        /// <summary>Modül adı, dosya adından: çekirdek '-' ile '_' arasında ayrım yapmaz.</summary>
        public static string AdiDuzelt(string yol) => yol.Substring(yol.LastIndexOf('/') + 1).Replace('-', '_');

        /// <summary>
        /// vendor_dlkm imajındaki bütün modüller. İmaj ext4 değilse (erofs) ya da bozuksa null döner; karşılaştırma o
        /// zaman eksik sayılır.
        /// </summary>
        public static List<Modul> ImajdanOku(byte[] d)
        {
            try
            {
                var fs = Ext4.Ac(d);
                if (fs == null) return null;
                var l = new List<Modul>();
                foreach (var (ad, icerik) in fs.Dosyalar(".ko")) l.Add(Oku(AdiDuzelt(ad), icerik, 0, icerik.Length));
                return l;
            }
            catch (Exception e) when (e is System.IO.InvalidDataException || e is ArgumentException || e is OverflowException) { return null; }
        }
    }
}
