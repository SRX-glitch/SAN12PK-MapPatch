param([string]$Mode = "apply", [string]$Game = "", [string]$Out = "")
# 삼국지12 PK 맵 변경 패치(실험판) 적용기
#   apply  : 실행 파일을 패치하고, 게임의 원본 맵 파일에서 resfiles_newmap.bin 을 조립한다
#   revert : 실행 파일을 원본으로 되돌리고 resfiles_newmap.bin 을 지운다
#   -Out   : (시험용) 게임 폴더 대신 이 폴더에 결과를 쓴다
# 대상 실행 파일은 data\manifest.txt 의 T 줄에 적힌 판들(와룡패치판, 일본판 PK). 게임 폴더에 있는 것을 모두 처리한다.
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$data = Join-Path $here "data"
$arcName = "resfiles_newmap.bin"

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

public static class S12Patch
{
    public static string Sha(byte[] b)
    {
        using (SHA1 s = SHA1.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLower();
    }

    static byte[] ReadEntry(string path, int idx)
    {
        using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            byte[] h = new byte[8];
            f.Seek(4, SeekOrigin.Begin);
            f.Read(h, 0, 4);
            if (idx >= BitConverter.ToUInt32(h, 0)) throw new Exception("게임 파일의 구성이 기준과 다릅니다: " + Path.GetFileName(path));
            f.Seek(16 + 8L * idx, SeekOrigin.Begin);
            f.Read(h, 0, 8);
            uint off = BitConverter.ToUInt32(h, 0), size = BitConverter.ToUInt32(h, 4);
            if ((long)off + size > f.Length) throw new Exception("게임 파일의 구성이 기준과 다릅니다: " + Path.GetFileName(path));
            byte[] b = new byte[size];
            f.Seek(off, SeekOrigin.Begin);
            int got = 0;
            while (got < b.Length) { int n = f.Read(b, got, b.Length - got); if (n <= 0) throw new Exception("읽기 실패: " + path); got += n; }
            return b;
        }
    }

    static void ApplyRuns(byte[] b, byte[] r)
    {
        int i = 0;
        while (i < r.Length)
        {
            int off = (int)BitConverter.ToUInt32(r, i), len = (int)BitConverter.ToUInt32(r, i + 4);
            Buffer.BlockCopy(r, i + 8, b, off, len);
            i += 8 + len;
        }
    }

    static byte[] LzpAppend(byte[] b, byte[] tail)
    {
        int i = 16;
        while (true)
        {
            byte c = b[i];
            if (c == 0) break;
            i += (c & 0x80) != 0 ? 2 : (c & 0x40) != 0 ? 3 : 1 + c;
        }
        MemoryStream m = new MemoryStream();
        m.Write(b, 0, i);
        for (int k = 0; k < tail.Length; k += 63)
        {
            int n = Math.Min(63, tail.Length - k);
            m.WriteByte((byte)n);
            m.Write(tail, k, n);
        }
        m.WriteByte(0);
        byte[] o = m.ToArray();
        uint usize = BitConverter.ToUInt32(b, 8) + (uint)tail.Length;
        Buffer.BlockCopy(BitConverter.GetBytes(usize), 0, o, 8, 4);
        Buffer.BlockCopy(BitConverter.GetBytes((uint)(o.Length - 16)), 0, o, 12, 4);
        return o;
    }

    static byte[] LzpUnpack(byte[] b)
    {
        int size = (int)BitConverter.ToUInt32(b, 8), o = 0, i = 16;
        byte[] d = new byte[size];
        while (true)
        {
            int c = b[i++];
            if (c == 0) break;
            if ((c & 0x80) != 0)
            {
                int dist = (((c & 7) << 8) | b[i++]) + 1, n = ((c >> 3) & 15) + 3;
                for (int k = 0; k < n; k++) { d[o] = d[o - dist]; o++; }
            }
            else if ((c & 0x40) != 0)
            {
                int n = (((c & 0x3f) << 8) | b[i]) + 4; byte v = b[i + 1]; i += 2;
                for (int k = 0; k < n; k++) d[o++] = v;
            }
            else { Buffer.BlockCopy(b, i, d, o, c); o += c; i += c; }
        }
        if (o != size) throw new Exception("스프라이트 파일 해제 실패");
        return d;
    }

    static byte[] LzpLit(byte[] d)
    {
        MemoryStream m = new MemoryStream();
        m.Write(new byte[] { 0x4c, 0x5a, 0x50, 0x32 }, 0, 4);
        m.Write(BitConverter.GetBytes(1.01f), 0, 4);
        m.Write(BitConverter.GetBytes((uint)d.Length), 0, 4);
        m.Write(new byte[4], 0, 4);
        for (int k = 0; k < d.Length; k += 63)
        {
            int n = Math.Min(63, d.Length - k);
            m.WriteByte((byte)n);
            m.Write(d, k, n);
        }
        m.WriteByte(0);
        byte[] o = m.ToArray();
        Buffer.BlockCopy(BitConverter.GetBytes((uint)(o.Length - 16)), 0, o, 12, 4);
        return o;
    }

    // 원본 해제본의 구간·다른 맵 스프라이트 파일의 구간(깊이 상수 더하기)·글자 그대로를 이어 붙여 새 스프라이트 파일을 만든다
    static byte[] LzpMix(string game, byte[] b, byte[] r)
    {
        List<byte[]> src = new List<byte[]>();
        src.Add(LzpUnpack(b));
        int i = 0, ns = r[i++];
        for (int k = 0; k < ns; k++)
        {
            int nl = r[i++];
            string arc = System.Text.Encoding.ASCII.GetString(r, i, nl); i += nl;
            int idx = (int)BitConverter.ToUInt32(r, i); i += 4;
            byte[] raw = ReadEntry(Path.Combine(game, arc), idx);
            byte[] want = new byte[20]; Buffer.BlockCopy(r, i, want, 0, 20); i += 20;
            if (Sha(raw) != BitConverter.ToString(want).Replace("-", "").ToLower())
                throw new Exception("게임의 원본 맵 파일이 기준과 다릅니다: " + arc + " #" + idx);
            src.Add(LzpUnpack(raw));
        }
        MemoryStream m = new MemoryStream();
        while (i < r.Length)
        {
            int tag = r[i++];
            if (tag == 0)
            {
                int n = (int)BitConverter.ToUInt32(r, i); i += 4;
                m.Write(r, i, n); i += n;
            }
            else
            {
                byte[] s = src[r[i++]];
                int off = (int)BitConverter.ToUInt32(r, i), len = (int)BitConverter.ToUInt32(r, i + 4), add = BitConverter.ToInt32(r, i + 8); i += 12;
                if (add == 0) m.Write(s, off, len);
                else
                {
                    byte[] t = new byte[len];
                    for (int k = 0; k < len; k += 4)
                    {
                        uint v = BitConverter.ToUInt32(s, off + k);
                        if (v != 0) v = (uint)(v + add);
                        Buffer.BlockCopy(BitConverter.GetBytes(v), 0, t, k, 4);
                    }
                    m.Write(t, 0, len);
                }
            }
        }
        return LzpLit(m.ToArray());
    }

    static string Head(byte[] b)
    {
        int n = Math.Min(8, b.Length);
        return BitConverter.ToString(b, 0, n).Replace("-", "").ToLower();
    }

    // 조립. 문제가 있으면 예외. 진행 상황은 log 로.
    // 그대로 복사하는 항목은 내용이 기준과 달라도(다른 판의 같은 맵) 크기와 머리가 같으면 그 게임의 것을 그대로 쓴다.
    // 고쳐 쓰는 항목(건업)은 원본이 기준과 정확히 같아야 한다.
    public static void Build(string game, string data, string outArc, Action<string> log)
    {
        int npad = 256, loose = 0;
        List<string[]> ents = new List<string[]>();
        foreach (string line in File.ReadAllLines(Path.Combine(data, "manifest.txt")))
        {
            string[] f = line.Split('\t');
            if (f[0] == "NPAD") npad = int.Parse(f[1]);
            if (f[0] == "E") ents.Add(f);
        }
        long hdr = 16 + 8L * npad, pos = (hdr + 15) & ~15L;
        string tmp = outArc + ".tmp";
        using (FileStream w = new FileStream(tmp, FileMode.Create, FileAccess.ReadWrite))
        {
            byte[] table = new byte[8 * npad];
            w.SetLength(pos);
            w.Seek(pos, SeekOrigin.Begin);
            for (int k = 0; k < npad; k++)
            {
                byte[] b = new byte[0];
                if (k < ents.Count)
                {
                    string[] e = ents[k];
                    string op = e[1];
                    bool exact = true;
                    if (op == "file") b = File.ReadAllBytes(Path.Combine(data, e[6]));
                    else
                    {
                        string src = Path.Combine(game, e[2]);
                        if (!File.Exists(src)) throw new Exception("게임 파일이 없습니다: " + e[2] + " (파워업키트가 설치되어 있어야 합니다)");
                        b = ReadEntry(src, int.Parse(e[3]));
                        if (Sha(b) != e[4])
                        {
                            if (op == "copy" && b.Length == int.Parse(e[7]) && Head(b) == e[8]) { exact = false; loose++; }
                            else throw new Exception("게임의 원본 맵 파일이 기준과 다릅니다: " + e[2] + " #" + e[3] + " (다른 판이거나 다른 패치로 바뀐 파일일 수 있습니다)");
                        }
                        if (op == "runs") ApplyRuns(b, File.ReadAllBytes(Path.Combine(data, e[6])));
                        else if (op == "lzpapp") b = LzpAppend(b, File.ReadAllBytes(Path.Combine(data, e[6])));
                        else if (op == "lzpmix") b = LzpMix(game, b, File.ReadAllBytes(Path.Combine(data, e[6])));
                    }
                    if (exact && Sha(b) != e[5]) throw new Exception("조립 결과가 기준과 다릅니다: 항목 " + k);
                    if ((k + 1) % 14 == 0) log("  " + (k + 1) + " / " + ents.Count);
                }
                Buffer.BlockCopy(BitConverter.GetBytes((uint)pos), 0, table, 8 * k, 4);
                Buffer.BlockCopy(BitConverter.GetBytes((uint)b.Length), 0, table, 8 * k + 4, 4);
                w.Write(b, 0, b.Length);
                int pad = (16 - b.Length % 16) % 16;
                w.Write(new byte[pad], 0, pad);
                pos += b.Length + pad;
            }
            w.Seek(0, SeekOrigin.Begin);
            w.Write(new byte[] { (byte)'L', (byte)'I', (byte)'N', (byte)'K' }, 0, 4);
            w.Write(BitConverter.GetBytes((uint)npad), 0, 4);
            w.Write(BitConverter.GetBytes((uint)1), 0, 4);
            w.Write(BitConverter.GetBytes((uint)0), 0, 4);
            w.Write(table, 0, table.Length);
        }
        if (File.Exists(outArc)) File.Delete(outArc);
        File.Move(tmp, outArc);
        if (loose > 0) log("  참고: 맵 파일 " + loose + "개는 내용이 기준판과 달라 이 게임의 것을 그대로 썼습니다.");
    }

    // exe 패치(reverse 면 되돌리기). 첫 줄 «L 원본길이 결과길이», 나머지 «위치 원래바이트 새바이트»(긴 쪽 길이 기준).
    public static byte[] PatchExe(byte[] d, string patchFile, bool reverse)
    {
        int a = reverse ? 2 : 1, b = reverse ? 1 : 2;
        byte[] w = null;
        int to = d.Length;
        foreach (string line in File.ReadAllLines(patchFile))
        {
            string[] f = line.Trim().Split(' ');
            if (f.Length < 3) continue;
            if (f[0] == "L")
            {
                int from = int.Parse(f[a]);
                to = int.Parse(f[b]);
                if (d.Length != from) throw new Exception("실행 파일의 크기가 기준과 다릅니다");
                w = new byte[Math.Max(from, to)];
                Buffer.BlockCopy(d, 0, w, 0, d.Length);
                continue;
            }
            if (w == null) { w = d; }
            int off = Convert.ToInt32(f[0], 16);
            for (int i = 0; i < f[1].Length / 2; i++)
            {
                if (w[off + i] != Convert.ToByte(f[a].Substring(2 * i, 2), 16)) throw new Exception("실행 파일의 바이트가 기준과 다릅니다");
                w[off + i] = Convert.ToByte(f[b].Substring(2 * i, 2), 16);
            }
        }
        if (w.Length == to) return w;
        byte[] o = new byte[to];
        Buffer.BlockCopy(w, 0, o, 0, to);
        return o;
    }
}

// 모르는 판의 실행 파일: 코드 자리를 서명으로, 자료 표를 내용으로 찾아 같은 변경을 만든다(data\generic.txt).
// 하나라도 못 찾거나 번호 체계가 다르면 예외 — 그 파일은 건드리지 않는다.
public static class S12Generic
{
    class Sec { public string name; public uint va, vs, ra, rs; }

    static uint U32(byte[] d, long o) { return BitConverter.ToUInt32(d, (int)o); }
    static byte[] Hex(string s)
    {
        byte[] b = new byte[s.Length / 2];
        for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(2 * i, 2), 16);
        return b;
    }

    static List<Sec> Sections(byte[] d, out uint imageBase, out int e, out int ns, out int tab)
    {
        if (d.Length < 0x400 || d[0] != 'M' || d[1] != 'Z') throw new Exception("실행 파일 형식이 아닙니다");
        e = (int)U32(d, 0x3c);
        ns = BitConverter.ToUInt16(d, e + 6);
        int osz = BitConverter.ToUInt16(d, e + 20), opt = e + 24;
        if (BitConverter.ToUInt16(d, opt) != 0x10b) throw new Exception("32비트 실행 파일이 아닙니다");
        imageBase = U32(d, opt + 28);
        tab = opt + osz;
        List<Sec> secs = new List<Sec>();
        for (int i = 0; i < ns; i++)
        {
            int o = tab + 40 * i;
            Sec s = new Sec();
            s.name = System.Text.Encoding.ASCII.GetString(d, o, 8).TrimEnd('\0');
            s.vs = U32(d, o + 8); s.va = U32(d, o + 12); s.rs = U32(d, o + 16); s.ra = U32(d, o + 20);
            secs.Add(s);
        }
        return secs;
    }

    public static bool HasMark(byte[] d)
    {
        uint b; int e, ns, tab;
        try { foreach (Sec s in Sections(d, out b, out e, out ns, out tab)) if (s.name == ".s12map") return true; }
        catch (Exception) { }
        return false;
    }

    static long Off2Va(List<Sec> secs, uint imageBase, long off)
    {
        foreach (Sec s in secs) if (s.ra <= off && off < (long)s.ra + s.rs) return (long)imageBase + s.va + off - s.ra;
        throw new Exception("자료 표의 위치를 주소로 바꾸지 못했습니다");
    }

    static long Va2Off(List<Sec> secs, uint imageBase, long va)
    {
        long r = va - imageBase;
        foreach (Sec s in secs) if (s.va <= r && r < (long)s.va + s.rs) return s.ra + r - s.va;
        return -1;
    }

    static int Find(byte[] d, byte[] p, int start, int end)
    {
        int last = end - p.Length;
        for (int i = start; i <= last; i++)
        {
            if (d[i] != p[0]) continue;
            int k = 1;
            while (k < p.Length && d[i + k] == p[k]) k++;
            if (k == p.Length) return i;
        }
        return -1;
    }

    // 가린 서명이 [start, end) 에서 맞는 곳의 수(둘까지만 센다). 첫 위치는 pos 로.
    static int FindMasked(byte[] d, int start, int end, byte[] b, byte[] m, int len, out int pos)
    {
        pos = -1;
        int n = 0, last = end - len, a = 0;
        while (a < len && m[a] == 0) a++;
        for (int i = start; i <= last; i++)
        {
            if (d[i + a] != b[a]) continue;
            int k = a + 1;
            while (k < len && (m[k] == 0 || d[i + k] == b[k])) k++;
            if (k < len) continue;
            if (n == 0) pos = i;
            if (++n >= 2) break;
        }
        return n;
    }

    public static byte[] Patch(byte[] d, string genFile)
    {
        uint imageBase; int e, ns, tab;
        List<Sec> secs = Sections(d, out imageBase, out e, out ns, out tab);
        foreach (Sec s in secs) if (s.name == ".s12map") throw new Exception("이미 패치된 파일입니다");
        string[] lines = File.ReadAllLines(genFile);

        // 1. 자료 표: 아카이브 이름 표, 변형별 표, 길찾기 정보 표
        long[] anchor = new long[3];
        int so = Find(d, System.Text.Encoding.ASCII.GetBytes("resfiles_00.bin\0"), 0, d.Length);
        if (so < 0) throw new Exception("아카이브 목록을 찾지 못했습니다");
        int t = Find(d, BitConverter.GetBytes((uint)Off2Va(secs, imageBase, so)), 0, d.Length);
        if (t < 0) throw new Exception("아카이브 이름 표를 찾지 못했습니다");
        List<string> names = new List<string>();
        for (int i = 0; i < 32; i++)
        {
            long o = Va2Off(secs, imageBase, U32(d, t + 4 * i));
            if (o < 0 || o + 9 > d.Length || System.Text.Encoding.ASCII.GetString(d, (int)o, 9) != "resfiles_") break;
            int z = (int)o;
            while (d[z] != 0) z++;
            names.Add(System.Text.Encoding.ASCII.GetString(d, (int)o, z - (int)o));
        }
        List<string> bases = new List<string>();
        for (int i = 0; i <= names.Count; i++) bases.Add(U32(d, t + 4 * names.Count + 4 + 4 * i).ToString("x"));
        byte[] p5 = new byte[20];
        uint[] v5 = { 0x36, 0x37, 0x38, 0x25c, 0x25d };
        for (int i = 0; i < 5; i++) Buffer.BlockCopy(BitConverter.GetBytes(v5[i]), 0, p5, 4 * i, 4);
        int c = Find(d, p5, 0, d.Length);
        byte[] p4 = new byte[16];
        uint[] v4 = { 0x373, 0x374, 0x375, 0x376 };
        for (int i = 0; i < 4; i++) Buffer.BlockCopy(BitConverter.GetBytes(v4[i]), 0, p4, 4 * i, 4);
        int mi = Find(d, p4, 0, d.Length);
        if (c < 0 || mi < 0) throw new Exception("맵 파일 표를 찾지 못했습니다");
        anchor[0] = Off2Va(secs, imageBase, t); anchor[1] = Off2Va(secs, imageBase, c); anchor[2] = Off2Va(secs, imageBase, mi);

        // 2. 번호 체계가 기준판과 같은지
        foreach (string line in lines)
        {
            string[] f = line.Split(' ');
            if (f[0] == "ARCH")
            {
                if (string.Join("|", names.ToArray()) != f[1] || string.Join(",", bases.ToArray()) != f[2])
                    throw new Exception("아카이브 구성이 기준판과 다릅니다");
            }
            else if (f[0] == "VER")
            {
                byte[] want = Hex(f[3]);
                long o = Va2Off(secs, imageBase, anchor[int.Parse(f[1])] + int.Parse(f[2]));
                if (o < 0 || o + want.Length > d.Length) throw new Exception("맵 파일 표의 위치가 이상합니다");
                for (int i = 0; i < want.Length; i++) if (d[o + i] != want[i]) throw new Exception("맵 파일 번호 체계가 기준판과 다릅니다");
            }
        }

        // 3. 코드 자리: 서명이 .text 에서 정확히 한 곳에 맞아야 한다
        Sec text = secs[0];
        if (text.name != ".text") throw new Exception("코드 구역을 찾지 못했습니다(압축·암호화된 실행 파일일 수 있습니다)");
        Dictionary<int, long> site = new Dictionary<int, long>();
        int[] lens = { 40, 64, 96, 160 };
        foreach (string line in lines)
        {
            string[] f = line.Split(' ');
            if (f[0] != "SIG") continue;
            byte[] b = Hex(f[2]), m = Hex(f[3]);
            long found = -1;
            foreach (int L0 in lens)
            {
                int L = Math.Min(L0, b.Length), pos;
                int n = FindMasked(d, (int)text.ra, (int)(text.ra + text.rs), b, m, L, out pos);
                if (n == 1) { found = (long)imageBase + text.va + pos - text.ra; break; }
                if (n == 0 || L == b.Length) break;
            }
            if (found < 0) throw new Exception("코드 자리 " + f[1] + "번을 찾지 못했습니다(지원하지 않는 판)");
            site[int.Parse(f[1])] = found;
        }

        // 4. 실행 가능한 새 구역 0x2000 을 덧붙인다(뒤에 붙은 서명은 떼어 낸다)
        uint minRa = uint.MaxValue;
        foreach (Sec s in secs) if (s.ra > 0 && s.ra < minRa) minRa = s.ra;
        if (tab + 40 * (ns + 1) > minRa) throw new Exception("구역 표에 빈 칸이 없습니다");
        Sec lastS = secs[ns - 1];
        uint nva = (lastS.va + lastS.vs + 0xfff) & ~0xfffu, nra = (lastS.ra + lastS.rs + 0x1ff) & ~0x1ffu;
        byte[] w = new byte[nra + 0x2000];
        Buffer.BlockCopy(d, 0, w, 0, (int)Math.Min((long)d.Length, (long)nra));
        int ho = tab + 40 * ns, opt2 = e + 24;
        Array.Clear(w, ho, 40);
        Buffer.BlockCopy(System.Text.Encoding.ASCII.GetBytes(".s12map"), 0, w, ho, 7);
        Buffer.BlockCopy(BitConverter.GetBytes((uint)0x2000), 0, w, ho + 8, 4);
        Buffer.BlockCopy(BitConverter.GetBytes(nva), 0, w, ho + 12, 4);
        Buffer.BlockCopy(BitConverter.GetBytes((uint)0x2000), 0, w, ho + 16, 4);
        Buffer.BlockCopy(BitConverter.GetBytes(nra), 0, w, ho + 20, 4);
        Buffer.BlockCopy(BitConverter.GetBytes((uint)0x60000020), 0, w, ho + 36, 4);
        Buffer.BlockCopy(BitConverter.GetBytes((ushort)(ns + 1)), 0, w, e + 6, 2);
        Buffer.BlockCopy(BitConverter.GetBytes(nva + 0x2000), 0, w, opt2 + 56, 4);
        Array.Clear(w, opt2 + 96 + 8 * 4, 8);
        Array.Clear(w, opt2 + 64, 4);
        Sec ns_ = new Sec(); ns_.name = ".s12map"; ns_.va = nva; ns_.vs = 0x2000; ns_.ra = nra; ns_.rs = 0x2000;
        secs.Add(ns_);
        long cave = (long)imageBase + nva;

        // 5. 변경 적용
        Func<string, int, int, long> addr = delegate(string kind, int idx, int add)
        {
            if (kind == "c") return cave + add;
            if (kind == "s") return site[idx] + add;
            return anchor[idx] + add;
        };
        foreach (string line in lines)
        {
            string[] f = line.Split(' ');
            if (f[0] == "CHK")
            {
                byte[] want = Hex(f[3]);
                long o = Va2Off(secs, imageBase, addr("s", int.Parse(f[1]), int.Parse(f[2])));
                for (int i = 0; i < want.Length; i++) if (w[o + i] != want[i]) throw new Exception("코드가 기준판과 다릅니다(지원하지 않는 판)");
            }
        }
        foreach (string line in lines)
        {
            string[] f = line.Split(' ');
            if (f[0] == "PUT")
            {
                long o = Va2Off(secs, imageBase, addr(f[1], int.Parse(f[2]), int.Parse(f[3])));
                byte[] b = Hex(f[4]);
                if (o < 0 || o + b.Length > w.Length) throw new Exception("쓸 위치가 이상합니다");
                if (f[5] != "-")
                    foreach (string fx in f[5].Split(','))
                    {
                        string[] q = fx.Split(':');
                        uint v = (uint)addr(q[1], int.Parse(q[2]), int.Parse(q[3]));
                        Buffer.BlockCopy(BitConverter.GetBytes(v), 0, b, int.Parse(q[0]), 4);
                    }
                Buffer.BlockCopy(b, 0, w, (int)o, b.Length);
            }
            else if (f[0] == "HOOK")
            {
                long s = addr("s", int.Parse(f[1]), int.Parse(f[2]));
                int size = int.Parse(f[3]);
                long o = Va2Off(secs, imageBase, s);
                int rel = (int)(cave + int.Parse(f[4]) - (s + 5));
                w[o] = 0xe9;
                Buffer.BlockCopy(BitConverter.GetBytes(rel), 0, w, (int)o + 1, 4);
                for (int i = 5; i < size; i++) w[o + i] = 0x90;
            }
        }
        return w;
    }
}
"@

function Get-Sha([string]$p) { (Get-FileHash -Algorithm SHA1 -LiteralPath $p).Hash.ToLower() }
function Stop-Msg([string]$m) { Write-Host ""; Write-Host $m -ForegroundColor Red; exit 1 }
function Err-Text($e) { if ($e.Exception.InnerException) { $e.Exception.InnerException.Message } else { $e.Exception.Message } }

# 대상 실행 파일 목록: 이름, 원본 SHA1, 패치 후 SHA1, 패치 기록 파일
$targets = @()
foreach ($l in Get-Content -LiteralPath (Join-Path $data "manifest.txt") -Encoding UTF8) {
    $f = $l.Split("`t")
    if ($f[0] -eq "T") { $targets += ,@($f[1], $f[2], $f[3], $f[4]) }
}

# 목록에 없는 판(예: 다른 판의 CostMod)도 이름이 San12PK 로 시작하는 실행 파일이면 자동 대응을 시도한다
function Get-Others([string]$dir) {
    $known = @(); foreach ($t in $targets) { $known += $t[0] }
    Get-ChildItem -LiteralPath $dir -Filter "San12PK*.exe" -File |
        Where-Object { ($known -notcontains $_.Name) -and ($_.Name -notmatch "Launcher|input|Editor") } |
        ForEach-Object { $_.Name }
}

function Test-Game([string]$dir) {
    foreach ($t in $targets) { if (Test-Path -LiteralPath (Join-Path $dir $t[0])) { return $true } }
    if (@(Get-Others $dir).Count -gt 0) { return $true }
    return $false
}

if ($Game -eq "") {
    $cands = @($here, (Split-Path -Parent $here), "C:\Program Files (x86)\Steam\steamapps\common\San12WPK",
               "D:\SteamLibrary\steamapps\common\San12WPK", "E:\SteamLibrary\steamapps\common\San12WPK",
               "C:\Program Files (x86)\TecmoKoei\San12PK", "C:\Program Files (x86)\TecmoKoei\San12", "C:\Program Files\TecmoKoei\San12")
    foreach ($c in $cands) { if ($c -and (Test-Path -LiteralPath $c) -and (Test-Game $c)) { $Game = $c; break } }
}
if ($Game -eq "") { $Game = Read-Host "게임 폴더 경로를 입력하세요 (San12PK.exe 가 있는 폴더)" }
$Game = $Game.Trim('"')
if (-not ((Test-Path -LiteralPath $Game) -and (Test-Game $Game))) { Stop-Msg "게임 폴더에서 실행 파일을 찾지 못했습니다: $Game" }
$dst = $Game
if ($Out -ne "") { $dst = $Out; New-Item -ItemType Directory -Force -Path $Out | Out-Null }
$arc = Join-Path $dst $arcName
Write-Host "게임 폴더: $Game"
if (($Out -eq "") -and (Get-Process | Where-Object { $_.ProcessName -like "San12*" })) { Stop-Msg "게임이 실행 중입니다. 게임을 끄고 다시 실행하세요." }

# 스크립트 대응 패치(「스크립트대응」 폴더, 2014년판 San12PK CostMOD.exe 용)
#   적용: 그 실행 파일이 있으면 맵 패치 뒤에 같이 넣는다.
#   되돌리기: 들어 있었으면 끝난 뒤 다시 넣는다(이 적용기는 실행 파일을 보관해 둔 원본으로 돌리므로 그대로 두면 지워진다).
$clsPatch = Join-Path (Join-Path $here "스크립트대응") "patch.ps1"
$clsHave = (($Out -eq "") -and (Test-Path -LiteralPath $clsPatch) -and (Test-Path -LiteralPath (Join-Path $Game "San12PK CostMOD.exe")))
$clsOn = $false
if ($clsHave) {
    $clsOn = ((& powershell -NoProfile -ExecutionPolicy Bypass -File $clsPatch -Mode status -Game $Game | Select-Object -Last 1) -eq "on")
}
function Redo-Cls([bool]$always) {
    if (-not $clsHave) { return }
    if (-not ($always -or $clsOn)) { return }
    Write-Host ""
    Write-Host "스크립트 대응 패치(보물몰수 등 rules\CLS 스크립트)를 넣습니다..."
    & powershell -NoProfile -ExecutionPolicy Bypass -File $clsPatch -Mode apply -Game $Game | ForEach-Object { Write-Host "  $_" }
    if ($LASTEXITCODE -ne 0) { Write-Host "스크립트 대응 패치를 넣지 못했습니다. 「스크립트대응」 폴더의 적용.bat 을 직접 실행해 보세요." -ForegroundColor Yellow }
}

if ($Mode -eq "revert") {
    $bad = 0
    $gen = @()
    foreach ($t in $targets) {
        $exe = Join-Path $Game $t[0]
        if (-not (Test-Path -LiteralPath $exe)) { continue }
        $bak = "$exe.orig"
        $cur = Get-Sha $exe
        if ($cur -eq $t[1]) {
            Write-Host "$($t[0]): 이미 원본입니다."
            if ((Test-Path -LiteralPath $bak) -and ((Get-Sha $bak) -eq $t[1])) { Remove-Item -LiteralPath $bak -Force }
        } elseif ((Test-Path -LiteralPath $bak) -and ((Get-Sha $bak) -eq $t[1])) {
            Copy-Item -LiteralPath $bak -Destination $exe -Force
            Remove-Item -LiteralPath $bak -Force
            Write-Host "$($t[0]): 원본으로 되돌렸습니다."
        } elseif ($cur -eq $t[2]) {
            # 보관본이 없어도 패치 기록의 원래 바이트로 되돌린다
            $d = [S12Patch]::PatchExe([System.IO.File]::ReadAllBytes($exe), (Join-Path $data $t[3]), $true)
            if ([S12Patch]::Sha($d) -ne $t[1]) { Write-Host "$($t[0]): 되돌린 결과가 원본과 달라 그대로 두었습니다." -ForegroundColor Yellow; $bad++; continue }
            [System.IO.File]::WriteAllBytes($exe, $d)
            Write-Host "$($t[0]): 원본으로 되돌렸습니다."
        } elseif ([S12Generic]::HasMark([System.IO.File]::ReadAllBytes($exe))) {
            $gen += $t[0]                                   # 이름은 같지만 다른 판: 자동 대응으로 고친 파일
        } else {
            Write-Host "$($t[0]): 이 패치로 만든 파일이 아니라 그대로 두었습니다." -ForegroundColor Yellow
        }
    }
    foreach ($name in (@(Get-Others $Game) + $gen)) {
        $exe = Join-Path $Game $name
        $bak = "$exe.orig"
        if (-not [S12Generic]::HasMark([System.IO.File]::ReadAllBytes($exe))) { continue }
        if ((Test-Path -LiteralPath $bak) -and (-not [S12Generic]::HasMark([System.IO.File]::ReadAllBytes($bak)))) {
            Copy-Item -LiteralPath $bak -Destination $exe -Force
            Remove-Item -LiteralPath $bak -Force
            Write-Host "${name}: 원본으로 되돌렸습니다."
        } else {
            Write-Host "${name}: 원본 보관본(.orig)이 없어 되돌리지 못했습니다." -ForegroundColor Yellow; $bad++
        }
    }
    if (Test-Path -LiteralPath $arc) { Remove-Item -LiteralPath $arc -Force; Write-Host "$arcName 를 지웠습니다." }
    if ($bad -gt 0) { Stop-Msg "일부 실행 파일을 되돌리지 못했습니다." }
    Redo-Cls $false
    Write-Host "되돌리기 완료." -ForegroundColor Green
    exit 0
}

# 1. 실행 파일: 판을 알아보고 패치본을 메모리에 만들어 둔다(쓰기는 맵 조립이 끝난 뒤)
$jobs = @()
$known = 0
$gen = @()
foreach ($t in $targets) {
    $exe = Join-Path $Game $t[0]
    if (-not (Test-Path -LiteralPath $exe)) { continue }
    $bak = "$exe.orig"
    $cur = Get-Sha $exe
    if ($cur -eq $t[2]) { Write-Host "$($t[0]): 이미 패치되어 있습니다."; $known++; continue }
    $src = $null
    if ($cur -eq $t[1]) { $src = $exe }
    elseif ((Test-Path -LiteralPath $bak) -and ((Get-Sha $bak) -eq $t[1])) { $src = $bak }
    if ($src -eq $null) { $gen += $t[0]; continue }         # 이름은 같지만 다른 판(수정본 등): 자동 대응으로
    try { $p = [S12Patch]::PatchExe([System.IO.File]::ReadAllBytes($src), (Join-Path $data $t[3]), $false) }
    catch { Stop-Msg ("$($t[0]): " + (Err-Text $_) + " 아무것도 바꾸지 않았습니다.") }
    if ([S12Patch]::Sha($p) -ne $t[2]) { Stop-Msg "$($t[0]): 패치 결과가 예상과 다릅니다. 아무것도 바꾸지 않았습니다." }
    $jobs += ,@($t[0], $p)
    $known++
}
foreach ($name in (@(Get-Others $Game) + $gen)) {
    $exe = Join-Path $Game $name
    $bak = "$exe.orig"
    $bytes = [System.IO.File]::ReadAllBytes($exe)
    if ([S12Generic]::HasMark($bytes)) {
        if ((Test-Path -LiteralPath $bak) -and (-not [S12Generic]::HasMark([System.IO.File]::ReadAllBytes($bak)))) {
            $bytes = [System.IO.File]::ReadAllBytes($bak)      # 보관해 둔 원본에서 새로 패치
        } else { Write-Host "${name}: 이미 패치되어 있습니다."; $known++; continue }
    }
    Write-Host "${name}: 목록에 없는 판입니다. 자동 대응을 시도합니다..."
    try { $p = [S12Generic]::Patch($bytes, (Join-Path $data "generic.txt")) }
    catch { Write-Host ("${name}: 자동 대응 실패 - " + (Err-Text $_) + " 이 파일은 건드리지 않습니다.") -ForegroundColor Yellow; continue }
    Write-Host "${name}: 자동 대응 성공."
    $jobs += ,@($name, $p)
    $known++
}
if ($known -eq 0) { Stop-Msg "패치할 수 있는 실행 파일이 없습니다. 아무것도 바꾸지 않았습니다." }

# 2. 맵 아카이브 조립(게임의 원본 맵 파일은 읽기만 한다)
Write-Host "맵 파일을 조립합니다..."
try { [S12Patch]::Build($Game, $data, $arc, [Action[string]] { param($m) Write-Host $m }) }
catch {
    if (Test-Path -LiteralPath "$arc.tmp") { Remove-Item -LiteralPath "$arc.tmp" -Force }
    Stop-Msg ((Err-Text $_) + " 실행 파일은 바꾸지 않았습니다.")
}
Write-Host "$arcName 조립 완료."

# 3. 실행 파일 쓰기(원본은 .orig 로 보관)
foreach ($j in $jobs) {
    $exe = Join-Path $Game $j[0]
    $bak = "$exe.orig"
    if (($Out -eq "") -and (-not (Test-Path -LiteralPath $bak))) { Copy-Item -LiteralPath $exe -Destination $bak }
    [System.IO.File]::WriteAllBytes((Join-Path $dst $j[0]), $j[1])
    Write-Host "$($j[0]): 패치 완료. 원본은 $($j[0]).orig 로 보관했습니다."
}
Redo-Cls $true
Write-Host "적용 완료. 평소 쓰던 실행 파일로 게임을 실행하세요." -ForegroundColor Green
