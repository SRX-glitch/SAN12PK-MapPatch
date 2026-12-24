// 삼국지12 PK 편집기 — 이민족(산적·남만·오환·흉노·산월·저강)
// 근거: ANALYSIS.md 83절. 이민족 무장 = 신분 일반, 군단 없음, 이민족 표시 = 번호, 있는 곳 = 64 + 번호. 앞으로 나올 무장은 신분만 미등장이고 1월에 게임이 넣는다(0x6cea20)
using System;
using System.Collections.Generic;

namespace GenEdit
{
    public partial class Doc
    {
        public const int NT = 6, TribeAt = 64;
        static readonly Field TRuler = N("우두머리", 0, 7, 12, true, -1, 1499), TChief = N("군단장", 0, 14, 12, true, -1, 1499), THead = N("지역 우두머리", 0x90, 7, 12, true, -1, 1499), GWarn = N("", 0xec, 10, 1, false, 0, 1);
        public static readonly Field TGold = N("금", 4, 0, 32, true, 0, 10000000), TFood = N("병량", 8, 0, 32, true, 0, 10000000);
        const int TR = 800, TB = 64, TH = 272;

        public bool HasTribes { get { return Sec.ContainsKey(0xb8) && Sec.ContainsKey(0xbd) && Sec[0xb8].Size >= NT * TR && Sec[0xbd].Size >= NT * TB; } }
        public string TribeName(int t) { string[] n = Names["이민족"]; return t >= 0 && t < n.Length && n[t] != "" ? n[t] : "이민족 " + (t + 1); }
        public int TribeRuler(int t) { return TRuler.Get(P(0xb8), t * TR); }
        public int TribeStock(int t, Field f) { return f.Get(P(0xbd), t * TB); }
        public void SetTribeStock(int t, Field f, int v) { if (v < 0 || v > f.Max) throw new Exception(f.Label + "은 0~" + f.Max + " 입니다."); f.Set(P(0xbd), t * TB, v); }
        // 지금 이민족에 속한 무장이면 그 번호, 아니면 -1
        public int TribeOf(int i) { if (G(i, "신분") != 3 || G(i, "군단") >= 0) return -1; int t = GTribe.Get(Gen, i * Rec); return t >= 0 && t < NT ? t : -1; }
        // 앞으로 이민족으로 나올 무장이면 그 번호. 게임은 0~1299번만 본다
        public int TribeNext(int i) { return i < 1300 && G(i, "신분") == 0 && Tribal(i) ? G(i, "소재") - TribeAt : -1; }
        public bool TribeOut(int i) { return TribeOf(i) >= 0 && G(i, "소재") != TribeAt + TribeOf(i); }
        public List<int> TribeMembers(int t, bool next) { List<int> r = new List<int>(); for (int i = 0; i < Count; i++) if ((next ? TribeNext(i) : TribeOf(i)) == t && Name(i).Trim() != "") r.Add(i); return r; }
        bool IsTribeRuler(int i) { if (HasTribes) for (int t = 0; t < NT; t++) if (TribeRuler(t) == i) return true; return false; }

        // 넣을 수 없으면 까닭. later = 앞으로 등장할 때 들어가게
        public string TribeBlock(int i, bool later)
        {
            if (i >= 1300 || Name(i).Trim() == "") return "이름만 쓰이는 인물입니다."; if (IsTribeRuler(i)) return "이민족의 우두머리입니다. 먼저 다른 무장을 우두머리로 정해 주세요.";
            if (later) return CanJoin(i) ? null : "이미 어느 세력에 있거나 사망한 무장이라 앞으로 나올 무장으로 돌릴 수 없습니다.";
            if (IsRuler(i)) return "군주입니다."; if (IsChief(i)) return "군단장입니다."; if (TribeOf(i) >= 0) return TribeOut(i) ? "출진 중입니다." : null; return MoveBlock(i);
        }
        // year = 0 이면 지금부터, 아니면 그해 1월에 등장
        public void TribeAdd(int t, List<int> who, int year, bool life)
        {
            if (!HasTribes || t < 0 || t >= NT) throw new Exception("이 파일에는 이민족 자료가 없습니다."); bool later = year != 0; if (later && (year <= Year || year > LastYear - 3)) throw new Exception("등장하는 해는 " + (Year + 1) + "년부터 " + (LastYear - 3) + "년까지 정할 수 있습니다.");
            foreach (int i in who) { string no = TribeBlock(i, later); if (no != null) throw new Exception(Name(i) + ": " + no); }
            All(delegate
            {
                List<int> old = new List<int>();
                foreach (int i in who)
                {
                    int st = G(i, "신분"), at = G(i, "소재"), r = i * Rec; if (!later && TribeOf(i) == t) continue;
                    if (later)
                    {
                        if (life) { int b, m; JoinLife(i, year, out b, out m); Put(i, "생년", b); Put(i, "몰년", m); }
                        else if (year > G(i, "몰년") || year <= G(i, "생년")) throw new Exception(Name(i) + ": 그해에는 살아 있지 않습니다. «수명도 자동으로 맞추기»를 켜 주세요.");
                        Put(i, "신분", 0); Put(i, "등장년", year); Put(i, "충성", 0);
                    }
                    else
                    {
                        if (st == 3 && at >= 0 && at < NC && !old.Contains(at)) old.Add(at);
                        if (st == 0 || st == 5) { int y = Year; if (G(i, "등장년") > y) Put(i, "등장년", y); if (G(i, "생년") >= y) Put(i, "생년", Math.Max(0, y - 15)); if (G(i, "몰년") <= y) Put(i, "몰년", y + 20); }
                        Put(i, "신분", 3); Put(i, "충성", 100); GJoin.Set(Gen, r, Year); GRefuse.Set(Gen, r, -1); GWarn.Set(Gen, r, 0);
                    }
                    Put(i, "소재", TribeAt + t); Put(i, "군단", -1); Put(i, "봉록", 0); Put(i, "관직", -1); GFac.Set(Gen, r, -1); GTribe.Set(Gen, r, t);
                }
                BuildCorps(); if (!IsSave) foreach (int c in old) FixGov(c);
            });
        }
        // 이민족에서 뺀다: 있던 무장은 그 도시의 재야, 앞으로 나올 무장은 그 도시에서 등장
        public void TribeFree(List<int> who, int city)
        {
            if (city < 0 || city >= NC) throw new Exception("없는 도시입니다.");
            foreach (int i in who)
            {
                if (TribeOf(i) < 0 && TribeNext(i) < 0) throw new Exception(Name(i) + ": 이민족의 무장이 아닙니다."); if (i >= 1300) throw new Exception(Name(i) + ": 게임이 쓰는 이름뿐인 무장이라 뺄 수 없습니다.");
                if (IsTribeRuler(i)) throw new Exception(Name(i) + ": 우두머리는 뺄 수 없습니다. 먼저 다른 무장을 우두머리로 정해 주세요."); if (TribeOut(i)) throw new Exception(Name(i) + ": 출진 중인 무장은 뺄 수 없습니다.");
            }
            All(delegate { foreach (int i in who) if (TribeOf(i) >= 0) Free(i, city); else { Put(i, "소재", city); GTribe.Set(Gen, i * Rec, -1); } });
        }
        public void TribeSetRuler(int t, int who)
        {
            if (TribeOf(who) != t) throw new Exception("지금 그 이민족에 있는 무장만 우두머리가 될 수 있습니다.");
            foreach (int i in TribeMembers(t, false)) if (TribeOut(i)) throw new Exception(Name(i) + "이(가) 출진 중이라 지금은 우두머리를 바꿀 수 없습니다.");
            All(delegate { PutRuler(t, who); });
        }
        // 클론 대장이 물러나면 원래처럼 쉬게 한다(신분 사망, 자리는 그대로). 원래부터 나와 있던 산적두령 등은 그대로 둔다
        void PutRuler(int t, int who)
        {
            int c = TribeClone(t); if (TribeRuler(t) == c && who != c && Schema.ByKey["신분"].Get(Orig, c * Rec) == 5) Put(c, "신분", 5);
            TRuler.Set(P(0xb8), t * TR, who); TChief.Set(P(0xbd), t * TB, who); if (Sec.ContainsKey(0xbb) && Sec[0xbb].Size >= NT * TH) THead.Set(P(0xbb), t * TH, who);
        }
        // 이민족마다 있는 이름뿐인 대장(산적두령·남만대왕·오환선우·흉노선우·산월대왕·저강대왕). 이름 있는 무장이 없으면 게임도 이 대장을 신분만 일반으로 바꿔 우두머리로 쓴다
        public int TribeClone(int t) { return 1373 + 6 * t; }
        public string CloneBlock(int t)
        {
            int c = TribeClone(t), st = G(c, "신분"); if (TribeRuler(t) == c) return "이미 " + Name(c) + "이(가) 우두머리입니다.";
            if (Name(c).Trim() == "" || (st != 3 && st != 5) || G(c, "군단") >= 0 || (G(c, "소재") != TribeAt + t && TribeOf(c) != t)) return "이 파일에는 " + TribeName(t) + "의 클론 대장이 없습니다."; return null;
        }
        public void TribeSetClone(int t)
        {
            string no = CloneBlock(t); if (no != null) throw new Exception(no); foreach (int i in TribeMembers(t, false)) if (TribeOut(i)) throw new Exception(Name(i) + "이(가) 출진 중이라 지금은 우두머리를 바꿀 수 없습니다.");
            All(delegate { int c = TribeClone(t); Put(c, "신분", 3); Put(c, "소재", TribeAt + t); GTribe.Set(Gen, c * Rec, t); PutRuler(t, c); });
        }

        // ---------- 침공 예약 (ANALYSIS.md 83-2절) ----------
        // 0xb9 = 부탁한 세력과 칠 도시, 0xaa +0x14b = 예약 있음. 게임이 달을 넘길 때(0x6ce750) 부대를 만들어 보낸다. 0xaa +4 = 도시마다 그 이민족이 갈 수 있는지
        static readonly Field RAsk = N("부탁한 세력", 0, 0, 7, true, -1, 39), RCity = N("칠 도시", 0, 7, 7, true, -1, 39), RFlag = N("예약", 0x148, 24, 8, false, 0, 255), ArmyChief = N("", 0, 16, 12, true, -1, 1499), ArmyCity = N("", 0x2c, 7, 7, true, -1, 39);
        const int RB = 192, RA = 364, AR = 80;
        public bool HasRaids { get { return HasTribes && Sec.ContainsKey(0xb9) && Sec.ContainsKey(0xaa) && Sec[0xb9].Size >= NT * RB && Sec[0xaa].Size >= NT * RA; } }
        // 이미 나간 부대가 노리는 도시. 없으면 -1 (시나리오에는 부대 자료가 없다)
        public int ArmyTo(int t) { return Sec.ContainsKey(0xac) && Sec[0xac].Size >= NT * AR && ArmyChief.Get(P(0xac), t * AR) >= 0 ? ArmyCity.Get(P(0xac), t * AR) : -1; }
        public bool Marching(int t) { if (Sec.ContainsKey(0xac) && Sec[0xac].Size >= NT * AR && ArmyChief.Get(P(0xac), t * AR) >= 0) return true; foreach (int i in TribeMembers(t, false)) if (TribeOut(i)) return true; return false; }
        public int RaidCity(int t) { return HasRaids && RFlag.Get(P(0xaa), t * RA) != 0 ? RCity.Get(P(0xb9), t * RB) : -1; }
        public int RaidAsk(int t) { return RaidCity(t) < 0 ? -1 : RAsk.Get(P(0xb9), t * RB); }
        public bool CanRaid(int t, int city) { return HasRaids && city >= 0 && city < NC && P(0xaa)[t * RA + 4 + 4 * city] == 1; }
        public string RaidText(int t)
        {
            if (Marching(t)) { int a = ArmyTo(t); return "출진 중" + (a >= 0 ? " → " + Names["도시"][a] : ""); } int c = RaidCity(t); if (c < 0) return "없음"; int f = RaidAsk(t); return Names["도시"][c] + (f >= 0 ? " (" + ForceName(f) + " 부탁)" : " (스스로)");
        }
        // 예약할 수 없으면 까닭. ask = -1 이면 부탁한 세력 없음
        public string RaidBlock(int t, int city, int ask)
        {
            if (!HasRaids) return "이 파일에는 침공 예약 자리가 없습니다."; if (Marching(t)) return TribeName(t) + "은(는) 이미 출진 중입니다."; if (city < 0 || city >= NC) return "칠 도시를 골라 주세요."; string cn = Names["도시"][city];
            if (!CanRaid(t, city)) return TribeName(t) + "은(는) " + cn + "까지 갈 수 없습니다."; int own = CityForce(city); if (own < 0) return cn + "은(는) 주인이 없는 도시입니다.";
            if (ask >= 0 && !ForceUsed(ask)) return "부탁한 세력이 없는 세력입니다."; if (ask >= 0 && ask == own) return cn + "은(는) 부탁한 세력의 도시입니다.";
            for (int k = 0; k < NT; k++) if (k != t && (RaidCity(k) == city || ArmyTo(k) == city)) return TribeName(k) + "이(가) 이미 " + cn + "을(를) 노리고 있습니다."; return null;
        }
        void PutRaid(int t, int city, int ask) { RAsk.Set(P(0xb9), t * RB, ask); RCity.Set(P(0xb9), t * RB, city); RFlag.Set(P(0xaa), t * RA, city >= 0 ? 1 : 0); }
        public void SetRaid(int t, int city, int ask) { string no = RaidBlock(t, city, ask); if (no != null) throw new Exception(no); All(delegate { PutRaid(t, city, ask); }); }
        public void ClearRaid(int t) { if (Marching(t)) throw new Exception(TribeName(t) + "은(는) 이미 출진 중이라 취소할 수 없습니다."); if (RaidCity(t) < 0) throw new Exception("예약이 없습니다."); All(delegate { PutRaid(t, -1, -1); }); }
        // 도시 주인이나 세력이 바뀌어 맞지 않게 된 예약: 부탁한 세력만 없어졌으면 «스스로»로, 나머지는 취소. 처음부터 맞지 않던 것은 건드리지 않는다
        bool[] RaidsOk() { bool[] r = new bool[NT]; if (HasRaids) for (int t = 0; t < NT; t++) r[t] = RaidCity(t) >= 0 && RaidBlock(t, RaidCity(t), RaidAsk(t)) == null; return r; }
        void SyncRaids(bool[] ok)
        {
            if (!HasRaids) return; for (int t = 0; t < NT; t++) { int c = RaidCity(t), f = RaidAsk(t); if (!ok[t] || c < 0) continue; if (f >= 0 && !ForceUsed(f)) PutRaid(t, c, f = -1); if (CityForce(c) < 0 || CityForce(c) == f) PutRaid(t, -1, -1); }
        }

        void CheckTribes(List<string> r)
        {
            if (!HasTribes) return;
            for (int t = 0; t < NT; t++)
            {
                int u = TribeRuler(t); string n = TribeName(t); if (u < 0 || u >= Count || G(u, "신분") > 5) continue;      // 기본 자료(Scenario0)는 자리만 있다
                if (TribeOf(u) != t || G(u, "소재") != TribeAt + t) r.Add(n + ": 우두머리가 그 이민족에 있지 않습니다"); if (TChief.Get(P(0xbd), t * TB) != u) r.Add(n + ": 우두머리와 군단장이 다릅니다");
            }
            for (int i = 0; i < 1300; i++)
            {
                if (Name(i).Trim() == "") continue; int st = G(i, "신분"), g = GTribe.Get(Gen, i * Rec), at = G(i, "소재");
                if (st == 3 && G(i, "군단") < 0 && (g < 0 || at != TribeAt + g)) r.Add(Name(i) + "(" + i + "번): 이민족 표시와 있는 곳이 다릅니다"); if (st == 3 && G(i, "군단") >= 0 && g >= 0) r.Add(Name(i) + "(" + i + "번): 세력에 있는데 이민족 표시가 있습니다");
            }
        }
        void DiffTribes(Doc o, List<string> r)
        {
            if (!HasTribes) return;
            for (int t = 0; t < NT; t++)
            {
                List<string> p = new List<string>(); int a = o.TribeRuler(t), b = TribeRuler(t); if (a != b) p.Add("우두머리 " + o.Name(a) + " → " + Name(b));
                foreach (Field f in new Field[] { TGold, TFood }) if (o.TribeStock(t, f) != TribeStock(t, f)) p.Add(f.Label + " " + o.TribeStock(t, f) + " → " + TribeStock(t, f)); if (HasRaids && o.RaidText(t) != RaidText(t)) p.Add("침공 예약 " + o.RaidText(t) + " → " + RaidText(t)); if (p.Count > 0) r.Add(TribeName(t) + ": " + string.Join(", ", p.ToArray()));
            }
        }
    }
}
