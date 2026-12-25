// 삼국지12 PK 편집기 — 도시 안 그림 바꾸기 (실행 파일의 표 + 시나리오·세이브의 시설 칸 수)
// 근거: ANALYSIS.md 80절. 실행 파일에서 고치는 것은 «도시 번호 → 그림 번호» 표 160바이트와, 시나리오별 그림을 쓸 때 넣는
// 작은 코드(표를 읽는 12곳 + 코드 구역 끝의 빈자리)뿐이고 크기는 바뀌지 않는다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GenEdit
{
    public class CityArt
    {
        public const int Pics = 20, W = 1920, H = 1440;
        public static readonly int[] Orig = { 2, 1, 2, 1, 0, 2, 1, 6, 5, 6, 5, 5, 4, 5, 3, 7, 8, 8, 11, 11, 9, 10, 10, 11, 14, 15, 12, 13, 15, 14, 13, 13, 15, 15, 18, 18, 17, 17, 16, 19 };
        // 그림마다 시설을 놓을 수 있는 자리 수(ObjRelocatable_ha 의 물체 수 / 40)
        public static readonly int[] Slots = { 12, 10, 8, 12, 12, 10, 8, 12, 10, 12, 10, 10, 12, 8, 8, 8, 12, 10, 8, 8 };
        // 표 바로 앞 96바이트. 확인한 PK 실행 파일(일본판·스팀판·와룡패치 두 가지)에서 모두 같고 한 번만 나온다
        static readonly int[] Front = { 87, 91, 2, 5, 8, 10, 12, 18, 22, 25, 28, 31, 34, 38, 42, 43, 44, 48, 55, 61, 83, 87, 91, 95 };

        public string Path; public byte[] Disk; public int At; public int[] Now; public ArtHook Hook; public WarHook War;
        public bool WarOn { get { return War != null && War.On; } }
        public bool Hooked { get { return Hook != null && Hook.On; } }
        public bool CanHook { get { return Hook != null; } }

        // 아는 실행 파일이 아니면 null
        public static CityArt Open(string path)
        {
            byte[] d = File.ReadAllBytes(path), f = new byte[Front.Length * 4]; Buffer.BlockCopy(Front, 0, f, 0, f.Length);
            int at = -1, end = d.Length - f.Length - 160;
            for (int i = 0; i <= end; i++)
            {
                if (d[i] != f[0] || d[i + 4] != f[4] || d[i + 8] != f[8]) continue;
                int k = 0; while (k < f.Length && d[i + k] == f[k]) k++;
                if (k < f.Length) continue;
                if (at >= 0) return null; at = i + f.Length;
            }
            if (at < 0) return null;
            int[] n = new int[40]; Buffer.BlockCopy(d, at, n, 0, 160);
            foreach (int v in n) if (v < 0 || v >= Pics) return null;
            return new CityArt { Path = path, Disk = d, At = at, Now = n, Hook = ArtHook.Look(d, at), War = WarHook.Look(d, at) };
        }

        public static List<CityArt> Find(string game)
        {
            List<CityArt> r = new List<CityArt>(); if (game == null || !Directory.Exists(game)) return r;
            foreach (string p in Directory.GetFiles(game, "*.exe"))
            {
                try { if (new FileInfo(p).Length < 20000000) continue; CityArt a = Open(p); if (a != null) r.Add(a); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            r.Sort(delegate(CityArt a, CityArt b) { int x = Rank(a), y = Rank(b); return x != y ? x - y : string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase); });
            return r;
        }
        static int Rank(CityArt a) { string n = a.FileName.ToLowerInvariant(); return a.Steam ? 9 : n.Contains("costmodz") ? 0 : n.Contains("costmod") ? 1 : 2; }
        public string FileName { get { return System.IO.Path.GetFileName(Path); } }
        public bool Steam { get { return FileName.StartsWith("San12WPK", StringComparison.OrdinalIgnoreCase); } }

        public byte[] Build(int[] table) { return Build(table, Hooked); }
        public byte[] Build(int[] table, bool hook) { return Build(table, hook, WarOn); }
        public byte[] Build(int[] table, bool hook, bool war)
        {
            if (table.Length != 40) throw new Exception("그림 표의 크기가 다릅니다.");
            foreach (int v in table) if (v < 0 || v >= Pics) throw new Exception("없는 그림 번호입니다: " + v);
            byte[] o = (byte[])Disk.Clone(); Buffer.BlockCopy(table, 0, o, At, 160);
            if (hook && Hook == null) throw new Exception(FileName + " 에는 시나리오별 그림 기능을 넣을 수 없습니다.");
            if (war && War == null) throw new Exception(FileName + " 에는 전장 기능을 넣을 수 없습니다.");
            if (Hook != null) Hook.Write(o, hook); if (War != null) War.Write(o, war); return o;
        }

        // 도시 그림만 다른 같은 실행 파일은 백업을 한 번만 만든다(30MB 안팎). 백업은 도시 그림에 손대기 전 모습으로 맞춘다
        public string Backup(string root)
        {
            byte[] o = Build(Orig, false, false); string id; using (SHA1 s = SHA1.Create()) id = BitConverter.ToString(s.ComputeHash(o)).Replace("-", "").ToLower().Substring(0, 12);
            string dir = System.IO.Path.Combine(root, "실행파일"), p = System.IO.Path.Combine(dir, FileName + "." + id + ".bak"); Directory.CreateDirectory(dir);
            if (File.Exists(p) && Doc.Same(File.ReadAllBytes(p), o)) return p;
            File.WriteAllBytes(p, o); if (!Doc.Same(File.ReadAllBytes(p), o)) throw new Exception("실행 파일의 백업을 만들지 못했습니다. 아무것도 바꾸지 않았습니다.");
            return p;
        }

        // 고친 시나리오·세이브와 실행 파일을 함께 쓴다. 중간에 실패하면 이미 쓴 파일을 되돌린다. table 이 지금과 같으면 실행 파일은 두고 칸 수만 맞춘다
        public void Apply(int[] table, List<Doc> docs, string root) { Apply(table, docs, root, Hooked); }
        public void Apply(int[] table, List<Doc> docs, string root, bool hook) { Apply(table, docs, root, hook, WarOn); }
        public void Apply(int[] table, List<Doc> docs, string root, bool hook, bool war)
        {
            string g = Doc.RunningGame(); string me = System.IO.Path.GetFileNameWithoutExtension(Path);
            if (g == null) foreach (Process p in Process.GetProcesses()) if (string.Equals(p.ProcessName, me, StringComparison.OrdinalIgnoreCase)) g = p.ProcessName;
            if (g != null) throw new Exception("게임이 켜져 있습니다 (" + g + "). 게임을 끄고 다시 해 주세요.");
            byte[] nx = Build(table, hook, war); bool exe = !Doc.Same(nx, Disk);
            List<string> paths = new List<string>(); List<byte[]> old = new List<byte[]>(), data = new List<byte[]>();
            foreach (Doc d in docs) { paths.Add(d.Path); old.Add(d.Disk); data.Add(d.Build()); }
            if (exe) { paths.Add(Path); old.Add(Disk); data.Add(nx); }
            for (int i = 0; i < paths.Count; i++)
            {
                if (old[i].Length != data[i].Length) throw new Exception("파일 크기가 달라집니다: " + paths[i]);
                if (!Doc.Same(File.ReadAllBytes(paths[i]), old[i])) throw new Exception("다른 프로그램이 이 파일을 바꿨습니다. 편집기를 다시 켜 주세요. 아무것도 바꾸지 않았습니다.\n" + paths[i]);
            }
            foreach (Doc d in docs) d.Backup(root); if (exe) Backup(root);
            int done = 0;
            try { for (; done < paths.Count; done++) Doc.Swap(paths[done], data[done]); }
            catch (Exception e)
            {
                List<string> bad = new List<string>();
                for (int i = done; i >= 0; i--) try { if (!Doc.Same(File.ReadAllBytes(paths[i]), old[i])) Doc.Swap(paths[i], old[i]); } catch (Exception) { bad.Add(paths[i]); }
                throw new Exception(e.Message + "\n" + paths[done] + "\n\n" + (bad.Count == 0 ? "모든 파일을 바꾸기 전으로 되돌렸습니다." : "되돌리지 못한 파일이 있습니다. «백업» 폴더에서 되돌려 주세요.\n" + string.Join("\n", bad.ToArray())));
            }
            for (int i = 0; i < docs.Count; i++) docs[i].Note(root, data[i]);
            if (exe) { Disk = nx; Now = (int[])table.Clone(); if (Hook != null) Hook.On = hook; if (War != null) War.On = war; }
        }

        // 그림 20장을 작게 줄여 읽는다. 없는 그림은 null
        public static int[][] Thumbs(string game, int div)
        {
            int[][] r = new int[Pics][]; string p = System.IO.Path.Combine(game, "resfiles_04.bin"); if (!File.Exists(p)) return r;
            using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] h = new byte[16 + 8 * 40]; if (!Read(f, 0, h) || Encoding.ASCII.GetString(h, 0, 4) != "LINK") return r;
                byte[] b = new byte[W * H * 2]; int w = W / div, t = H / div;
                for (int n = 0; n < Pics; n++)
                {
                    long off = BitConverter.ToUInt32(h, 16 + 8 * (20 + n)); if (BitConverter.ToUInt32(h, 20 + 8 * (20 + n)) != b.Length || !Read(f, off, b)) continue;
                    int[] o = new int[w * t];
                    for (int y = 0; y < t; y++) for (int x = 0; x < w; x++)
                    {
                        int cr = 0, cg = 0, cb = 0, c = 0;
                        for (int j = 0; j < div; j += 3) for (int i = 0; i < div; i += 3) { int q = ((y * div + j) * W + x * div + i) * 2, v = b[q] | b[q + 1] << 8; cr += v >> 11 & 31; cg += v >> 5 & 63; cb += v & 31; c++; }
                        o[y * w + x] = unchecked((int)0xff000000) | cr * 255 / (31 * c) << 16 | cg * 255 / (63 * c) << 8 | cb * 255 / (31 * c);
                    }
                    r[n] = o;
                }
            }
            return r;
        }
        static bool Read(FileStream f, long off, byte[] b) { f.Seek(off, SeekOrigin.Begin); int got = 0, r; while (got < b.Length && (r = f.Read(b, got, b.Length - got)) > 0) got += r; return got == b.Length; }
    }

    // 시나리오별 그림: 도시 기록의 빈칸(+0xd3, 0 = 공통 표, 1~20 = 그림 번호+1)을 먼저 보게 하는 코드
    public class ArtHook
    {
        public bool On; public int Tab, City, Cave, CaveAt; public List<int[]> Sites = new List<int[]>();   // {파일 위치, 주소, 갈래}
        public const int RecSize = 248, ArtOff = 0xd3, Gap = 48;
        // 갈래: 0 = mov eax,[edx*4+표]  1 = mov ecx,[edi*4+표]  2 = mov ecx,[edx*4+표]
        static readonly byte[][] Op = { new byte[] { 0x8b, 0x04, 0x95 }, new byte[] { 0x8b, 0x0c, 0xbd }, new byte[] { 0x8b, 0x0c, 0x95 } };
        static readonly int[] Want = { 9, 2, 1 };

        static void Add(List<byte> l, int v) { l.AddRange(BitConverter.GetBytes(v)); }
        // 결과 레지스터와 플래그만 바꾸고 나머지는 그대로 둔다
        public static byte[] Stub(int kind, int tab, int city)
        {
            bool ecx = kind > 0, edi = kind == 1; List<byte> b = new List<byte>();
            b.AddRange(new byte[] { 0x83, (byte)(edi ? 0xff : 0xfa), 40, 0x73, 0 });                                   // cmp idx,40 / jae 공통
            b.Add(0x69); b.Add((byte)(0xc0 | (ecx ? 1 : 0) << 3 | (edi ? 7 : 2))); Add(b, RecSize);                    // imul dst,idx,248
            b.Add(0x0f); b.Add(0xb6); b.Add((byte)(ecx ? 0x89 : 0x80)); Add(b, city + ArtOff);                         // movzx dst,byte [dst+기록+0xd3]
            b.Add((byte)(ecx ? 0x49 : 0x48));                                                                          // dec dst
            b.AddRange(new byte[] { 0x83, (byte)(ecx ? 0xf9 : 0xf8), CityArt.Pics, 0x73, 1, 0xc3 });                   // cmp dst,20 / jae 공통 / ret
            b[4] = (byte)(b.Count - 5); b.AddRange(Op[kind]); Add(b, tab); b.Add(0xc3);                                // 공통: 원래 명령 / ret
            return b.ToArray();
        }
        static bool Is(byte[] d, int at, byte[] p) { if (at < 0 || at + p.Length > d.Length) return false; for (int i = 0; i < p.Length; i++) if (d[at + i] != p[i]) return false; return true; }

        // 아는 실행 파일이고 고칠 자리 12곳과 빈자리가 모두 맞을 때만. 아니면 null
        public static ArtHook Look(byte[] d, int tabAt)
        {
            int pe = BitConverter.ToInt32(d, 0x3c); if (pe <= 0 || pe > 0x1000 || BitConverter.ToInt32(d, pe) != 0x4550) return null;
            int n = BitConverter.ToUInt16(d, pe + 6), s = pe + 24 + BitConverter.ToUInt16(d, pe + 20), ib = BitConverter.ToInt32(d, pe + 52), tab = 0;
            for (int i = 0; i < n; i++) { int o = s + 40 * i, ra = BitConverter.ToInt32(d, o + 20), rs = BitConverter.ToInt32(d, o + 16); if (tabAt >= ra && tabAt < ra + rs) tab = ib + BitConverter.ToInt32(d, o + 12) + tabAt - ra; }
            int city; if (tab == 0x1e36038) city = 0x3743708; else if (tab == 0x1e37038) city = 0x3744708; else return null;      // 와룡패치판 / 일본판
            if (Encoding.ASCII.GetString(d, s, 5) != ".text") return null;
            int vs = BitConverter.ToInt32(d, s + 8), va = ib + BitConverter.ToInt32(d, s + 12), size = BitConverter.ToInt32(d, s + 16), raw = BitConverter.ToInt32(d, s + 20);
            int c = (vs + 31) / 16 * 16; if (c + Gap * 3 > size || (vs - 1) / 4096 != (c + Gap * 3 - 1) / 4096) return null;
            ArtHook h = new ArtHook { Tab = tab, City = city + 0xcf084, Cave = va + c, CaveAt = raw + c };
            bool zero = true, mine = true; for (int i = 0; i < Gap * 3; i++) if (d[h.CaveAt + i] != 0) zero = false;
            for (int k = 0; k < 3; k++) if (!Is(d, h.CaveAt + k * Gap, Stub(k, tab, h.City))) mine = false;
            if (!zero && !mine) return null; h.On = mine;
            byte[] root = new byte[7]; root[0] = 0xb8; Buffer.BlockCopy(BitConverter.GetBytes(city), 0, root, 1, 4); root[5] = 0xc3; root[6] = 0xcc;   // 게임이 도시 자료 주소를 돌려주는 함수
            byte[] load = { 0x8d, 0x51, 0x04, 0x8d, 0xb1, 0x84, 0xf0, 0x0c, 0x00, 0xbf, 0x28, 0, 0, 0 };                                             // 도시 40곳에 기록을 이어 주는 함수
            int roots = 0, loads = 0; int[] cnt = new int[3]; byte t0 = (byte)tab, t1 = (byte)(tab >> 8);
            for (int i = raw; i < raw + vs - 16; i++)
            {
                byte b = d[i];
                if (b == 0xb8 && d[i + 5] == 0xc3) { if (Is(d, i, root)) roots++; }
                else if (b == 0x8d && d[i + 1] == 0x51) { if (Is(d, i, load)) loads++; }
                else if (b == 0x8b && d[i + 3] == t0 && d[i + 4] == t1 && BitConverter.ToInt32(d, i + 3) == tab) { for (int k = 0; k < 3; k++) if (Is(d, i, Op[k])) { if (mine) return null; cnt[k]++; h.Sites.Add(new int[] { i, va + i - raw, k }); } }
                else if (mine && b == 0xe8 && d[i + 5] == 0x66 && d[i + 6] == 0x90)
                {
                    int to = va + i - raw + 5 + BitConverter.ToInt32(d, i + 1) - h.Cave;
                    if (to >= 0 && to < Gap * 3 && to % Gap == 0) { cnt[to / Gap]++; h.Sites.Add(new int[] { i, va + i - raw, to / Gap }); }
                }
            }
            if (roots != 1 || loads != 1) return null; for (int k = 0; k < 3; k++) if (cnt[k] != Want[k]) return null;
            return h;
        }

        public void Write(byte[] o, bool on)
        {
            Array.Clear(o, CaveAt, Gap * 3);
            if (on) for (int k = 0; k < 3; k++) { byte[] b = Stub(k, Tab, City); Buffer.BlockCopy(b, 0, o, CaveAt + k * Gap, b.Length); }
            foreach (int[] s in Sites)
            {
                if (on) { o[s[0]] = 0xe8; Buffer.BlockCopy(BitConverter.GetBytes(Cave + s[2] * Gap - s[1] - 5), 0, o, s[0] + 1, 4); o[s[0] + 5] = 0x66; o[s[0] + 6] = 0x90; }
                else { Buffer.BlockCopy(Op[s[2]], 0, o, s[0], 3); Buffer.BlockCopy(BitConverter.GetBytes(Tab), 0, o, s[0] + 3, 4); }
            }
        }
    }

    public partial class Doc
    {
        // 이 파일에서만 쓰는 도시 그림. 원래 게임과 확인한 시나리오·세이브 53개에서 늘 0 인 칸이다
        static readonly Field ArtNo = N("이 파일만의 도시 그림", 0xd0, 24, 8, false, 0, CityArt.Pics);
        public int ArtOf(int c) { int v = ArtNo.Get(P(0x82), c * YR); return v >= 1 && v <= CityArt.Pics ? v - 1 : -1; }
        public void SetArt(int c, int pic) { if (pic < -1 || pic >= CityArt.Pics) throw new Exception("없는 그림 번호입니다: " + pic); ArtNo.Set(P(0x82), c * YR, pic + 1); }
        public bool HasArt { get { for (int c = 0; c < NC; c++) if (ArtOf(c) >= 0) return true; return false; } }
        // 이 파일을 열었을 때 실제로 나오는 그림(공통 표보다 파일에 적힌 것이 먼저다)
        public int PicOf(int c, int[] table) { int v = ArtOf(c); return v >= 0 ? v : table[c]; }

        public int SlotsOf(int c) { return MaxFac.Get(P(0x82), c * YR); }

        // 시설 칸 수를 도시 그림의 자리 수에 맞춘다. 바뀐 내용을 돌려준다.
        // 줄일 때: 넘치는 시설은 앞쪽 빈칸으로 옮기고, 빈칸이 없으면 없앤다. 세이브에서 무장이 근무 중인 시설은 건드리지 않는다(예외)
        public List<string> FitSlots(int[] table)
        {
            List<string> r = new List<string>(), busy = new List<string>();
            All(delegate
            {
                byte[] y = P(0x82), f = P(0x8d);
                for (int c = 0; c < NC; c++)
                {
                    int cur = SlotsOf(c), want = CityArt.Slots[PicOf(c, table)]; if (cur == want) continue;
                    if (cur < want && cur != 8 && cur != 10) continue;              // 원래 게임에 없는 작은 값(누군가 일부러 고친 것)은 그대로 둔다
                    int moved = 0, lost = 0;
                    for (int k = want; k < 12; k++)
                    {
                        if (Facility(c, k) < 0) continue;
                        for (int i = 0; i < Count; i++) if (GFac.Get(Gen, i * Rec) == c * 12 + k) busy.Add(Names["도시"][c] + " " + (k + 1) + "번째 시설 " + Name(i));
                        int o = (c * 12 + k) * 20, e = 0; while (e < want && Facility(c, e) >= 0) e++;
                        if (e < want) { int to = (c * 12 + e) * 20; FacType.Set(f, to, FacType.Get(f, o)); FacDone.Set(f, to, FacDone.Get(f, o)); FacLeft.Set(f, to, FacLeft.Get(f, o)); moved++; } else lost++;
                        FacType.Set(f, o, -1); FacDone.Set(f, o, 1); FacLeft.Set(f, o, 0);
                    }
                    MaxFac.Set(y, c * YR, want);
                    r.Add(Names["도시"][c] + " " + cur + "→" + want + "칸" + (moved + lost == 0 ? "" : " (" + (moved > 0 ? "시설 " + moved + "개 자리 옮김" : "") + (moved > 0 && lost > 0 ? ", " : "") + (lost > 0 ? "시설 " + lost + "개 없어짐" : "") + ")"));
                }
                if (busy.Count > 0) throw new Exception("없어질 자리의 시설에서 일하는 무장이 있습니다: " + string.Join(", ", busy.ToArray()) + ". 게임에서 다른 일을 시킨 뒤 저장하고 다시 해 주세요.");
            });
            return r;
        }
        // 그림의 자리보다 칸이 많아서 시설이 겹칠 수 있는 도시가 있는지
        public bool TooMany(int[] table) { for (int c = 0; c < NC; c++) if (SlotsOf(c) > CityArt.Slots[PicOf(c, table)]) return true; return false; }
    }
}
