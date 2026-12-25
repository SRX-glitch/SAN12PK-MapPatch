// 삼국지12 PK 편집기 — 도시마다 쓰는 전장 (ANALYSIS.md 88절)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GenEdit
{
    public partial class Doc
    {
        // 전장 0~39 는 도시의 것, 40~44 는 낙양·장안·한중·성도·자동의 두 번째 전장. 45~49 대전용은 게임이 따로 다뤄서 넣지 않는다
        public const int Wars = 45;
        static readonly Field WMap = N("전장", 0x34, 9, 8, true, 0, Wars - 1), WTwo = N("두 번째 전장", 0x34, 17, 8, true, -1, Wars - 1);
        static readonly Field[] WJin = { N("진 1", 0xb0, 0, 32, true, 0, 9999), N("진 2", 0xb4, 0, 32, true, 0, 9999), N("진 3", 0xb8, 0, 32, true, 0, 9999), N("진 4", 0xbc, 0, 32, true, 0, 9999), N("진 5", 0xc0, 0, 32, true, 0, 9999) };
        static readonly Field[] WGate2 = { N("성문 1", 0xc4, 0, 32, true, 0, 99999), N("성문 2", 0xc8, 0, 32, true, 0, 99999), N("성문 3", 0xcc, 0, 32, true, 0, 99999), N("관", 0xd0, 0, 13, true, 0, 4000) };
        static readonly Field[] WJin2 = { N("진 1", 0xd4, 0, 32, true, 0, 9999), N("진 2", 0xd8, 0, 32, true, 0, 9999), N("진 3", 0xdc, 0, 32, true, 0, 9999), N("진 4", 0xe0, 0, 32, true, 0, 9999), N("진 5", 0xe4, 0, 32, true, 0, 9999) };
        // 전장마다 성문 수와 진 수. 관은 낙양·장안·한중·자동·성도의 첫 번째 전장에만 있다
        static readonly int[] GateOf = { 1, 1, 1, 1, 1, 3, 2, 1, 2, 1, 1, 2, 3, 1, 1, 3, 1, 1, 2, 1, 3, 2, 2, 1, 1, 2, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 1, 1, 2, 0, 3, 3, 1, 3, 1 };
        static readonly int[] JinOf = { 2, 4, 2, 2, 2, 3, 2, 3, 3, 2, 3, 2, 4, 2, 1, 3, 4, 2, 3, 2, 2, 2, 2, 3, 2, 1, 2, 2, 2, 2, 3, 3, 4, 2, 1, 2, 1, 3, 1, 5, 4, 5, 2, 3, 2 };
        static bool PassOf(int v) { return v == 14 || v == 15 || v == 35 || v == 36 || v == 38; }
        public static string WarParts(int v) { return (GateOf[v] > 0 ? "성문 " + GateOf[v] : "성문 없음") + (PassOf(v) ? ", 관" : "") + ", 진 " + JinOf[v]; }

        public static int WarCity(int v) { return v >= 40 ? new int[] { 14, 15, 35, 38, 36 }[v - 40] : v == 4 ? 6 : v == 5 ? 4 : v == 6 ? 5 : v == 25 ? 28 : v == 26 ? 27 : v == 27 ? 25 : v == 28 ? 26 : v; }
        public static int WarOrig(int c, bool two) { for (int v = two ? 40 : 0; v < (two ? Wars : 40); v++) if (WarCity(v) == c) return v; return -1; }
        public string WarName(int v) { return v < 0 || v >= Wars ? v + "번 전장" : Names["도시"][WarCity(v)] + (v >= 40 ? " 두 번째" : "") + " 전장"; }

        public int War(int c, bool two) { return (two ? WTwo : WMap).Get(P(0x82), c * YR); }
        // 어느 도시에서 쳐들어올 때 두 번째 전장을 쓰는가. 없으면 빈 목록
        public List<int> WarFrom(int c) { List<int> r = new List<int>(); if (War(c, true) >= 0) for (int k = 0; k < 3; k++) { int v = BitConverter.ToInt32(P(0x82), c * YR + 0x6c + 4 * k); if (v >= 0 && v < NC) r.Add(v); } return r; }
        public void SetWar(int c, bool two, int v)
        {
            if (v < 0 || v >= Wars) throw new Exception("없는 전장입니다: " + v); if (two && War(c, true) < 0) throw new Exception("이 도시에는 두 번째 전장이 없습니다.");
            byte[] y = P(0x82); (two ? WTwo : WMap).Set(y, c * YR, v); Field[] g = two ? WGate2 : Gates, j = two ? WJin2 : WJin;
            // 새 전장에 없는 것은 -1, 새로 생긴 것은 원래 게임 값, 둘 다 있으면 지금 값을 그대로 둔다
            for (int k = 0; k < 4; k++) Fit(g[k], y, c * YR, k < 3 ? k < GateOf[v] : PassOf(v), k < 3 ? 800 : 1200);
            for (int k = 0; k < 5; k++) Fit(j[k], y, c * YR, k < JinOf[v], 100);
        }
        static void Fit(Field f, byte[] y, int o, bool on, int first) { if (!on) f.Set(y, o, -1); else if (f.Get(y, o) < 0) f.Set(y, o, first); }

        public List<int> WarUsers(int v) { List<int> r = new List<int>(); for (int c = 0; c < NC; c++) if (War(c, false) == v || War(c, true) == v) r.Add(c); return r; }
        // 두 도시 이상이 함께 쓰는 전장이 있는가. 있으면 실행 파일에 전장 기능이 필요하다
        public bool WarShared { get { if (!Sec.ContainsKey(0x82)) return false; for (int v = 0; v < Wars; v++) if (WarUsers(v).Count > 1) return true; return false; } }
    }

    // 게임은 전장 번호로 «어느 도시의 싸움인지» 찾는다. 같은 전장을 쓰는 도시가 여럿이면 번호가 앞선 도시의 성문 내구를 읽는다.
    // 싸움이나 전장 보기를 시작할 때 도시 번호를 적어 두고, 찾을 때 그 도시를 맨 먼저 보게 한다. 같은 전장이 없으면 결과가 원래와 같다
    public class WarHook
    {
        public bool On; int cur, cave, caveAt, baseVa, raw; int[] at, to; const int Gap = 48;
        // 자리의 갈래: 0 = 먼저 맞는 도시, 1 = 나중에 맞는 도시, 2 = 도시 번호(eax) 적기, 3 = 도시 기록([ebx])의 번호 적기
        static readonly int[] Kind = { 0, 0, 0, 0, 0, 0, 0, 1, 2, 2, 3 };
        static readonly int[] SiteZ = { 0x444026, 0x449224, 0x449392, 0x44f54a, 0x491552, 0x497443, 0x498ea3, 0x71d6b6, 0x44f02f, 0x71b57b, 0x638f84 };      // 와룡패치판, CostMOD
        static readonly int[] SiteJ = { 0x444061, 0x449294, 0x449402, 0x44f5ca, 0x491672, 0x497573, 0x498fd3, 0x71d9c6, 0x44f0af, 0x71b88b, 0x639214 };      // 일본판

        static void Add(List<byte> l, int v) { l.AddRange(BitConverter.GetBytes(v)); }
        // eax 와 플래그만 바꾸고 원래 부르던 함수로 넘어간다
        public static byte[] Stub(int kind, int cur, int self, int target)
        {
            List<byte> b = new List<byte>(); bool last = kind == 1;
            if (kind == 2) { b.Add(0xa3); Add(b, cur); }
            else if (kind == 3) { b.AddRange(new byte[] { 0x50, 0x8b, 0x03, 0xc1, 0xe0, 25, 0xc1, 0xf8, 25, 0xa3 }); Add(b, cur); b.Add(0x58); }
            else
            {
                b.AddRange(new byte[] { 0x83, 0x3d }); Add(b, cur); b.Add(39); b.AddRange(new byte[] { 0x77, (byte)(last ? 25 : 21) });      // 적어 둔 번호가 이상하면 원래대로
                b.AddRange(last ? new byte[] { 0x83, 0xf8, 39 } : new byte[] { 0x85, 0xc0 }); b.AddRange(new byte[] { 0x75, 7, 0xa1 }); Add(b, cur); b.AddRange(new byte[] { 0xeb, (byte)(last ? 13 : 10) });      // 첫(끝) 차례 → 싸우는 도시
                b.AddRange(new byte[] { 0x3b, 0x05 }); Add(b, cur); b.AddRange(new byte[] { 0x75, (byte)(last ? 5 : 2) }); b.AddRange(last ? new byte[] { 0xb8, 39, 0, 0, 0 } : new byte[] { 0x33, 0xc0 });      // 그 도시의 차례 → 첫(끝) 도시
            }
            b.Add(0xe9); Add(b, target - (self + b.Count + 4)); return b.ToArray();
        }

        static bool Zero(byte[] d, int o, int n) { if (o < 0 || o + n > d.Length) return false; for (int i = 0; i < n; i++) if (d[o + i] != 0) return false; return true; }
        // 고칠 자리 11곳과 빈자리가 모두 맞을 때만. 아니면 null
        public static WarHook Look(byte[] d, int tabAt)
        {
            int pe = BitConverter.ToInt32(d, 0x3c); if (pe <= 0 || pe > 0x1000 || BitConverter.ToInt32(d, pe) != 0x4550) return null;
            int n = BitConverter.ToUInt16(d, pe + 6), s = pe + 24 + BitConverter.ToUInt16(d, pe + 20), ib = BitConverter.ToInt32(d, pe + 52), tab = 0, cur = 0;
            for (int i = 0; i < n; i++)
            {
                int o = s + 40 * i, sv = BitConverter.ToInt32(d, o + 8), rv = BitConverter.ToInt32(d, o + 12), rs = BitConverter.ToInt32(d, o + 16), ra = BitConverter.ToInt32(d, o + 20);
                if (tabAt >= ra && tabAt < ra + rs) tab = ib + rv + tabAt - ra;
                // 자료 구역이 끝난 뒤 같은 쪽에 남는 자리. 게임은 쓰지 않고 켤 때 0 이다
                if (Encoding.ASCII.GetString(d, o, 6) == ".data\0") { int end = rv + sv, page = (end + 4095) / 4096 * 4096; if (page - end >= 128) cur = ib + page - 64; }
            }
            int[] site; int city, seat; if (tab == 0x1e36038) { site = SiteZ; city = 0x58a260; seat = 0x5860e0; } else if (tab == 0x1e37038) { site = SiteJ; city = 0x58a450; seat = 0x5862d0; } else return null;
            if (cur == 0 || Encoding.ASCII.GetString(d, s, 5) != ".text") return null;
            int vs = BitConverter.ToInt32(d, s + 8), size = BitConverter.ToInt32(d, s + 16); WarHook h = new WarHook { cur = cur, baseVa = ib + BitConverter.ToInt32(d, s + 12), raw = BitConverter.ToInt32(d, s + 20) };
            int c = (vs + 31) / 16 * 16 + ArtHook.Gap * 3; if (c + Gap * 4 > size || (vs - 1) / 4096 != (c + Gap * 4 - 1) / 4096) return null;      // 도시 그림 기능 바로 뒤
            h.cave = h.baseVa + c; h.caveAt = h.raw + c; h.to = new int[] { city, city, city, seat }; h.at = site; int off = 0, on = 0;
            for (int i = 0; i < site.Length; i++)
            {
                int o = site[i] - h.baseVa + h.raw; if (d[o] != 0xe8) return null; int t = site[i] + 5 + BitConverter.ToInt32(d, o + 1);
                if (t == h.to[Kind[i]]) off++; else if (t == h.cave + Kind[i] * Gap) on++; else return null;
            }
            if (off == site.Length) { if (!Zero(d, h.caveAt, Gap * 4)) return null; return h; }
            if (on != site.Length) return null;
            for (int k = 0; k < 4; k++) { byte[] b = h.Code(k); for (int i = 0; i < b.Length; i++) if (d[h.caveAt + k * Gap + i] != b[i]) return null; }
            h.On = true; return h;
        }
        byte[] Code(int k) { return Stub(k, cur, cave + k * Gap, to[k]); }
        public void Write(byte[] o, bool on)
        {
            Array.Clear(o, caveAt, Gap * 4); if (on) for (int k = 0; k < 4; k++) { byte[] b = Code(k); Buffer.BlockCopy(b, 0, o, caveAt + k * Gap, b.Length); }
            for (int i = 0; i < at.Length; i++) Buffer.BlockCopy(BitConverter.GetBytes((on ? cave + Kind[i] * Gap : to[Kind[i]]) - at[i] - 5), 0, o, at[i] - baseVa + raw + 1, 4);
        }
    }

    // 전장의 작은 그림. 어느 파일을 쓰는지는 실행 파일의 표에서 읽으므로 맵 패치로 바꾼 전장도 바뀐 그림이 나온다
    public class WarPics
    {
        static readonly string[] Pack = { "00", "01", "05_pk", "addkao00_pk", "20_pk", "23_pk", "addkao20_pk", "02", "03", "04", "10_pk", "24_pk", "25_pk", "addkao21_pk", "additem20_pk", "spkao0_pk", "spitem0_pk" };
        string game; int[] id = new int[Doc.Wars], first = new int[17]; Dictionary<int, Bitmap> cache = new Dictionary<int, Bitmap>();
        public WarPics(string g, CityArt a) { game = g; if (a == null) return; Buffer.BlockCopy(a.Disk, a.At + 0x3ac + 20, id, 0, id.Length * 4); Buffer.BlockCopy(a.Disk, a.At - 0x1238, first, 0, 17 * 4); }
        public Bitmap Get(int v) { Bitmap b; if (game == null || v < 0 || v >= id.Length) return null; if (cache.TryGetValue(v, out b)) return b; try { b = Read(id[v]); } catch (Exception) { b = null; } cache[v] = b; return b; }
        Bitmap Read(int n)
        {
            int k = 16; while (k > 0 && n < first[k]) k--; if (n <= 0 || first[0] != 0) return null; string p = "resfiles_" + (k == 16 && first[16] >= 0x714 ? "newmap" : Pack[k]) + ".bin"; const int S = 256;
            using (FileStream f = new FileStream(Path.Combine(game, p), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] h = At(f, 0, 8); if (h[0] != 'L' || n - first[k] >= BitConverter.ToInt32(h, 4)) return null; byte[] e = At(f, 16 + 8L * (n - first[k]), 8); if (BitConverter.ToInt32(e, 4) != S * S * 4 + 0x2c) return null;
                byte[] raw = At(f, BitConverter.ToUInt32(e, 0) + 0x2cL, S * S * 4); for (int i = 3; i < raw.Length; i += 4) raw[i] = 255;
                Bitmap b = new Bitmap(S, S, PixelFormat.Format32bppArgb); BitmapData d = b.LockBits(new Rectangle(0, 0, S, S), ImageLockMode.WriteOnly, b.PixelFormat); Marshal.Copy(raw, 0, d.Scan0, raw.Length); b.UnlockBits(d);
                Bitmap r = b.Clone(new Rectangle(0, 0, 192, 192), b.PixelFormat); b.Dispose(); return r;      // 그림은 왼쪽 위 192x192 에만 있다
            }
        }
        static byte[] At(FileStream f, long o, int n) { byte[] b = new byte[n]; f.Seek(o, SeekOrigin.Begin); int g = 0; while (g < n) { int r = f.Read(b, g, n - g); if (r <= 0) throw new Exception("파일이 짧습니다."); g += r; } return b; }
    }
}
