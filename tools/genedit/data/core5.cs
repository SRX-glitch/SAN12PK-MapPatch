// 삼국지12 PK 편집기 — 보물 자료 (ANALYSIS.md 84절)
using System;
using System.Collections.Generic;

namespace GenEdit
{
    public partial class Doc
    {
        // 보물 0x8f: 76바이트 x 300. 보물은 무장, 세력 창고, 도시, «게임에 안 나옴» 가운데 한 곳에만 있다
        public const int NI = 300, IR = 76, INameLen = 13, ITextOff = 0x11, ITextLen = 29;
        public static readonly string[] ItemKinds = { "명마", "검", "도", "대도", "모", "극", "부", "편", "타격", "암기", "궁", "병서", "정서", "사서", "경서", "논문", "의서", "기서", "지도", "장식", "약", "보물", "옥새" };
        public static readonly string[] ItemEffects = { "통솔", "무력", "지력", "정치", "퇴각 확실", "명성", "수명 연장" };
        public static readonly Field IKind = N("종류", 0x30, 0, 6, true, 0, 22), IEff = N("효과", 0x30, 6, 4, true, -1, 6), IVal = N("효과 값", 0x30, 10, 11, true, 0, 1000), ISkill = N("특기", 0x30, 21, 9, true, -1, 19), IWorth = N("가치", 0x34, 0, 8, false, 0, 100);
        public static readonly Field IPic = N("그림", 0x38, 22, 10, false, 0, 1023);
        static readonly Field INo = N("번호", 0, 0, 10, false, 0, 299), IForce = N("소유 세력", 0x34, 17, 7, true, -1, 39), IGen = N("소유 무장", 0x38, 0, 12, true, -1, 1499), ICity = N("도시", 0x38, 12, 7, true, -1, 39), IState = N("상태", 0x38, 19, 3, false, 0, 2);

        public bool HasItems { get { return Sec.ContainsKey(0x8f) && Sec[0x8f].Plain.Length >= NI * IR; } }
        int IG(int i, Field f) { return f.Get(P(0x8f), i * IR); }
        void IP(int i, Field f, int v) { f.Set(P(0x8f), i * IR, v); }
        public int ItemGet(int i, Field f) { return IG(i, f); }
        public string ItemName(int i) { return Cp.Read(P(0x8f), i * IR + 4, INameLen).Trim(); }
        public string ItemText(int i) { return Cp.Read(P(0x8f), i * IR + ITextOff, ITextLen).Trim(); }
        public bool ItemUsed(int i) { return ItemName(i) != ""; }
        public int ItemGen(int i) { return IG(i, IGen); }
        public int ItemForce(int i) { return IG(i, IForce); }
        public int ItemCity(int i) { return IG(i, ICity); }
        // 0 무장, 1 세력 창고, 2 도시에 숨겨짐, 3 게임에 안 나옴
        public int ItemWhere(int i) { return ItemGen(i) >= 0 ? 0 : IG(i, IState) == 2 ? 3 : ItemForce(i) >= 0 ? 1 : ItemCity(i) >= 0 ? 2 : 3; }
        public static readonly string[] Wheres = { "무장", "세력 창고", "도시에 숨겨짐", "게임에 안 나옴" };
        public string ItemPlace(int i)
        {
            int w = ItemWhere(i), g = ItemGen(i);
            if (w == 0) return Name(g) + " (" + (ForceOf(g) >= 0 ? ForceName(ForceOf(g)) : Show(Schema.ByKey["신분"], g)) + ")";
            if (w == 1) return ForceUsed(ItemForce(i)) ? ForceName(ItemForce(i)) : "없는 세력";
            return w == 2 ? Names["도시"][ItemCity(i)] : "";
        }
        public string SkillName(int v) { string[] n = Names["특기"]; return v < 0 ? "없음" : v < n.Length && n[v].Trim() != "" ? n[v] : v + "번"; }
        public static bool Counts(int eff) { return (eff >= 0 && eff <= 3) || eff == 5; }              // 효과 값을 쓰는 효과
        public string ItemEffect(int i) { return EffText(IG(i, IEff), IG(i, IVal)); }
        static string EffText(int e, int v)
        {
            return e < 0 ? "없음" : e >= ItemEffects.Length ? e + "번" : ItemEffects[e] + (Counts(e) ? " +" + v : "");
        }
        // 게임이 쓰는 규칙(0x5c9be0): 재야·일반·포로가 가지면 1, 아직 안 나온 무장이면 0
        int StateFor(int gen) { int s = G(gen, "신분"); return s >= 2 && s <= 4 ? 1 : 0; }

        public string ItemGenBlock(int g)
        {
            if (g < 0 || g >= 1300 || Name(g).Trim() == "" || G(g, "신분") > 5) return "보물을 가질 수 없는 인물입니다.";
            return G(g, "신분") == 5 ? "사망한 무장입니다." : null;
        }
        void ItemPut(int i, int where, int v)
        {
            IP(i, IGen, where == 0 ? v : -1); IP(i, IForce, where == 1 ? v : -1); IP(i, ICity, where == 2 ? v : -1);
            IP(i, IState, where == 0 ? StateFor(v) : where == 1 ? 1 : where == 2 ? 0 : 2);
        }
        public void MoveItems(List<int> items, int where, int v)
        {
            if (!HasItems) throw new Exception("이 파일에는 보물 자료가 없습니다.");
            if (where < 0 || where > 3) throw new Exception("보물을 둘 곳이 잘못되었습니다."); if (items.Count == 0) throw new Exception("보물을 먼저 골라 주세요.");
            if (where == 0) { string no = ItemGenBlock(v); if (no != null) throw new Exception((v >= 0 && v < Count ? Name(v) + ": " : "") + no); }
            if (where == 1 && !ForceUsed(v)) throw new Exception("세력을 골라 주세요."); if (where == 2 && (v < 0 || v >= NC)) throw new Exception("도시를 골라 주세요.");
            foreach (int i in items) if (i < 0 || i >= NI || !ItemUsed(i)) throw new Exception("비어 있는 보물 자리입니다.");
            All(delegate { foreach (int i in items) ItemPut(i, where, v); });
        }
        public void EditItem(int i, string name, int kind, int eff, int val, int skill, int worth) { EditItem(i, name, kind, eff, val, skill, worth, ItemText(i)); }
        public void EditItem(int i, string name, int kind, int eff, int val, int skill, int worth, string text)
        {
            if (!HasItems) throw new Exception("이 파일에는 보물 자료가 없습니다."); if (i < 0 || i >= NI || !ItemUsed(i)) throw new Exception("비어 있는 보물 자리입니다.");
            name = (name ?? "").Trim(); if (name == "") throw new Exception("보물 이름을 적어 주세요."); byte[] n = name == ItemName(i) ? null : Cp.Write(name, INameLen, "보물 이름"); text = (text ?? "").Trim(); byte[] tx = text == ItemText(i) ? null : Cp.Write(text, ITextLen, "설명 글");
            int[] v = { kind, eff, val, skill, worth }; Field[] f = { IKind, IEff, IVal, ISkill, IWorth };
            for (int k = 0; k < f.Length; k++) if (v[k] != IG(i, f[k]) && (v[k] < f[k].Min || v[k] > f[k].Max)) throw new Exception(f[k].Label + ": " + f[k].Min + "~" + f[k].Max + " 사이로 적어 주세요.");
            All(delegate { if (n != null) Buffer.BlockCopy(n, 0, P(0x8f), i * IR + 4, INameLen); if (tx != null) Buffer.BlockCopy(tx, 0, P(0x8f), i * IR + ITextOff, ITextLen); for (int k = 0; k < f.Length; k++) if (v[k] != IG(i, f[k])) IP(i, f[k], v[k]); });
        }
        public List<int> ItemsOf(int gen) { List<int> r = new List<int>(); if (HasItems) for (int i = 0; i < NI; i++) if (ItemGen(i) == gen && ItemUsed(i)) r.Add(i); return r; }

        // 무장이나 세력을 고칠 때 보물도 맞춘다. 처음부터 규칙과 달랐던 보물은 건드리지 않는다.
        // 표시 값: 무장이 가진 것 0, 세력 창고 = 그 군주가 있던 도시 + 1, 그 밖에는 -1
        int[] ItemsOk()
        {
            int[] r = new int[NI]; bool h = HasItems;
            for (int i = 0; i < NI; i++)
            {
                r[i] = -1; if (!h || !ItemUsed(i)) continue; int w = ItemWhere(i), g = ItemGen(i), f = ItemForce(i);
                if (w == 0 && g < Count && IG(i, IState) == StateFor(g)) r[i] = 0;
                if (w == 1 && ForceUsed(f)) { int c = G(ForceRuler[f], "소재"); List<int> l = Cities(f); r[i] = 1 + (l.Contains(c) ? c : l.Count > 0 ? l[0] : 0); }
            }
            return r;
        }
        // 세력이 없어지면 창고의 보물은 군주가 있던 도시의 새 주인에게 가고, 주인이 없으면 그 도시에 숨겨진다
        void SyncItems(int[] ok)
        {
            if (!HasItems) return;
            for (int i = 0; i < NI; i++)
            {
                if (ok[i] < 0) continue; int w = ItemWhere(i);
                if (w == 0) { int s = StateFor(ItemGen(i)); if (IG(i, IState) != s) IP(i, IState, s); }
                else if (w == 1 && ok[i] > 0 && !ForceUsed(ItemForce(i))) { int c = ok[i] - 1, f = CityForce(c); if (f >= 0) ItemPut(i, 1, f); else ItemPut(i, 2, c); }
            }
        }
        string ItemAt(int i) { int w = ItemWhere(i); return w == 3 ? Wheres[3] : ItemPlace(i) + (w == 1 ? " 창고" : w == 2 ? "에 숨겨짐" : ""); }
        void DiffItems(Doc o, List<string> r)
        {
            if (!HasItems || !o.HasItems || Same(P(0x8f), o.P(0x8f))) return;
            for (int i = 0; i < NI; i++)
            {
                List<string> p = new List<string>(); if (ItemName(i) != o.ItemName(i)) p.Add("이름 " + o.ItemName(i) + " → " + ItemName(i));
                if (!o.ItemUsed(i) && ItemUsed(i)) { r.Add("새 보물: " + ItemName(i) + " (" + ItemAt(i) + ")"); continue; } if (ItemText(i) != o.ItemText(i)) p.Add("설명 " + o.ItemText(i) + " → " + ItemText(i));
                if (ItemWhere(i) != o.ItemWhere(i) || ItemGen(i) != o.ItemGen(i) || ItemForce(i) != o.ItemForce(i) || ItemCity(i) != o.ItemCity(i)) p.Add("있는 곳 " + o.ItemAt(i) + " → " + ItemAt(i));
                if (IG(i, IKind) != o.IG(i, IKind)) p.Add("종류 " + KindName(o.IG(i, IKind)) + " → " + KindName(IG(i, IKind)));
                if (o.ItemEffect(i) != ItemEffect(i)) p.Add("효과 " + o.ItemEffect(i) + " → " + ItemEffect(i)); else if (IG(i, IVal) != o.IG(i, IVal)) p.Add("효과 값 " + o.IG(i, IVal) + " → " + IG(i, IVal));
                if (IG(i, ISkill) != o.IG(i, ISkill)) p.Add("특기 " + SkillName(o.IG(i, ISkill)) + " → " + SkillName(IG(i, ISkill)));
                if (IG(i, IWorth) != o.IG(i, IWorth)) p.Add("가치 " + o.IG(i, IWorth) + " → " + IG(i, IWorth));
                if (p.Count > 0) r.Add("보물 " + ItemName(i) + ": " + string.Join(", ", p.ToArray()));
            }
        }
        public static string KindName(int k) { return k >= 0 && k < ItemKinds.Length ? ItemKinds[k] : k + "번"; }
    }
}
