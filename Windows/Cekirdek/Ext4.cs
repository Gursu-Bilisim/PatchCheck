using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PatchCheck.Cekirdek
{
    /// <summary>
    /// Ext4 imajından dosya okur (vendor_dlkm için). Yalnız okuma: extent'li dosyalar ve doğrusal dizin girdileri.
    /// Modüller imajda parçalı durabildiği için ELF imzası aramak yetmez; Pixel 6 paketinde 323 modülün 15'i öyle kaçtı.
    /// </summary>
    public sealed class Ext4
    {
        readonly byte[] d;
        readonly long blok, inodeGrup;
        readonly int inodeBoyu, tanimBoyu;
        readonly long tanimlar;
        readonly bool bit64;

        Ext4(byte[] d)
        {
            this.d = d;
            blok = 1024L << (int)U32(1024 + 24);
            inodeGrup = U32(1024 + 40);
            inodeBoyu = U16(1024 + 88);
            bit64 = (U32(1024 + 96) & 0x80) != 0;
            tanimBoyu = bit64 ? U16(1024 + 254) : 32;
            tanimlar = (U32(1024 + 20) + 1) * blok;
            if (blok > 65536 || inodeGrup == 0 || inodeBoyu < 128 || tanimBoyu < 32) throw new InvalidDataException("ext4");
        }

        /// <summary>İmaj ext4 değilse null (örneğin erofs).</summary>
        public static Ext4 Ac(byte[] d) => d.Length > 2048 && d[1080] == 0x53 && d[1081] == 0xEF ? new Ext4(d) : null;

        uint U32(long o) => o >= 0 && o + 4 <= d.Length ? BitConverter.ToUInt32(d, (int)o) : throw new InvalidDataException("ext4");
        int U16(long o) => o >= 0 && o + 2 <= d.Length ? BitConverter.ToUInt16(d, (int)o) : throw new InvalidDataException("ext4");

        long Inode(uint no)
        {
            long t = tanimlar + (no - 1) / inodeGrup * tanimBoyu;
            long tablo = U32(t + 8) | (bit64 && tanimBoyu >= 64 ? (long)U32(t + 40) << 32 : 0);
            return tablo * blok + (no - 1) % inodeGrup * inodeBoyu;
        }

        byte[] Icerik(uint no)
        {
            long i = Inode(no);
            long boyut = U32(i + 4) | (long)U32(i + 108) << 32;
            uint bayrak = U32(i + 32);
            if (boyut > d.Length) throw new InvalidDataException("ext4");
            byte[] o = new byte[boyut];
            if (boyut == 0) return o;
            if ((bayrak & 0x80000) == 0) throw new InvalidDataException("ext4: inode without extents");
            Extentler(i + 40, o, 0);
            return o;
        }

        void Extentler(long h, byte[] o, int derinlik)
        {
            if (U16(h) != 0xF30A || derinlik > 5) throw new InvalidDataException("ext4: extent");
            int n = U16(h + 2), kat = U16(h + 6);
            for (int k = 0; k < n; k++)
            {
                long e = h + 12 + k * 12;
                if (kat > 0) { Extentler((U32(e + 4) | (long)U16(e + 8) << 32) * blok, o, derinlik + 1); continue; }
                long uz = U16(e + 4);
                if (uz > 32768) continue;   // ayrılmış ama yazılmamış: sıfır
                long hedef = U32(e) * blok, kaynak = (U32(e + 8) | (long)U16(e + 6) << 32) * blok;
                long b = Math.Min(uz * blok, o.Length - hedef);
                if (b <= 0) continue;
                if (kaynak + b > d.Length) throw new InvalidDataException("ext4: extent");
                Buffer.BlockCopy(d, (int)kaynak, o, (int)hedef, (int)b);
            }
        }

        /// <summary>Adı verilen ekle biten bütün normal dosyalar.</summary>
        public IEnumerable<(string Ad, byte[] Icerik)> Dosyalar(string ek)
        {
            var sira = new Stack<uint>();
            var gorulen = new HashSet<uint>();
            sira.Push(2);
            while (sira.Count > 0)
            {
                uint no = sira.Pop();
                if (!gorulen.Add(no)) continue;
                byte[] z = Icerik(no);
                for (int p = 0; p + 8 <= z.Length;)
                {
                    uint c = BitConverter.ToUInt32(z, p);
                    int uz = BitConverter.ToUInt16(z, p + 4), ad = z[p + 6];
                    if (uz < 8 || p + uz > z.Length || 8 + ad > uz) throw new InvalidDataException("ext4: directory");
                    if (c != 0 && ad > 0)
                    {
                        string s = Encoding.UTF8.GetString(z, p + 8, ad);
                        int tur = U16(Inode(c)) & 0xF000;
                        if (tur == 0x4000 && s != "." && s != "..") sira.Push(c);
                        else if (tur == 0x8000 && s.EndsWith(ek, StringComparison.OrdinalIgnoreCase)) yield return (s, Icerik(c));
                    }
                    p += uz;
                }
            }
        }
    }
}
