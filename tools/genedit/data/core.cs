// 삼국지12 PK 무장 편집기 — 파일 읽기/쓰기 부분
// 근거: ANALYSIS.md 76·77절, fields_van.tsv. 고치는 곳은 역사무장 구획(0x92) 하나뿐이고 파일 크기는 바뀌지 않는다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace GenEdit
{
    public enum Kind { Num, List, Check, Person, Text }

    public class Field
    {
        public string Key, Label;
        public int Off, Bit, Width;
        public bool Signed;
        public Kind Kind;
        public string ListName;
        public int Min, Max;

        public Field(string key, string label, int off, int bit, int width, bool sg, Kind kind, string list, int min, int max)
        {
            Key = key; Label = label; Off = off; Bit = bit; Width = width; Signed = sg; Kind = kind; ListName = list; Min = min; Max = max;
        }

        public int Get(byte[] b, int rec)
        {
            long v = 0;
            int n = (Bit + Width + 7) / 8;
            for (int i = 0; i < n; i++) v |= (long)b[rec + Off + i] << (8 * i);
            v = (v >> Bit) & ((1L << Width) - 1);
            if (Signed && ((v >> (Width - 1)) & 1) != 0) v -= 1L << Width;
            return (int)v;
        }

        public void Set(byte[] b, int rec, int val)
        {
            long lo = Signed ? -(1L << (Width - 1)) : 0;
            long hi = Signed ? (1L << (Width - 1)) - 1 : (1L << Width) - 1;
            if (val < lo || val > hi) throw new Exception(Label + ": 넣을 수 없는 값입니다 (" + val + ")");
            int n = (Bit + Width + 7) / 8;
            long mask = ((1L << Width) - 1) << Bit;
            long v = 0;
            for (int i = 0; i < n; i++) v |= (long)b[rec + Off + i] << (8 * i);
            v = (v & ~mask) | (((long)val << Bit) & mask);
            for (int i = 0; i < n; i++) b[rec + Off + i] = (byte)(v >> (8 * i));
        }
    }

    // 게임 글자 부호(일본어 두 바이트 자리에 한글이 들어 있음) <-> 화면 글자
    public class Codec
    {
        string[] slot;                       // 자리 → 글자 (못 읽으면 null)
        Dictionary<char, List<int>> rev = new Dictionary<char, List<int>>();
        int[] used;

        // 글자표에 빠져 있는 자리. 이름의 자(字)와 앞뒤 글자로 읽는 법을 정했다. 여기 없는 자리는 □ 로 보인다.
        const string Missing = "f07d관 f0a4릉 f044괴 f055흠 f049후 f04e막 f05a학 f07b관 f051감 f079모 f084공 f05d저 f092의 f054형 fb6f준 f077착 f059완 f080염 f058초 f04d요 f090복 f085휴 f0a6황 f056개 f043합 f04c방 f04f즐 f052개 f078호 f046각 f065괴 f072침 faf6사 f09b저 facf흔 fab9욱 f06d업 f060비 fbaa심 fb6a종 fa63욱 fbb9등 fb67기 f097답 faba덕 facd교 f040찬 f0a5영 f0a3빈 f0b0앙 f158규 f09a질 fbbd강 fa9d증";

        public Codec(string tablePath)
        {
            byte[] t = File.ReadAllBytes(tablePath);
            if (t.Length != 22560) throw new Exception("글자표 파일 크기가 다릅니다: " + tablePath);
            Encoding e = Encoding.GetEncoding(949, new EncoderExceptionFallback(), new DecoderExceptionFallback());
            slot = new string[t.Length / 2];
            used = new int[slot.Length];
            for (int i = 0; i < slot.Length; i++)
            {
                try { slot[i] = e.GetString(t, 2 * i, 2); } catch (DecoderFallbackException) { slot[i] = null; }
                if (slot[i] == null || slot[i].Length != 1) { slot[i] = null; continue; }
                char c = slot[i][0];
                if (c == '\u3000' && i != 0) { slot[i] = "□"; continue; }
                List<int> l;
                if (!rev.TryGetValue(c, out l)) { l = new List<int>(); rev[c] = l; }
                l.Add(i);
            }
            foreach (string m in Missing.Split(' '))
            {
                int k = SlotOf(Convert.ToByte(m.Substring(0, 2), 16), Convert.ToByte(m.Substring(2, 2), 16));
                if (slot[k] != null && rev.ContainsKey(slot[k][0])) rev[slot[k][0]].Remove(k);      // 글자표에 «?»로 잘못 적힌 자리(공손찬의 찬)
                slot[k] = m.Substring(4);
                if (!rev.ContainsKey(m[4])) rev[m[4]] = new List<int> { k };
            }
        }

        static int SlotOf(byte a, byte b)
        {
            int l;
            if (a >= 0x81 && a <= 0x9f) l = a - 0x81;
            else if (a >= 0xe0 && a <= 0xfc) l = a - 0xe0 + 31;
            else return -1;
            if (b < 0x40 || b == 0x7f || b > 0xfc) return -1;
            return l * 188 + b - 0x40 - (b > 0x7f ? 1 : 0);
        }

        public string Read(byte[] d, int off, int size) { return Read(d, off, size, false); }

        public string Read(byte[] d, int off, int size, bool count)
        {
            StringBuilder s = new StringBuilder();
            for (int i = 0; i < size && d[off + i] != 0; i++)
            {
                byte a = d[off + i];
                if (a < 0x80) { s.Append(a < 0x20 ? '?' : (char)a); continue; }
                if (a >= 0xa1 && a <= 0xdf) { s.Append((char)(0xff61 + a - 0xa1)); continue; }
                int k = i + 1 < size ? SlotOf(a, d[off + i + 1]) : -1;
                if (k < 0) { s.Append('?'); continue; }
                i++;
                s.Append(slot[k] == null ? "?" : slot[k]);
                if (count) used[k]++;
            }
            return s.ToString();
        }

        // size 는 끝의 0 을 포함한 칸 크기. 같은 글자의 자리가 여럿이면 이 파일의 이름에 많이 쓰인 자리를 고른다.
        public byte[] Write(string s, int size, string label)
        {
            List<byte> r = new List<byte>();
            StringBuilder bad = new StringBuilder();
            if (s.IndexOf('□') >= 0) throw new Exception(label + ": □ 는 읽을 수 없는 글자입니다. 원래 이름 그대로 두거나 □ 를 지우고 적어 주세요.");
            foreach (char c in s)
            {
                if (c >= 0x20 && c < 0x7f) { r.Add((byte)c); continue; }
                if (c >= 0xff61 && c <= 0xff9f) { r.Add((byte)(c - 0xff61 + 0xa1)); continue; }
                List<int> l;
                if (!rev.TryGetValue(c, out l) || l.Count == 0) { bad.Append(c); continue; }
                int best = l[0];
                foreach (int k in l) if (used[k] > used[best]) best = k;
                int hi = best / 188, lo = best % 188;
                r.Add((byte)(hi < 31 ? 0x81 + hi : 0xe0 + hi - 31));
                r.Add((byte)(lo + 0x40 + (lo >= 0x3f ? 1 : 0)));
            }
            if (bad.Length > 0) throw new Exception(label + ": 게임 글꼴에 없는 글자입니다 — " + bad);
            if (r.Count > size - 1) throw new Exception(label + ": 너무 깁니다. 한글 " + (size - 1) / 2 + "자까지 넣을 수 있습니다.");
            byte[] o = new byte[size];
            r.CopyTo(o);
            return o;
        }
    }

    public class Section { public int Id, Off, Size; public byte[] Plain, Orig; }

    public partial class Doc
    {
        public const int Rec = 292, Count = 1500, SecGen = 0x92;
        static readonly int[] SaveIds = { 0x95, 0x89, 0x80, 0x81, 0x82, 0x84, 0x85, 0x87, 0x88, 0x8a, 0x8d, 0x8e, 0x8c, 0x8b, 0x8f, 0x90, 0x92, 0x93, 0x94, 0x96, 0x97, 0x98, 0x99, 0x9d, 0x9c, 0x86, 0x100, 0xa6, 0x101, 0xa5, 0x102, 0xa9, 0xaa, 0xac, 0xae, 0xbb, 0xbd, 0xb8, 0xb9, 0xc2 };
        static readonly int[] SaveSizes = { 668, 788, 104000, 48000, 9920, 768, 3360, 32000, 7680, 4200, 9600, 3680, 8400, 2880, 22800, 4300, 438000, 8528, 15360, 544, 2720, 42840, 5368, 5600, 27840, 1016, 204800, 5000, 1600, 2800, 5200, 8288, 2184, 480, 2496, 1632, 384, 4800, 1152, 9600 };
        const int SaveHead = 0xd8, SaveTotal = 1061492;

        public string Path;
        public bool IsSave;
        public byte[] Disk;                  // 파일에 있는 그대로
        public Dictionary<int, Section> Sec = new Dictionary<int, Section>();
        public byte[] Gen, Orig;             // 고치는 중 / 마지막 저장 상태
        public Codec Cp;
        public Dictionary<string, string[]> Names = new Dictionary<string, string[]>();

        public static byte[] Crypt(byte[] src, int off, int n)
        {
            byte[] b = new byte[n];
            Buffer.BlockCopy(src, off, b, 0, n);
            uint s = 0xe0a; int i = 0;
            unchecked
            {
                while (i < n)
                {
                    s = s * 0x6c078965u + 0x3039u;
                    if (n - i > 1)
                    {
                        bool two = (s & 0x10000) != 0;
                        s = s * 0x6c078965u + 0x3039u;
                        if (two) { b[i] ^= (byte)(s >> 16); b[i + 1] ^= (byte)(s >> 24); i += 2; continue; }
                    }
                    b[i] ^= (byte)((s >> 24) ^ (s >> 16)); i++;
                }
            }
            return b;
        }

        static int I32(byte[] d, int o) { return BitConverter.ToInt32(d, o); }

        internal static List<Section> Layout(byte[] d, out bool save)
        {
            List<Section> r = new List<Section>();
            save = false;
            if (d.Length > 16 && Encoding.ASCII.GetString(d, 0, 12) == "SANGOKUSHI12")
            {
                save = true;
                if (d.Length != SaveTotal || I32(d, 20) != SaveTotal) throw new Exception("이 프로그램이 아는 PK 세이브가 아닙니다 (크기 " + d.Length + ").");
                int o = SaveHead;
                for (int k = 0; k < SaveIds.Length; k++) { r.Add(new Section { Id = SaveIds[k], Off = o, Size = SaveSizes[k] }); o += SaveSizes[k]; }
                return r;
            }
            if (d.Length > 16 && Encoding.ASCII.GetString(d, 0, 4) == "ILNK")
            {
                int n = I32(d, 4);
                if (n < 2 || n > 64 || 8 + 4 * n > d.Length) throw new Exception("파일 머리가 이상합니다.");
                int[] of = new int[n + 1];
                for (int k = 0; k < n; k++) of[k] = I32(d, 8 + 4 * k);
                of[n] = d.Length;
                for (int k = 0; k < n; k++) if (of[k] < 8 + 4 * n || of[k + 1] < of[k]) throw new Exception("파일 안의 위치표가 이상합니다.");
                if (of[1] - of[0] != 4 * (n - 1)) throw new Exception("삼국지12 PK 시나리오 파일이 아닙니다.");
                for (int k = 1; k < n; k++) r.Add(new Section { Id = I32(d, of[0] + 4 * (k - 1)), Off = of[k], Size = of[k + 1] - of[k] });
                return r;
            }
            throw new Exception("삼국지12 PK 시나리오나 세이브 파일이 아닙니다.");
        }

        public static Doc Open(string path, Codec cp, Doc baseData) { return Open(path, File.ReadAllBytes(path), cp, baseData); }
        public static Doc Open(string path, byte[] data, Codec cp, Doc baseData)
        {
            Doc x = new Doc();
            x.Path = path; x.Cp = cp;
            x.Disk = data;
            foreach (Section s in Layout(x.Disk, out x.IsSave)) { s.Plain = Crypt(x.Disk, s.Off, s.Size); s.Orig = (byte[])s.Plain.Clone(); x.Sec[s.Id] = s; }
            if (!x.Sec.ContainsKey(SecGen) || x.Sec[SecGen].Size != Rec * Count) throw new Exception("무장 자료를 찾지 못했습니다. PK 판 파일인지 확인해 주세요.");
            x.Gen = (byte[])x.Sec[SecGen].Plain.Clone();
            x.Orig = (byte[])x.Gen.Clone();
            for (int i = 0; i < Count; i++) { cp.Read(x.Gen, i * Rec + 4, 5, true); cp.Read(x.Gen, i * Rec + 9, 5, true); cp.Read(x.Gen, i * Rec + 0x27, 5, true); }
            Doc b = x.Sec.ContainsKey(0x98) ? x : baseData;
            x.Tab0 = b != null && b.Sec.ContainsKey(SecTech) ? b.Sec[SecTech].Plain : null;
            x.Names["특기"] = x.Table(b, 0x97, 136, 11);
            x.Names["병과"] = x.Table(b, 0x8b, 160, 11);
            x.Names["전법"] = x.Table(b, 0x98, 168, 11);
            x.Names["비책"] = x.Table(b, 0x8c, 140, 11);
            x.Names["관직"] = x.Table(b, 0x93, 104, 11);
            x.Names["도시"] = x.Table(x, 0x82, 248, 11);
            x.Names["시설"] = x.Table(b, 0x8e, 92, 11);
            x.Names["국호"] = x.Table(b, 0x90, 100, 11);
            x.Names["이민족"] = x.Table(x.Sec.ContainsKey(0xbb) ? x : b, 0xbb, 272, 7); if (x.Names["이민족"].Length < NT) x.Names["이민족"] = new string[] { "산적", "남만", "오환", "흉노", "산월", "저강" };
            x.Names["도시종류"] = x.Table(b, 0x84, 128, 9); x.Names["도시종류설명"] = x.Notes(b, 0x84, 128, 0x30, 48);
            if (x.Names["도시종류"].Length < 6) x.Names["도시종류"] = new string[] { "대도시", "농업도시", "상업도시", "학술도시", "통상도시", "의료도시" };   // 게임 폴더 없이 열었을 때
            x.Names["도시기술"] = x.Table(b, 0xa9, 224, 11); x.Names["도시기술설명"] = x.Notes(b, 0xa9, 224, 0x4c, 60); x.Names["도시기술조건"] = TechNeeds(b);
            x.Names["신분"] = new string[] { "미등장", "미발견", "재야", "일반", "포로", "사망" };
            x.Names["성별"] = new string[] { "남", "여" };
            x.Names["사인"] = new string[] { "자연사", "부자연사" };
            x.Names["등급"] = new string[] { "C", "B", "A", "S" };
            x.Names["용맹"] = new string[] { "0단계", "1단계", "2단계", "3단계" };
            x.Names["음성"] = "약자(남) 용장(남) 난폭(남) 위엄(남) 노장(남) 보통(남) 정중(남) 책사(남) 관리(남) 노회(남) 청초(여) 묘령(여) 용감(여) 요염(여) 유비 관우 장비 조조 손견 손책 손권 제갈량 여포 조운 장료 마초 주유 육손 강유 서서 곽가 사마의 하후돈 감녕 방통 가후 위연 원소 장각 동탁 허저 전위 서황 방덕 황충".Split(' ');
            x.BuildCorps();
            return x;
        }

        // 기술에 필요한 건물(앞 글자)과 그 도시에 있는 같은 건물의 레벨 합계. 예) 시2 병3 구2 (ANALYSIS.md 86절)
        static string[] TechNeeds(Doc src)
        {
            if (src == null || !src.Sec.ContainsKey(0xa9)) return new string[0];
            byte[] p = src.Sec[0xa9].Plain; string[] r = new string[p.Length / 224];
            for (int i = 0; i < r.Length; i++)
            {
                r[i] = "";
                for (int k = 0; k < 3; k++) { int kind = I32(p, i * 224 + 0x30 + 4 * k), lv = I32(p, i * 224 + 0x3c + 4 * k); if (kind >= 0 && kind < 8 && lv > 0) r[i] += (r[i] == "" ? "" : " ") + "시농병제계기구순"[kind] + lv; }
            }
            return r;
        }

        // 게임 자료에 들어 있는 설명 글
        string[] Notes(Doc src, int id, int rec, int off, int len)
        {
            if (src == null || !src.Sec.ContainsKey(id)) return new string[0];
            Section s = src.Sec[id]; string[] r = new string[s.Size / rec];
            for (int i = 0; i < r.Length; i++) r[i] = System.Text.RegularExpressions.Regex.Replace(Cp.Read(s.Plain, i * rec + off, len), "%\\d*d[^가-힣]*", "").Replace('\u3000', ' ').Trim();
            return r;
        }

        string[] Table(Doc src, int id, int rec, int len)
        {
            if (src == null || !src.Sec.ContainsKey(id)) return new string[0];
            Section s = src.Sec[id];
            string[] r = new string[s.Size / rec];
            for (int i = 0; i < r.Length; i++) r[i] = Cp.Read(s.Plain, i * rec + 4, len).Trim();
            return r;
        }

        static readonly Field FRuler = new Field("", "군주", 0, 7, 12, true, Kind.Num, null, 0, 0);
        static readonly Field CForce = new Field("", "세력", 0, 7, 7, true, Kind.Num, null, 0, 0);
        static readonly Field CChief = new Field("", "군단장", 0, 14, 12, true, Kind.Num, null, 0, 0);
        static readonly Field TGov = new Field("", "태수", 0x78, 7, 12, true, Kind.Num, null, 0, 0);
        public int[] ForceRuler = new int[0], CorpsForce = new int[0], CorpsChief = new int[0], CityGov = new int[0], CityCorps = new int[0];

        int[] Col(int id, int rec, Field f)
        {
            if (!Sec.ContainsKey(id)) return new int[0];
            int[] r = new int[Sec[id].Size / rec];
            for (int i = 0; i < r.Length; i++) r[i] = f.Get(Sec[id].Plain, i * rec);
            return r;
        }

        void BuildCorps()
        {
            ForceRuler = Col(0x87, 800, FRuler);
            CorpsForce = Col(0x85, 84, CForce);
            CorpsChief = Col(0x85, 84, CChief);
            CityGov = Col(0x82, 248, TGov);
            CityCorps = Col(0x82, 248, new Field("", "군단", 0x78, 0, 7, true, Kind.Num, null, 0, 0));
            string[] n = new string[CorpsForce.Length];
            for (int i = 0; i < n.Length; i++)
            {
                n[i] = "";
                int f = CorpsForce[i];
                if (CorpsChief[i] < 0 || f < 0 || f >= ForceRuler.Length || ForceRuler[f] < 0) continue;
                n[i] = CorpsChief[i] == ForceRuler[f] ? ForceName(f) : ForceName(f) + " · " + Name(CorpsChief[i]) + " 군단";
            }
            Names["군단"] = n;
        }

        public string ForceName(int f)
        {
            if (f < 0 || f >= ForceRuler.Length || ForceRuler[f] < 0) return "";
            return Name(ForceRuler[f]) + "군";
        }

        public int ForceOf(int i)
        {
            int c = Schema.ByKey["군단"].Get(Gen, i * Rec);
            return c >= 0 && c < CorpsForce.Length && Names["군단"][c] != "" ? CorpsForce[c] : -1;
        }

        public string Roles(int i)
        {
            List<string> r = new List<string>();
            for (int k = 0; k < ForceRuler.Length; k++) if (ForceRuler[k] == i) r.Add("군주");
            for (int k = 0; k < CorpsChief.Length; k++) if (CorpsChief[k] == i && Names["군단"][k] != "" && Array.IndexOf(ForceRuler, i) < 0) r.Add("군단장");
            for (int k = 0; k < CityGov.Length; k++) if (CityGov[k] == i) r.Add(Names["도시"][k] + " 태수");
            return string.Join(", ", r.ToArray());
        }

        // 무장 번호로 가른다: 1 신무장(1000~1149, 1150 부터는 시나리오가 쓴다), 2 발탁무장(750~785)
        public static int KindOf(int i) { return i >= 1000 && i < 1150 ? 1 : i >= 750 && i <= 785 ? 2 : 0; }

        public string Name(int i)
        {
            if (i < 0 || i >= Count) return "";
            return Cp.Read(Gen, i * Rec + 9, 5) + Cp.Read(Gen, i * Rec + 4, 5);
        }

        static readonly Field GFac = new Field("", "시설", 0xec, 0, 10, true, Kind.Num, null, 0, 0);

        public bool CityOwned(int city)
        {
            if (city < 0 || city >= CityCorps.Length) return false;
            int c = CityCorps[city];
            return c >= 0 && c < CorpsForce.Length && Names["군단"][c] != "";
        }

        public string CityLabel(int city)
        {
            return Names["도시"][city] + (CityOwned(city) ? "  —  " + Names["군단"][CityCorps[city]] : "  —  주인 없음");
        }

        public string Place(int i)
        {
            int at = Schema.ByKey["소재"].Get(Gen, i * Rec);
            if (at < 0) return "없음";
            if (at < Names["도시"].Length) return Names["도시"][at];
            int f = GFac.Get(Gen, i * Rec);
            if (f >= 0 && f / 12 < Names["도시"].Length) return Names["도시"][f / 12] + " (시설 근무)";
            return at < 100 ? (at >= TribeAt && at < TribeAt + NT ? TribeName(at - TribeAt) + " (이민족)" : "이민족 지역") : "출진·이동 중";
        }

        public string Show(Field f, int i)
        {
            int r = i * Rec;
            if (f.Kind == Kind.Text) return Cp.Read(Gen, r + f.Off, f.Width);
            int v = f.Get(Gen, r);
            if (f.Kind == Kind.Person) return v < 0 ? "없음" : Name(v);
            if (f.Key.StartsWith("특기")) return v != 0 ? "있음" : "없음";
            if (f.Key == "소재") return Place(i);
            if (f.Kind == Kind.List) return ListText(f, v);
            return v.ToString();
        }

        public string ListText(Field f, int v)
        {
            string[] n = Names[f.ListName];
            if (v == -1) return f.Key == "군단" ? "없음(무소속)" : "없음";
            if (v >= 0 && v < n.Length && n[v].Trim() != "") return n[v];
            return "이름 없는 값 " + v;
        }

        public string LabelOf(Field f)
        {
            if (f.Key.StartsWith("특기"))
            {
                int k = int.Parse(f.Key.Substring(2));
                return k < Names["특기"].Length ? Names["특기"][k] : f.Key;
            }
            return f.Label;
        }

        // 저장 전에 보여 줄 바뀐 내용
        public List<string> Diff()
        {
            List<string> r = new List<string>();
            for (int i = 0; i < Count; i++)
            {
                if (!Changed(i)) continue;
                List<string> p = new List<string>();
                byte[] now = Gen;
                foreach (Field f in Schema.All)
                {
                    bool same = true;
                    if (f.Kind == Kind.Text) { for (int k = 0; k < f.Width; k++) if (now[i * Rec + f.Off + k] != Orig[i * Rec + f.Off + k]) same = false; }
                    else same = f.Get(now, i * Rec) == f.Get(Orig, i * Rec);
                    if (same) continue;
                    string b = Show(f, i);
                    Gen = Orig; string a;
                    try { a = Show(f, i); } finally { Gen = now; }
                    p.Add(LabelOf(f) + " " + a + " → " + b);
                }
                r.Add(Name(i) + ": " + (p.Count == 0 ? "시설 배치 해제" : string.Join(", ", p.ToArray())));
            }
            return r;
        }

        public string Title { get { return Sec.ContainsKey(0x95) ? Cp.Read(Sec[0x95].Plain, 4, 21).Trim() : ""; } }

        public bool Changed(int i)
        {
            for (int k = i * Rec; k < (i + 1) * Rec; k++) if (Gen[k] != Orig[k]) return true;
            return false;
        }

        public int ChangedCount { get { int n = 0; for (int i = 0; i < Count; i++) if (Changed(i)) n++; return n; } }

        public static string ReadTitle(string path, Codec cp)
        {
            // 목록 표시용: 머리와 제목 구획만 읽는다
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] h = new byte[2048];
                int got = 0, r;
                while (got < h.Length && (r = f.Read(h, got, h.Length - got)) > 0) got += r;
                if (got < 1000) return null;
                int off;
                if (Encoding.ASCII.GetString(h, 0, 12) == "SANGOKUSHI12") { if (f.Length != SaveTotal) return null; off = SaveHead; }
                else if (Encoding.ASCII.GetString(h, 0, 4) == "ILNK") { int n = I32(h, 4); if (n < 15 || n > 17) return null; off = I32(h, 12); }
                else return null;
                if (off + 64 > got) return null;
                return cp.Read(Crypt(h, off, 64), 4, 21).Trim();
            }
        }

        public static string RunningGame()
        {
            foreach (Process p in Process.GetProcesses())
            {
                string n = p.ProcessName;
                if ((n.StartsWith("San12PK", StringComparison.OrdinalIgnoreCase) || n.StartsWith("San12WPK", StringComparison.OrdinalIgnoreCase))
                    && n.IndexOf("Launcher", StringComparison.OrdinalIgnoreCase) < 0) return n;
            }
            return null;
        }

        public static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public byte[] Build()
        {
            byte[] o = (byte[])Disk.Clone();
            Section s = Sec[SecGen];
            byte[] c = Crypt(Gen, 0, s.Size);
            Buffer.BlockCopy(c, 0, o, s.Off, s.Size);
            foreach (Section t in Sec.Values)
                if (t.Id != SecGen && !Same(t.Plain, t.Orig)) { byte[] e = Crypt(t.Plain, 0, t.Size); Buffer.BlockCopy(e, 0, o, t.Off, t.Size); }
            return o;
        }

        // ---------- 도시 기술 설명 표 (0xc2: 도시 40 x 12칸, 20B, 비트 12~19 = 기술 번호) ----------
        // 게임의 기술 설명 창은 도시의 기술 칸이 아니라 이 표를 본다. 시나리오에는 없고 공통 파일(Scenario0)에만 있어서,
        // 기술을 고친 시나리오에는 구획을 하나 더 넣는다. 게임은 공통 파일을 읽은 다음 시나리오에 든 구획을 번호대로 덮어 읽는다.
        const int SecTech = 0xc2, TT = 20;
        byte[] Tab0;                         // 공통 파일의 표
        byte[] Tab { get { byte[] t = Sec.ContainsKey(SecTech) ? Sec[SecTech].Plain : Tab0; return t != null && t.Length == NC * MaxTech * TT ? t : null; } }
        public bool TechOff(int c)
        {
            byte[] t = Tab; if (t == null || plainTech) return false;
            for (int k = 0; k < MaxTech; k++) if ((I32(t, (c * MaxTech + k) * TT) >> 12 & 0xff) != (I32(P(0x82), c * YR + 0x3c + 4 * k) & 0xff)) return true;
            return false;
        }
        public int TechOffs { get { int n = 0; for (int c = 0; c < NC; c++) if (TechOff(c)) n++; return n; } }

        // 저장할 내용: 고친 것 + 기술 설명 표 맞추기
        public byte[] BuildAll()
        {
            byte[] d = Build(); if (TechOffs == 0) return d;
            byte[] t = (byte[])Tab.Clone();
            for (int r = 0; r < NC * MaxTech; r++)
            {
                int w = I32(t, r * TT) & ~0xff000 | (I32(P(0x82), r / MaxTech * YR + 0x3c + 4 * (r % MaxTech)) & 0xff) << 12;
                Buffer.BlockCopy(BitConverter.GetBytes(w), 0, t, r * TT, 4);
            }
            byte[] e = Crypt(t, 0, t.Length);
            if (Sec.ContainsKey(SecTech)) { Buffer.BlockCopy(e, 0, d, Sec[SecTech].Off, e.Length); return d; }
            if (IsSave) throw new Exception("세이브에 도시 기술 설명 표가 없습니다.");
            return AddSection(d, SecTech, e);
        }

        // ILNK: "ILNK", 개수 n, 위치 n개(0번 = 번호 목록), 파일 크기, 번호 n-1개, 구획들. 구획을 맨 뒤에 붙인다
        static byte[] AddSection(byte[] d, int id, byte[] e)
        {
            int n = I32(d, 4), h = 12 + 4 * n;
            if (I32(d, 8) != h || I32(d, 8 + 4 * n) != d.Length || I32(d, 12) != h + 4 * (n - 1) || d.Length % 4 != 0) throw new Exception("시나리오 파일의 짜임이 아는 것과 다릅니다. 저장하지 않았습니다.");
            int[] w = new int[2 + (n + 1) + 1 + n]; int k = 0, all = d.Length + 8 + e.Length;
            w[k++] = I32(d, 0); w[k++] = n + 1; w[k++] = h + 4;
            for (int i = 1; i < n; i++) w[k++] = I32(d, 8 + 4 * i) + 8;
            w[k++] = d.Length + 8; w[k++] = all;
            for (int i = 0; i < n - 1; i++) w[k++] = I32(d, h + 4 * i);
            w[k++] = id;
            byte[] o = new byte[all]; int body = h + 4 * (n - 1);
            Buffer.BlockCopy(w, 0, o, 0, 4 * w.Length); Buffer.BlockCopy(d, body, o, 4 * w.Length, d.Length - body); Buffer.BlockCopy(e, 0, o, all - e.Length, e.Length);
            return o;
        }

        // 백업 폴더: <백업>\<윗폴더 이름_경로 표시>\<파일이름>\날짜_시간.bak
        public string BackupDir(string root)
        {
            string full = System.IO.Path.GetFullPath(Path);
            uint h = 2166136261;
            unchecked { foreach (char c in full.ToLowerInvariant()) h = (h ^ c) * 16777619; }
            return System.IO.Path.Combine(root, System.IO.Path.GetFileName(full) + "_" + h.ToString("x8"));
        }

        public string Backup(string root)
        {
            string dir = BackupDir(root);
            Directory.CreateDirectory(dir);
            File.WriteAllText(System.IO.Path.Combine(dir, "원래위치.txt"), Path, Encoding.UTF8);
            string t = DateTime.Now.ToString("yyyy-MM-dd_HHmmss"), p = System.IO.Path.Combine(dir, t + ".bak");
            for (int k = 2; File.Exists(p); k++) p = System.IO.Path.Combine(dir, t + "_" + k + ".bak");
            File.WriteAllBytes(p, Disk);
            if (!Same(File.ReadAllBytes(p), Disk)) throw new Exception("백업을 만들지 못했습니다. 저장하지 않았습니다.");
            return p;
        }

        void WriteDisk(byte[] data, string root)
        {
            string g = RunningGame();
            if (g != null) throw new Exception("게임이 켜져 있습니다 (" + g + "). 게임을 끄고 다시 저장해 주세요.");
            if (!Same(File.ReadAllBytes(Path), Disk)) throw new Exception("파일을 연 뒤에 다른 프로그램이 이 파일을 바꿨습니다. 파일을 다시 열어 주세요. 저장하지 않았습니다.");
            Allowed(delegate { Backup(root); });
            Swap(Path, data);
            Disk = data; Note(root, data);
        }

        // 옆에 새로 써서 확인한 다음 바꿔치기한다
        public static void Swap(string path, byte[] data) { Allowed(delegate { Swap0(path, data); }); }
        // 쓸 권한이 없는 폴더(Program Files 등)면 어떻게 하면 되는지 알려 준다
        public static void Allowed(Action a)
        {
            try { a(); } catch (UnauthorizedAccessException) { throw new Exception("이 폴더의 파일을 바꿀 권한이 없습니다. 저장하지 않았습니다.\n\n편집기를 닫고 «무장편집기.bat»을 마우스 오른쪽 단추로 눌러 «관리자 권한으로 실행»을 골라 주세요."); }
        }
        static void Swap0(string path, byte[] data)
        {
            FileAttributes a = File.GetAttributes(path);
            if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, a & ~FileAttributes.ReadOnly);
            string tmp = path + ".tmp_무장편집";
            try
            {
                File.WriteAllBytes(tmp, data);
                if (!Same(File.ReadAllBytes(tmp), data)) throw new Exception("쓴 내용이 다릅니다. 저장하지 않았습니다.");
                File.Replace(tmp, path, null);
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
                if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, a);
            }
        }

        public void Save(string root)
        {
            WriteDisk(BuildAll(), root);
            bool sv; foreach (Section s in Layout(Disk, out sv))
            {
                if (!Sec.ContainsKey(s.Id)) { s.Plain = Crypt(Disk, s.Off, s.Size); Sec[s.Id] = s; }
                else { Sec[s.Id].Off = s.Off; if (s.Id == SecTech) Sec[s.Id].Plain = Crypt(Disk, s.Off, s.Size); }
            }
            Orig = (byte[])Gen.Clone();
            foreach (Section t in Sec.Values) t.Orig = (byte[])t.Plain.Clone();
        }

        public void Restore(string bak, string root)
        {
            byte[] d = File.ReadAllBytes(bak);
            bool sv; Layout(d, out sv);
            if (sv != IsSave) throw new Exception("이 파일의 백업이 아닙니다.");
            WriteDisk(d, root);
        }
    }

    public static class Schema
    {
        public static List<Field> All = new List<Field>();
        public static Dictionary<string, Field> ByKey = new Dictionary<string, Field>();

        static void Add(string key, int off, int bit, int width, bool sg, Kind k, string list, int min, int max) { Add(key, key, off, bit, width, sg, k, list, min, max); }
        static void Add(string key, string label, int off, int bit, int width, bool sg, Kind k, string list, int min, int max)
        {
            Field f = new Field(key, label, off, bit, width, sg, k, list, min, max);
            All.Add(f); ByKey[key] = f;
        }

        static Schema()
        {
            Add("명", "이름", 0x04, 0, 5, false, Kind.Text, null, 0, 0);
            Add("성", 0x09, 0, 5, false, Kind.Text, null, 0, 0);
            Add("읽기", "읽기 칸", 0x0e, 0, 25, false, Kind.Text, null, 0, 0);
            Add("자", 0x27, 0, 5, false, Kind.Text, null, 0, 0);
            Add("성별", 0x3c, 0, 2, false, Kind.List, "성별", 0, 1);
            Add("얼굴", "얼굴 번호", 0x3c, 2, 12, false, Kind.Num, null, 0, 1999);
            Add("생년", 0x40, 0, 10, false, Kind.Num, null, 0, 1023);
            Add("등장년", 0x40, 10, 10, false, Kind.Num, null, 0, 1023);
            Add("몰년", 0x40, 20, 10, false, Kind.Num, null, 0, 1023);
            Add("사인", "죽는 원인", 0x40, 30, 2, false, Kind.List, "사인", 0, 1);
            Add("통솔", 0x44, 0, 8, false, Kind.Num, null, 0, 100);
            Add("무력", 0x45, 0, 8, false, Kind.Num, null, 0, 100);
            Add("지력", 0x46, 0, 8, false, Kind.Num, null, 0, 100);
            Add("정치", 0x47, 0, 8, false, Kind.Num, null, 0, 100);
            Add("병과", 0x48, 0, 8, false, Kind.List, "병과", 0, 255);
            Add("전법", 0x48, 8, 9, false, Kind.List, "전법", 0, 511);
            for (int i = 0; i < 20; i++) Add("특기" + i, 0x4c + 4 * i, 0, 32, true, Kind.Check, "특기", 0, 1);
            Add("용맹", 0x9c, 0, 3, false, Kind.List, "용맹", 0, 3);
            Add("관직", 0x9c, 3, 8, true, Kind.List, "관직", -1, 127);
            Add("신분", 0x9c, 11, 4, false, Kind.List, "신분", 0, 15);
            Add("상성", 0x9c, 15, 9, false, Kind.Num, null, 0, 150);
            Add("혈연", "혈연(시조)", 0xa0, 0, 12, false, Kind.Person, null, 0, 1499);
            Add("부친", 0xa0, 12, 12, true, Kind.Person, null, -1, 1499);
            Add("모친", 0xa4, 0, 12, true, Kind.Person, null, -1, 1499);
            for (int i = 0; i < 3; i++) Add("배우자" + (i + 1), "배우자 " + (i + 1), 0xa8 + 4 * i, 0, 32, true, Kind.Person, null, -1, 1499);
            Add("의형", "의형제", 0xb4, 0, 12, true, Kind.Person, null, -1, 1499);
            for (int i = 0; i < 5; i++) Add("친애" + (i + 1), "친애 " + (i + 1), 0xb8 + 4 * i, 0, 32, true, Kind.Person, null, -1, 1499);
            for (int i = 0; i < 5; i++) Add("혐오" + (i + 1), "혐오 " + (i + 1), 0xcc + 4 * i, 0, 32, true, Kind.Person, null, -1, 1499);
            Add("음성", 0xe0, 6, 7, false, Kind.List, "음성", 0, 127);
            Add("의리", 0xe0, 21, 4, false, Kind.Num, null, 0, 7);
            Add("충성", 0xe4, 0, 9, false, Kind.Num, null, 0, 255);
            Add("봉록", 0xe4, 9, 16, false, Kind.Num, null, 0, 65535);
            Add("군단", "소속", 0xe8, 10, 7, true, Kind.List, "군단", -1, 63);
            Add("소재", "있는 곳", 0xe8, 17, 13, true, Kind.List, "도시", -1, 4095);
            Add("등급", 0xec, 21, 3, false, Kind.List, "등급", 0, 7);
            Add("통솔성장", "통솔 성장", 0xf4, 0, 8, false, Kind.Num, null, 0, 255);
            Add("무력성장", "무력 성장", 0xf5, 0, 8, false, Kind.Num, null, 0, 255);
            Add("지력성장", "지력 성장", 0xf6, 0, 8, false, Kind.Num, null, 0, 255);
            Add("정치성장", "정치 성장", 0xf7, 0, 8, false, Kind.Num, null, 0, 255);
            for (int i = 0; i < 5; i++) Add("비책" + (i + 1), "비책 " + (i + 1), 0xfc + 4 * i, 0, 32, true, Kind.List, "비책", -1, 254);
        }
    }
}
