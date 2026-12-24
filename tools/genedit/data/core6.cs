// 삼국지12 PK 편집기 — 다른 파일의 보물·무장 자료 가져오기 (ANALYSIS.md 85절)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GenEdit
{
    // 자료를 꺼내 올 파일. SceItemData(보물 300개) · SceCharData(무장 1500명) · MakeItemData(게임에서 등록한 보물 50개) · 시나리오 · 세이브
    public class Pack
    {
        public string Path; public byte[] Items, Gens; public bool Made;      // Made: 등록한 보물. 번호를 그대로 쓰지 않고 빈자리에 넣는다
        public static Pack Load(string path)
        {
            byte[] d = File.ReadAllBytes(path); Pack p = new Pack { Path = path }; int ni = Doc.NI * Doc.IR, ng = Doc.Count * Doc.Rec;
            if (d.Length == 8 + ni) p.Items = Cut(d, 8, ni);
            else if (d.Length == 8 + ng) p.Gens = Cut(d, 8, ng);
            else if (d.Length >= 20 + 50 * Doc.IR && Encoding.ASCII.GetString(d, 0, 13) == "SAN12MAKEITEM") { p.Made = true; p.Items = new byte[ni]; Buffer.BlockCopy(d, 20, p.Items, 250 * Doc.IR, 50 * Doc.IR); }
            else { bool sv; foreach (Section s in Doc.Layout(d, out sv)) { if (s.Id == 0x8f && s.Size == ni) p.Items = Doc.Crypt(d, s.Off, s.Size); if (s.Id == Doc.SecGen && s.Size == ng) p.Gens = Doc.Crypt(d, s.Off, s.Size); } }
            if (p.Items == null && p.Gens == null) throw new Exception("보물이나 무장 자료가 들어 있지 않은 파일입니다."); return p;
        }
        static byte[] Cut(byte[] d, int o, int n) { byte[] r = new byte[n]; Buffer.BlockCopy(d, o, r, 0, n); return r; }
    }

    // 가져올 것 한 줄. How: 0 내용 바꾸기, 1 새로 추가, 2 다른 것이 있는 자리에 덮어쓰기, 3 가져올 수 없음
    public class PackRow { public int From, To, How; public string Name, Note; }

    public partial class Doc
    {
        static readonly Field[] ItemBody = { IKind, IEff, IVal, ISkill, IWorth, N("그림", 0x38, 22, 10, false, 0, 1023) };
        string PName(byte[] b, int i) { return (Cp.Read(b, i * Rec + 9, 5) + Cp.Read(b, i * Rec + 4, 5)).Trim(); }
        string Vals(byte[] a, byte[] b, int i, int k)      // 보물 내용이 어떻게 달라지는지
        {
            List<string> p = new List<string>(); Func<byte[], int, Field, int> v = delegate(byte[] z, int n, Field f) { return f.Get(z, n * IR); };
            if (v(a, i, IKind) != v(b, k, IKind)) p.Add("종류 " + KindName(v(a, i, IKind)) + "→" + KindName(v(b, k, IKind)));
            if (v(a, i, IEff) != v(b, k, IEff) || v(a, i, IVal) != v(b, k, IVal)) p.Add("효과 " + EffText(v(a, i, IEff), v(a, i, IVal)) + "→" + EffText(v(b, k, IEff), v(b, k, IVal)));
            if (v(a, i, ISkill) != v(b, k, ISkill)) p.Add("특기 " + SkillName(v(a, i, ISkill)) + "→" + SkillName(v(b, k, ISkill)));
            if (v(a, i, IWorth) != v(b, k, IWorth)) p.Add("가치 " + v(a, i, IWorth) + "→" + v(b, k, IWorth)); if (v(a, i, ItemBody[5]) != v(b, k, ItemBody[5])) p.Add("그림"); return string.Join(", ", p.ToArray());
        }

        // same = 이미 똑같아서 목록에 넣지 않은 수
        public List<PackRow> PlanItems(Pack p, bool body, bool text, out int same)
        {
            List<PackRow> r = new List<PackRow>(); same = 0; if (p.Items == null || !HasItems) return r; byte[] a = P(0x8f), b = p.Items; Dictionary<string, int> have = new Dictionary<string, int>(); List<int> free = new List<int>();
            for (int i = 205; i < NI; i++) if (ItemUsed(i)) { if (!have.ContainsKey(ItemName(i))) have[ItemName(i)] = i; } else if (i < 250) free.Add(i);
            for (int k = 0; k < NI; k++)
            {
                string n = Cp.Read(b, k * IR + 4, INameLen).Trim(); if (n == "") continue; PackRow w = new PackRow { From = k, To = k, Name = n }; int h; string now = ItemName(k);
                if (p.Made || k >= 250) { if (have.TryGetValue(n, out h)) w.To = h; else if (free.Count > 0) { w.To = free[0]; free.RemoveAt(0); w.How = 1; } else { w.How = 3; w.Note = "빈자리가 없습니다."; r.Add(w); continue; } }
                else if (now == "") w.How = 1; else if (now != n && k >= 205) { w.How = 2; w.Note = "지금 있는 " + now + "을(를) 덮어씁니다."; }
                free.Remove(w.To); string tx = Cp.Read(b, k * IR + ITextOff, ITextLen).Trim();
                if (w.How == 1) w.Note = EffText(IEff.Get(b, k * IR), IVal.Get(b, k * IR)) + (tx == "" ? "" : ", " + tx);
                if (w.How == 0)
                {
                    List<string> c = new List<string>(); if (body) { if (now != n && w.To == k) c.Add("이름 " + now + "→" + n); string v = Vals(a, b, w.To, k); if (v != "") c.Add(v); }
                    if (text && ItemText(w.To) != tx) c.Add("설명 " + ItemText(w.To) + "→" + tx); if (c.Count == 0) { same++; continue; } w.Note = string.Join(", ", c.ToArray());
                }
                r.Add(w);
            }
            return r;
        }
        // where: 새로 넣는 보물을 0 자료에 적힌 도시에 숨긴다, 1 게임에 안 나오게 둔다
        public void ImportItems(Pack p, List<PackRow> rows, bool body, bool text, int where)
        {
            if (rows.Count == 0) throw new Exception("가져올 보물을 체크해 주세요."); byte[] b = p.Items;
            All(delegate
            {
                byte[] a = P(0x8f);
                foreach (PackRow w in rows)
                {
                    int o = w.To * IR, s = w.From * IR; if (w.How == 3) throw new Exception(w.Name + ": " + w.Note);
                    if (w.How == 0)
                    {
                        if (body) { if (ItemName(w.To) != w.Name) Buffer.BlockCopy(b, s + 4, a, o + 4, INameLen); foreach (Field f in ItemBody) f.Set(a, o, f.Get(b, s)); }
                        if (text && ItemText(w.To) != Cp.Read(b, s + ITextOff, ITextLen).Trim()) Buffer.BlockCopy(b, s + ITextOff, a, o + ITextOff, ITextLen); continue;
                    }
                    int at = ItemWhere(w.To), g = ItemGen(w.To), fo = ItemForce(w.To), ci = ItemCity(w.To); Buffer.BlockCopy(b, s, a, o, IR); INo.Set(a, o, w.To);
                    if (w.How == 2) { ItemPut(w.To, at, at == 0 ? g : at == 1 ? fo : ci); continue; }
                    int c = ICity.Get(b, s); if (where == 0 && c >= 0 && c < NC) ItemPut(w.To, 2, c); else ItemPut(w.To, 3, -1);
                }
            });
        }

        // ---------- 무장 ----------
        public static readonly string[] GenParts = { "읽기 칸", "능력·특기", "생몰년", "인물 관계", "이름·얼굴" };
        static bool InPart(int part, string k)
        {
            if (part == 0) return k == "읽기"; if (part == 2) return k == "생년" || k == "등장년" || k == "몰년" || k == "사인";
            if (part == 1) return k == "통솔" || k == "무력" || k == "지력" || k == "정치" || k == "병과" || k == "전법" || k == "용맹" || k == "등급" || k.StartsWith("특기") || k.StartsWith("비책");
            if (part == 3) return k == "혈연" || k == "부친" || k == "모친" || k == "의형" || k.StartsWith("배우자") || k.StartsWith("친애") || k.StartsWith("혐오");
            return k == "성" || k == "명" || k == "자" || k == "성별" || k == "얼굴" || k == "상성" || k == "의리" || k == "음성";
        }
        static List<Field> PartFields(bool[] part) { List<Field> r = new List<Field>(); foreach (Field f in Schema.All) for (int k = 0; k < part.Length; k++) if (part[k] && InPart(k, f.Key)) r.Add(f); return r; }
        // 가져올 자료가 가리키는 인물이 이 파일에 없으면 그 관계는 가져오지 않는다
        bool Takes(Field f, byte[] b, int i, ICollection<int> coming)
        {
            if (f.Kind == Kind.Text) return Cp.Read(b, i * Rec + f.Off, f.Width) != Cp.Read(Gen, i * Rec + f.Off, f.Width);
            int v = f.Get(b, i * Rec); if (v == f.Get(Gen, i * Rec)) return false; return f.Kind != Kind.Person || v < 0 || v == i || (v < Count && (Name(v).Trim() != "" || (coming != null && coming.Contains(v))));
        }
        string GenNote(Pack p, int i, List<Field> fs)
        {
            List<string> c = new List<string>(); int more = 0; byte[] b = p.Gens;
            foreach (Field f in fs)
            {
                if (!Takes(f, b, i, null)) continue; if (c.Count >= 5) { more++; continue; }
                if (f.Kind == Kind.Text) c.Add(f.Label + " " + Cp.Read(Gen, i * Rec + f.Off, f.Width) + "→" + Cp.Read(b, i * Rec + f.Off, f.Width));
                else { int v = f.Get(Gen, i * Rec), n = f.Get(b, i * Rec); Func<int, string> t = delegate(int x) { return f.Kind == Kind.Person ? (x < 0 || x >= Count ? "없음" : Name(x)) : f.Kind == Kind.List || f.Kind == Kind.Check ? ListText(f, x) : x.ToString(); }; c.Add(f.Key.StartsWith("특기") ? LabelOf(f) + (n != 0 ? " 켜기" : " 끄기") : LabelOf(f) + " " + t(v) + "→" + t(n)); }
            }
            return string.Join(", ", c.ToArray()) + (more > 0 ? " 외 " + more + "칸" : "");
        }
        public List<PackRow> PlanGens(Pack p, bool[] part, out int same)
        {
            List<PackRow> r = new List<PackRow>(); same = 0; if (p.Gens == null) return r; List<Field> fs = PartFields(part); Field yb = Schema.ByKey["생년"], fa = Schema.ByKey["얼굴"], ya = Schema.ByKey["등장년"]; byte[] b = p.Gens;
            for (int i = 0; i < Count; i++)
            {
                string n = PName(b, i), now = Name(i).Trim(); if (n == "") continue; PackRow w = new PackRow { From = i, To = i, Name = n };
                if (now == "")
                {
                    w.How = 1; w.Note = "통솔 " + b[i * Rec + 0x44] + ", 무력 " + b[i * Rec + 0x45] + ", 지력 " + b[i * Rec + 0x46] + ", 정치 " + b[i * Rec + 0x47] + ", 등장년 " + ya.Get(b, i * Rec);
                    if (IsSave) { w.How = 3; w.Note = "새 무장은 시나리오에만 넣을 수 있습니다."; } else if (KindOf(i) == 1) { w.How = 3; w.Note = "게임에서 등록한 신무장이 쓰는 자리입니다."; } else if (i >= 1300) { w.How = 3; w.Note = "게임이 따로 쓰는 자리입니다."; }
                }
                else if (now != n && (yb.Get(b, i * Rec) != yb.Get(Gen, i * Rec) || fa.Get(b, i * Rec) != fa.Get(Gen, i * Rec))) { w.How = 3; w.Note = "이 번호에는 다른 무장(" + now + ")이 있습니다."; }
                else { w.Note = GenNote(p, i, fs); if (w.Note == "") { same++; continue; } }
                r.Add(w);
            }
            return r;
        }
        public void ImportGens(Pack p, List<PackRow> rows, bool[] part)
        {
            if (rows.Count == 0) throw new Exception("가져올 무장을 체크해 주세요."); List<Field> fs = PartFields(part), ties = PartFields(new bool[] { false, false, false, true, false }); byte[] b = p.Gens; List<int> add = new List<int>(); foreach (PackRow w in rows) { if (w.How == 3) throw new Exception(w.Name + ": " + w.Note); if (w.How == 1) add.Add(w.To); }
            All(delegate
            {
                foreach (PackRow w in rows)
                {
                    int i = w.To, o = i * Rec;
                    if (w.How == 0)
                    {
                        List<Field> go = new List<Field>(); foreach (Field f in fs) if (Takes(f, b, i, add)) go.Add(f);
                        foreach (Field f in go) if (f.Kind == Kind.Text) Buffer.BlockCopy(b, o + f.Off, Gen, o + f.Off, f.Width); else f.Set(Gen, o, f.Get(b, o)); continue;
                    }
                    byte[] old = new byte[4]; Buffer.BlockCopy(Gen, o, old, 0, 4); Buffer.BlockCopy(b, o, Gen, o, Rec); Buffer.BlockCopy(old, 0, Gen, o, 4);
                    int c = G(i, "소재"), y = Year; bool later = G(i, "등장년") > y, dead = !later && G(i, "몰년") <= y; if (c < 0 || c > 69 || (c >= NC && (c < 64 || !later))) c = 0; int tr = later ? GTribe.Get(Gen, o) : -1; if (tr >= NT) tr = -1;
                    Free(i, c); Put(i, "신분", later ? 0 : dead ? 5 : 1); Put(i, "봉록", 0); GRefuse.Set(Gen, o, -1); GTribe.Set(Gen, o, tr);
                }
                foreach (int i in add) foreach (Field f in ties) { int v = f.Get(Gen, i * Rec); if (v >= Count || (v >= 0 && Name(v).Trim() == "")) f.Set(Gen, i * Rec, f.Key == "혈연" ? i : -1); }
            });
        }
    }
}
