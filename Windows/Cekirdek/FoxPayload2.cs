// patch-check.ps1 betiğindeki "FoxPayload2" bloğu, olduğu gibi. Burada düzeltme yapmayın: önce betikte
// düzeltip ölçün, sonra bloğu yeniden buraya alın. Betik SHA-256:
// c41cffcb2161f5009040436a1a84426673b79aeb4953e8739a7ad58286a5ccf7

using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

// Reader for A/B payload.bin (update_engine format): partition names from the manifest, and
// whole partition images, without an external payload tool. The stream is only read forward,
// so payload.bin can be read inside the OTA zip and needs no temporary space.
// Handles full packages: REPLACE (0), REPLACE_BZ (1), ZERO (6), DISCARD (7), REPLACE_XZ (8).
// C# 5 compatible (Windows PowerShell 5.1 Add-Type).
public sealed class FoxPartition {
  public string Name; public long Size; public byte[] Hash; public byte[] Data;
  internal List<FoxOp> Ops = new List<FoxOp>();
}
public sealed class FoxOp {
  internal FoxPartition Part; internal int Type; internal long Off, Len; internal List<long> Ext = new List<long>();
}
public static class FoxPayload2 {
  static byte[] ReadN(Stream s, long n) {
    byte[] b = new byte[n]; long r = 0;
    while (r < n) { int k = s.Read(b, (int)r, (int)Math.Min(n - r, 1 << 20)); if (k <= 0) throw new EndOfStreamException("payload.bin is incomplete"); r += k; }
    return b;
  }
  static ulong BE(byte[] b, int o, int n) { ulong v = 0; for (int i = 0; i < n; i++) v = (v << 8) | b[o + i]; return v; }
  static ulong Var(byte[] b, ref int p) {
    ulong v = 0; int sh = 0;
    while (true) { byte x = b[p++]; v |= (ulong)(x & 0x7F) << sh; if ((x & 0x80) == 0) return v; sh += 7; }
  }
  // Next protobuf field in m[p..end): field number, varint value, or start/length of the bytes.
  static bool Field(byte[] m, ref int p, int end, out int field, out ulong val, out int st, out int len) {
    field = 0; val = 0; st = 0; len = 0;
    if (p >= end) return false;
    ulong key = Var(m, ref p); field = (int)(key >> 3);
    switch ((int)(key & 7)) {
      case 0: val = Var(m, ref p); break;
      case 1: p += 8; break;
      case 5: p += 4; break;
      case 2: len = (int)Var(m, ref p); st = p; p += len; break;
      default: throw new InvalidDataException("payload manifest: wire type " + (key & 7));
    }
    return true;
  }
  static List<FoxPartition> Manifest(Stream s, out long blockSize) {
    byte[] h = ReadN(s, 20);
    if (Encoding.ASCII.GetString(h, 0, 4) != "CrAU") throw new InvalidDataException("not a payload.bin");
    ulong ver = BE(h, 4, 8), msize = BE(h, 12, 8);
    if (msize == 0 || msize > (64UL << 20)) throw new InvalidDataException("payload manifest size " + msize);
    long sig = ver >= 2 ? (long)BE(ReadN(s, 4), 0, 4) : 0;
    byte[] m = ReadN(s, (long)msize);
    ReadN(s, sig);
    blockSize = 4096;
    List<FoxPartition> parts = new List<FoxPartition>();
    int p = 0, f, st, len; ulong v;
    while (Field(m, ref p, m.Length, out f, out v, out st, out len)) {
      if (f == 3) blockSize = (long)v;
      if (f != 13) continue;
      FoxPartition part = new FoxPartition();
      int q = st, qe = st + len, f2, s2, l2; ulong v2;
      while (Field(m, ref q, qe, out f2, out v2, out s2, out l2)) {
        int r = s2, re = s2 + l2, f3, s3, l3; ulong v3;
        if (f2 == 1) part.Name = Encoding.UTF8.GetString(m, s2, l2);
        else if (f2 == 7) {
          while (Field(m, ref r, re, out f3, out v3, out s3, out l3)) {
            if (f3 == 1) part.Size = (long)v3;
            else if (f3 == 2) { part.Hash = new byte[l3]; Array.Copy(m, s3, part.Hash, 0, l3); }
          }
        }
        else if (f2 == 8) {
          FoxOp op = new FoxOp(); op.Part = part;
          while (Field(m, ref r, re, out f3, out v3, out s3, out l3)) {
            if (f3 == 1) op.Type = (int)v3;
            else if (f3 == 2) op.Off = (long)v3;
            else if (f3 == 3) op.Len = (long)v3;
            else if (f3 == 6) {
              int e = s3, ee = s3 + l3, f4, s4, l4; ulong v4; long eb = 0, en = 0;
              while (Field(m, ref e, ee, out f4, out v4, out s4, out l4)) { if (f4 == 1) eb = (long)v4; else if (f4 == 2) en = (long)v4; }
              op.Ext.Add(eb); op.Ext.Add(en);
            }
          }
          part.Ops.Add(op);
        }
      }
      parts.Add(part);
    }
    return parts;
  }

  public static string[] Partitions(Stream s) {
    long bs; List<string> n = new List<string>();
    foreach (FoxPartition p in Manifest(s, out bs)) n.Add(p.Name);
    return n.ToArray();
  }

  // All partitions of the package; Data is filled for the wanted names. Every image is
  // checked against the SHA-256 in the manifest.
  public static FoxPartition[] Extract(Stream s, string[] want) {
    long bs; List<FoxPartition> parts = Manifest(s, out bs);
    List<FoxOp> ops = new List<FoxOp>();
    foreach (FoxPartition p in parts) {
      if (Array.IndexOf(want, p.Name) < 0) continue;
      if (p.Size <= 0 || p.Size > (1L << 30)) throw new InvalidDataException(p.Name + ": size " + p.Size);
      p.Data = new byte[p.Size];
      foreach (FoxOp o in p.Ops) {
        if (o.Type == 6 || o.Type == 7) continue;
        if (o.Type != 0 && o.Type != 1 && o.Type != 8)
          throw new InvalidDataException("this is an incremental package (operation type " + o.Type + " in " + p.Name + "); it holds only the differences to another build. Use the full package");
        ops.Add(o);
      }
    }
    ops.Sort(delegate(FoxOp a, FoxOp b) { return a.Off.CompareTo(b.Off); });
    long pos = 0; byte[] skip = new byte[1 << 20];
    foreach (FoxOp o in ops) {
      if (o.Off < pos) throw new InvalidDataException("payload data is not in order");
      while (pos < o.Off) { int k = s.Read(skip, 0, (int)Math.Min(skip.Length, o.Off - pos)); if (k <= 0) throw new EndOfStreamException("payload.bin is incomplete"); pos += k; }
      byte[] d = ReadN(s, o.Len); pos += o.Len;
      long total = 0; for (int i = 1; i < o.Ext.Count; i += 2) total += o.Ext[i] * bs;
      byte[] raw = o.Type == 0 ? d : (o.Type == 1 ? FoxBz2.Decode(d, (int)total) : FoxXz.Decode(d, (int)total));
      long from = 0;
      for (int i = 0; i < o.Ext.Count; i += 2) {
        long to = o.Ext[i] * bs, n = Math.Min(o.Ext[i + 1] * bs, raw.Length - from);
        if (n > 0) Array.Copy(raw, from, o.Part.Data, to, Math.Min(n, o.Part.Data.Length - to));
        from += o.Ext[i + 1] * bs;
      }
    }
    using (SHA256 sha = SHA256.Create())
      foreach (FoxPartition p in parts) {
        if (p.Data == null || p.Hash == null) continue;
        byte[] h = sha.ComputeHash(p.Data);
        for (int i = 0; i < h.Length; i++) if (h[i] != p.Hash[i]) throw new InvalidDataException(p.Name + ": SHA-256 differs from the manifest, the package is damaged");
      }
    return parts.ToArray();
  }
}

// .xz container with one LZMA2 filter, as update_engine writes it.
static class FoxXz {
  public static byte[] Decode(byte[] s, int size) {
    if (s.Length < 24 || s[0] != 0xFD || s[1] != 0x37 || s[2] != 0x7A) throw new InvalidDataException("xz: bad header");
    int check = s[7] & 15;
    int checkLen = check == 0 ? 0 : (check <= 3 ? 4 : (check <= 6 ? 8 : (check <= 9 ? 16 : (check <= 12 ? 32 : 64))));
    byte[] o = new byte[size]; int op = 0, p = 12;
    while (s[p] != 0) {
      int start = p, hs = (s[p] + 1) * 4, q = p + 2, fl = s[p + 1];
      if ((fl & 3) != 0) throw new InvalidDataException("xz: more than one filter");
      if ((fl & 0x40) != 0) while ((s[q++] & 0x80) != 0) { }
      if ((fl & 0x80) != 0) while ((s[q++] & 0x80) != 0) { }
      if (s[q] != 0x21) throw new InvalidDataException("xz: filter " + s[q]);
      p = start + hs;
      Lzma2 z = new Lzma2(s, p, o, op);
      z.Run(); p = z.ip; op = z.op;
      while (((p - start) & 3) != 0) p++;
      p += checkLen;
    }
    return o;
  }
  sealed class Lzma2 {
    byte[] s, o; public int ip, op; int dict; uint range, code;
    int lc, lp, pb, state; uint rep0, rep1, rep2, rep3;
    ushort[] lit, isMatch, isRep, g0, g1, g2, r0l, posSlot, posDec, align, lenD, repD;
    public Lzma2(byte[] src, int i, byte[] dst, int d) { s = src; ip = i; o = dst; op = d; dict = d; }
    static ushort[] P(int n) { ushort[] p = new ushort[n]; for (int i = 0; i < n; i++) p[i] = 1024; return p; }
    void Reset() {
      lit = P(0x300 << (lc + lp)); isMatch = P(192); isRep = P(12); g0 = P(12); g1 = P(12); g2 = P(12); r0l = P(192);
      posSlot = P(256); posDec = P(115); align = P(16); lenD = P(514); repD = P(514);
      state = 0; rep0 = rep1 = rep2 = rep3 = 0;
    }
    public void Run() {
      while (true) {
        int c = s[ip++];
        if (c == 0) return;
        if (c == 1) dict = op;
        if (c < 0x80) {
          if (c > 2) throw new InvalidDataException("xz: bad chunk");
          int n = ((s[ip] << 8) | s[ip + 1]) + 1; ip += 2;
          Array.Copy(s, ip, o, op, n); ip += n; op += n;
          continue;
        }
        int un = (((c & 31) << 16) | (s[ip] << 8) | s[ip + 1]) + 1;
        int pn = ((s[ip + 2] << 8) | s[ip + 3]) + 1; ip += 4;
        int mode = (c >> 5) & 3;
        if (mode == 3) dict = op;
        if (mode >= 2) { int d = s[ip++]; lc = d % 9; d /= 9; lp = d % 5; pb = d / 5; }
        if (mode >= 1) Reset();
        int next = ip + pn;
        Chunk(op + un);
        ip = next;
      }
    }
    void Norm() { if (range < (1u << 24)) { range <<= 8; code = (code << 8) | s[ip++]; } }
    int Bit(ushort[] p, int i) {
      Norm();
      uint v = p[i], b = (range >> 11) * v;
      if (code < b) { range = b; p[i] = (ushort)(v + ((2048 - v) >> 5)); return 0; }
      range -= b; code -= b; p[i] = (ushort)(v - (v >> 5)); return 1;
    }
    int Tree(ushort[] p, int b, int n) { int m = 1; for (int i = 0; i < n; i++) m = (m << 1) + Bit(p, b + m); return m - (1 << n); }
    int Rev(ushort[] p, int b, int n) { int m = 1, r = 0; for (int i = 0; i < n; i++) { int x = Bit(p, b + m); m = (m << 1) + x; r |= x << i; } return r; }
    int Len(ushort[] p, int ps) {
      if (Bit(p, 0) == 0) return Tree(p, 2 + ps * 8, 3);
      if (Bit(p, 1) == 0) return 8 + Tree(p, 130 + ps * 8, 3);
      return 16 + Tree(p, 258, 8);
    }
    void Chunk(int end) {
      ip++; code = 0; range = 0xFFFFFFFF;
      for (int i = 0; i < 4; i++) code = (code << 8) | s[ip++];
      int pbm = (1 << pb) - 1, lpm = (1 << lp) - 1;
      while (op < end) {
        int pos = op - dict, ps = pos & pbm, len;
        if (Bit(isMatch, (state << 4) + ps) == 0) {
          int prev = pos > 0 ? o[op - 1] : 0, b0 = 0x300 * (((pos & lpm) << lc) + (prev >> (8 - lc))), y = 1;
          if (state >= 7) {
            int mb = o[op - (int)rep0 - 1];
            do { int x = (mb >> 7) & 1; mb <<= 1; int b = Bit(lit, b0 + ((1 + x) << 8) + y); y = (y << 1) | b; if (x != b) break; } while (y < 0x100);
          }
          while (y < 0x100) y = (y << 1) | Bit(lit, b0 + y);
          o[op++] = (byte)y;
          state = state < 4 ? 0 : (state < 10 ? state - 3 : state - 6);
          continue;
        }
        if (Bit(isRep, state) != 0) {
          if (Bit(g0, state) == 0) {
            if (Bit(r0l, (state << 4) + ps) == 0) { state = state < 7 ? 9 : 11; o[op] = o[op - (int)rep0 - 1]; op++; continue; }
          } else {
            uint d;
            if (Bit(g1, state) == 0) d = rep1;
            else { if (Bit(g2, state) == 0) d = rep2; else { d = rep3; rep3 = rep2; } rep2 = rep1; }
            rep1 = rep0; rep0 = d;
          }
          len = Len(repD, ps); state = state < 7 ? 8 : 11;
        } else {
          rep3 = rep2; rep2 = rep1; rep1 = rep0;
          len = Len(lenD, ps); state = state < 7 ? 7 : 10;
          int slot = Tree(posSlot, (len > 3 ? 3 : len) << 6, 6);
          if (slot < 4) rep0 = (uint)slot;
          else {
            int nd = (slot >> 1) - 1; uint d = (uint)((2 | (slot & 1)) << nd);
            if (slot < 14) d += (uint)Rev(posDec, (int)d - slot, nd);
            else {
              uint r = 0;
              for (int i = nd - 4; i > 0; i--) { Norm(); range >>= 1; uint t = (code - range) >> 31; code -= range & (t - 1); r = (r << 1) | (1 - t); }
              d += r << 4; d += (uint)Rev(align, 0, 4);
            }
            rep0 = d;
          }
        }
        len += 2;
        if (rep0 >= (uint)pos || len > end - op) throw new InvalidDataException("xz: corrupted data");
        int from = op - (int)rep0 - 1;
        for (int i = 0; i < len; i++) o[op++] = o[from++];
      }
    }
  }
}

// bzip2 decoder (single thread, one stream after another).
static class FoxBz2 {
  sealed class R {
    byte[] s; int p; uint buf; int n;
    public R(byte[] d) { s = d; }
    public int Bit() { if (n == 0) { if (p >= s.Length) throw new InvalidDataException("bzip2: unexpected end"); buf = s[p++]; n = 8; } n--; return (int)(buf >> n) & 1; }
    public int Bits(int k) { int v = 0; while (k-- > 0) v = (v << 1) | Bit(); return v; }
    public bool NextStream() { n = 0; return p + 4 <= s.Length && s[p] == 'B' && s[p + 1] == 'Z'; }
  }
  public static byte[] Decode(byte[] s, int size) {
    byte[] o = new byte[size]; int op = 0; R r = new R(s);
    while (r.NextStream()) {
      r.Bits(24); int max = (r.Bits(8) - '0') * 100000;
      int[] tt = new int[max];
      while (true) {
        int m1 = r.Bits(24), m2 = r.Bits(24);
        r.Bits(16); r.Bits(16);
        if (m1 == 0x177245 && m2 == 0x385090) break;
        if (m1 != 0x314159 || m2 != 0x265359) throw new InvalidDataException("bzip2: bad block");
        if (r.Bit() != 0) throw new InvalidDataException("bzip2: randomised block");
        int orig = r.Bits(24), used = r.Bits(16), nSym = 0; byte[] mtf = new byte[256];
        for (int i = 0; i < 16; i++) if ((used & (0x8000 >> i)) != 0) { int u = r.Bits(16); for (int j = 0; j < 16; j++) if ((u & (0x8000 >> j)) != 0) mtf[nSym++] = (byte)(i * 16 + j); }
        int alpha = nSym + 2, groups = r.Bits(3), nSel = r.Bits(15);
        byte[] sel = new byte[nSel], gm = new byte[6]; for (int i = 0; i < 6; i++) gm[i] = (byte)i;
        for (int i = 0; i < nSel; i++) { int j = 0; while (r.Bit() != 0) j++; byte t = gm[j]; for (; j > 0; j--) gm[j] = gm[j - 1]; gm[0] = t; sel[i] = t; }
        int[][] limit = new int[groups][], bas = new int[groups][], perm = new int[groups][];
        for (int g = 0; g < groups; g++) {
          int[] ln = new int[alpha]; int c = r.Bits(5);
          for (int i = 0; i < alpha; i++) { while (r.Bit() != 0) c += r.Bit() == 0 ? 1 : -1; ln[i] = c; }
          int[] cnt = new int[22]; for (int i = 0; i < alpha; i++) cnt[ln[i]]++;
          limit[g] = new int[22]; bas[g] = new int[22]; perm[g] = new int[alpha];
          int k = 0; for (int l = 1; l <= 20; l++) for (int i = 0; i < alpha; i++) if (ln[i] == l) perm[g][k++] = i;
          int code = 0, idx = 0;
          for (int l = 1; l <= 20; l++) { bas[g][l] = idx - code; code += cnt[l]; idx += cnt[l]; limit[g][l] = code; code <<= 1; }
        }
        int nb = 0, gi = -1, left = 0, run = 0, inc = 1; int[] cf = new int[257]; int[] li = null, bs = null, pe = null;
        while (true) {
          if (left == 0) { gi++; left = 50; li = limit[sel[gi]]; bs = bas[sel[gi]]; pe = perm[sel[gi]]; }
          left--;
          int l = 1, v = r.Bit();
          while (v >= li[l]) { l++; if (l > 20) throw new InvalidDataException("bzip2: bad code"); v = (v << 1) | r.Bit(); }
          int sym = pe[v + bs[l]];
          if (sym <= 1) { run += inc << sym; inc <<= 1; continue; }
          if (run > 0) { byte b = mtf[0]; cf[b + 1] += run; while (run-- > 0) tt[nb++] = b; run = 0; inc = 1; }
          if (sym == alpha - 1) break;
          int mi = sym - 1; byte x = mtf[mi]; for (; mi > 0; mi--) mtf[mi] = mtf[mi - 1]; mtf[0] = x;
          cf[x + 1]++; tt[nb++] = x;
        }
        for (int i = 1; i <= 256; i++) cf[i] += cf[i - 1];
        for (int i = 0; i < nb; i++) { int b = tt[i] & 0xFF; tt[cf[b]++] |= i << 8; }
        int tp = tt[orig] >> 8, same = 0, last = -1;
        for (int i = 0; i < nb; i++) {
          tp = tt[tp]; int b = tp & 0xFF; tp >>= 8;
          if (same == 4) { for (int j = 0; j < b; j++) o[op++] = (byte)last; same = 0; last = -1; continue; }
          if (b == last) same++; else { same = 1; last = b; }
          o[op++] = (byte)b;
        }
      }
    }
    return o;
  }
}
