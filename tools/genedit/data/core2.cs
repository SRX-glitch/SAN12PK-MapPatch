// 삼국지12 PK 편집기 — 도시·세력·시나리오 부분
// 근거: ANALYSIS.md 79절. 실제 시나리오 23개(세력 265개)에서 예외 없던 규칙을 그대로 지킨다.
//   군주 = 신분 일반, 자기 세력 군단 소속, 머무는 도시의 태수 / 일반 무장 = 있는 도시의 군단 소속 / 외교 값은 양쪽이 같다
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GenEdit
{
    public class State { public byte[] Gen; public Dictionary<int, byte[]> P = new Dictionary<int, byte[]>(); public string What; public State After; }

    public partial class Doc
    {
        public const int NF = 40, NC = 40, FR = 800, DR = 192, CR = 84, YR = 248, HMap = 492, HText = 0x19, HTextLen = 440;

        static Field N(string label, int off, int bit, int w, bool sg, int min, int max) { return new Field(label, label, off, bit, w, sg, Kind.Num, null, min, max); }
        static readonly Field FUser = N("유저", 0, 19, 1, false, 0, 1), FColor = N("세력색", 0, 20, 8, false, 0, 255);
        public static readonly Field Credit = N("신용", 8, 0, 32, true, 0, 1200), State8 = N("국호", 4, 0, 8, true, -1, 42);
        public static readonly Field Gold = N("금", 4, 0, 32, true, 0, 9999999), Food = N("병량", 8, 0, 32, true, 0, 99999999);
        public static readonly Field Troops = N("병력", 0x7c, 0, 21, false, 0, 999999), Order = N("치안", 0xa4, 0, 16, false, 0, 1000);
        public static readonly Field Wounded = N("부상병", 0x80, 0, 21, false, 0, 999999), Ram = N("충차", 0x80, 21, 11, false, 0, 99), Cata = N("투석", 0x84, 0, 11, false, 0, 99);
        // 도시 안 그림의 자리 수와 맞물린 값. 도시 화면에서는 읽기만 하고(사용자 결정) 그림을 바꿀 때만 함께 맞춘다(core3.cs)
        public static readonly Field MaxFac = N("시설 칸 수", 0x34, 4, 5, false, 0, 12);
        static Field Arm(string n, int off, int bit) { return N(n, off, bit, 21, false, 0, 999999); }
        static readonly Field[] Arms = { Arm("중장", 0x84, 11), Arm("대순", 0x88, 0), Arm("호개", 0x8c, 0), Arm("전차", 0x90, 0), Arm("연노", 0x94, 0) };
        public static readonly Field[] Gates = { N("성문 1", 0x98, 0, 32, true, 0, 99999), N("성문 2", 0x9c, 0, 32, true, 0, 99999), N("성문 3", 0xa0, 0, 32, true, 0, 99999), N("관", 0xa4, 16, 13, true, 0, 4000) };
        public static readonly Field[] CityNums = { Troops, Wounded, Order, Ram, Cata, Arms[0], Arms[1], Arms[2], Arms[3], Arms[4], Gates[0], Gates[1], Gates[2], Gates[3] };
        public static readonly Field CityKind = N("종류", 0x34, 0, 4, false, 0, 5);
        // 재해: 실제 세이브에서 한 번에 하나만 켜져 있다
        static readonly Field[] Ills = { N("질병", 0xa8, 0, 8, false, 0, 255), N("메뚜기", 0xa8, 8, 1, false, 0, 1), N("홍수", 0xac, 19, 1, false, 0, 1), N("풍작", 0xa8, 9, 1, false, 0, 1) };
        public static readonly string[] IllNames = { "없음", "질병", "메뚜기", "홍수", "풍작" };
        public int Ill(int c) { for (int i = 0; i < 4; i++) if (Ills[i].Get(P(0x82), c * YR) != 0) return i + 1; return 0; }
        public void SetIll(int c, int v) { for (int i = 0; i < 4; i++) Ills[i].Set(P(0x82), c * YR, v == i + 1 ? 1 : 0); }
        // 도시 기술: 12칸, 번호 순서로 앞에서부터 채우고 남는 칸은 -1
        public const int MaxTech = 12;
        public List<int> Techs(int c) { List<int> r = new List<int>(); for (int k = 0; k < MaxTech; k++) { int v = BitConverter.ToInt32(P(0x82), c * YR + 0x3c + 4 * k); if (v >= 0) r.Add(v); } return r; }
        public void SetTechs(int c, List<int> l)
        {
            List<int> s = new List<int>(); foreach (int v in l) if (!s.Contains(v)) s.Add(v); s.Sort();
            if (s.Count > MaxTech) throw new Exception("도시 기술은 " + MaxTech + "개까지입니다.");
            for (int k = 0; k < MaxTech; k++) I(P(0x82), c * YR + 0x3c + 4 * k, k < s.Count ? s[k] : -1);
        }
        public string TechName(int v) { string[] n = Names["도시기술"]; string t = v < n.Length && !(v >= 18 && v <= 22) && n[v] != "" && !n[v].Contains("□") ? n[v] : ""; return t == "" ? v + "번 기술" : t; }
        static readonly Field YCorps = N("군단", 0x78, 0, 7, true, -1, 39), YGov = N("태수", 0x78, 7, 12, true, -1, 1499);
        static readonly Field BForce = N("세력", 0, 7, 7, true, -1, 39), BChief = N("군단장", 0, 14, 12, true, -1, 1499);
        static readonly Field FacType = N("시설", 0, 10, 8, true, -1, 127), FacDone = N("완성", 0, 18, 4, false, 0, 1), FacLeft = N("잔여", 0, 22, 4, false, 0, 15);
        static readonly Field GJoin = N("임관", 0xe8, 0, 10, true, 0, 511), GRefuse = N("임관거부", 0xec, 11, 7, true, -1, 39);
        static readonly Field HId = N("번호와 갈래", 0, 0, 12, false, 0, 4095), HYear = N("연도", 0, 12, 10, false, 1, 511), HMonth = N("월", 0, 22, 4, false, 0, 11);
        // 외교 구획: 다른 세력을 가리키는 칸
        static readonly Field[] DipRef = { N("요청세력", 0, 0, 7, true, -1, 39), N("요청목표", 0, 7, 7, true, -1, 39), N("목표세력", 4, 10, 7, true, -1, 39) };

        public byte[] P(int id) { return Sec[id].Plain; }
        int G(int k, string key) { return Schema.ByKey[key].Get(Gen, k * Rec); }
        void Put(int k, string key, int v) { Schema.ByKey[key].Set(Gen, k * Rec, v); }

        public State Snap(string what)
        {
            State s = new State { Gen = (byte[])Gen.Clone(), What = what };
            foreach (int id in new int[] { 0x95, 0x82, 0x85, 0x87, 0x88, 0x8d, 0xb8, 0xbd, 0xbb, 0xb9, 0xaa, 0x8f }) if (Sec.ContainsKey(id)) s.P[id] = (byte[])Sec[id].Plain.Clone();
            return s;
        }
        public bool At(State s)
        {
            if (!Same(Gen, s.Gen)) return false;
            foreach (KeyValuePair<int, byte[]> kv in s.P) if (!Same(Sec[kv.Key].Plain, kv.Value)) return false;
            return true;
        }
        public void Back(State s)
        {
            Gen = (byte[])s.Gen.Clone();
            foreach (KeyValuePair<int, byte[]> kv in s.P) Sec[kv.Key].Plain = (byte[])kv.Value.Clone();
            BuildCorps();
        }
        // 여러 칸을 함께 고치는 일: 중간에 틀리면 전부 되돌린다
        void All(Action a)
        {
            State s = Snap("");
            List<string> before = Check(); bool[] raid = RaidsOk(); int[] item = ItemsOk();
            try
            {
                a(); BuildCorps(); SyncMap(); SyncRaids(raid); SyncItems(item);
                foreach (string e in Check()) if (!before.Contains(e)) throw new Exception("자료가 맞지 않아 취소했습니다: " + e);
            }
            catch (Exception) { Back(s); throw; }
        }

        public bool OtherChanged { get { foreach (Section s in Sec.Values) if (s.Id != SecGen && !Same(s.Plain, s.Orig)) return true; return false; } }
        public bool AnyChange { get { return OtherChanged || !Same(Gen, Orig); } }

        // ---------- 조회 ----------
        public bool ForceUsed(int f) { return f >= 0 && f < NF && ForceRuler[f] >= 0; }
        public int ColorOf(int f) { return FColor.Get(P(0x87), f * FR); }
        public int CityForce(int c) { int k = CityCorps[c]; return k >= 0 ? CorpsForce[k] : -1; }
        public int MainCorps(int f)
        {
            for (int k = 0; k < CorpsForce.Length; k++) if (CorpsForce[k] == f && CorpsChief[k] == ForceRuler[f]) return k;
            return -1;
        }
        public List<int> Cities(int f) { List<int> r = new List<int>(); for (int c = 0; c < NC; c++) if (CityForce(c) == f) r.Add(c); return r; }
        public List<int> InCity(int c)
        {
            List<int> r = new List<int>();
            for (int i = 0; i < Count; i++)
            {
                if (G(i, "신분") != 3 || G(i, "군단") < 0 || Name(i).Trim() == "") continue;
                int at = G(i, "소재"), fa = at >= NC ? GFac.Get(Gen, i * Rec) : -1;
                if (at == c || (fa >= 0 && fa / 12 == c)) r.Add(i);
            }
            return r;
        }
        public List<int> Members(int f) { List<int> r = new List<int>(); for (int i = 0; i < Count; i++) if (G(i, "신분") == 3 && Name(i).Trim() != "" && ForceOf(i) == f) r.Add(i); return r; }
        bool IsRuler(int i) { return Array.IndexOf(ForceRuler, i) >= 0; }
        bool IsChief(int i) { return Array.IndexOf(CorpsChief, i) >= 0; }

        public int Relation(int a, int b, int kind) { return BitConverter.ToInt32(P(0x87), a * FR + (kind == 0 ? 0x13c : kind == 1 ? 0x1dc : 0x27c) + 4 * b); }
        public void SetRelation(int a, int b, int kind, int v)
        {
            if (a == b) return;
            int o = kind == 0 ? 0x13c : kind == 1 ? 0x1dc : 0x27c;
            if (v < 0 || v > (kind == 0 ? 100 : 999)) throw new Exception(kind == 0 ? "우호도는 0~100 입니다." : "기간은 0~999개월입니다.");
            Buffer.BlockCopy(BitConverter.GetBytes(v), 0, P(0x87), a * FR + o + 4 * b, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(v), 0, P(0x87), b * FR + o + 4 * a, 4);
        }

        // ---------- 무장 옮기기 ----------
        public string MoveBlock(int i)
        {
            int st = G(i, "신분"), at = G(i, "소재"), co = G(i, "군단");
            string role = Roles(i);
            if (st > 5) return "이름만 쓰이는 인물은 옮길 수 없습니다.";
            if (st == 3 && co < 0) return "이민족의 무장입니다. [세력] 화면의 [이민족 편집]에서 먼저 빼 주세요.";
            if (!IsSave)
            {
                if (IsChief(i) && !IsRuler(i)) return "군단장은 옮길 수 없습니다.";
                return null;                                   // 군주는 자기 도시 안에서만(MoveTo 에서 본다)
            }
            if (role != "") return role + " 자리에 있는 무장은 옮길 수 없습니다.";
            if (st == 5) return "사망한 무장은 옮길 수 없습니다.";
            if (at >= NC && GFac.Get(Gen, i * Rec) < 0 && st == 3) return "출진·이동 중인 무장은 옮길 수 없습니다.";
            return null;
        }

        // 도시로 옮긴다: 있는 곳·소속·신분을 함께 맞추고 시설 배치를 푼다. 세력이 바뀌면 충성을 100 으로 둔다.
        public void MoveTo(int i, int city) { MoveTo(i, city, false); }
        // 주인 없는 도시로 옮기면 재야가 된다. 미등장·미발견은 show 를 켜지 않으면 신분은 두고 나올 도시만 바꾼다.
        public void MoveTo(int i, int city, bool show)
        {
            string no = MoveBlock(i);
            if (no != null) throw new Exception(Name(i) + ": " + no);
            if (!CityOwned(city))
            {
                if (IsRuler(i)) throw new Exception(Name(i) + ": 군주는 자기 세력의 도시로만 옮길 수 있습니다.");
                All(delegate
                {
                    int st = G(i, "신분"), old = G(i, "소재");
                    if (st < 2 && !show) { Put(i, "소재", city); return; }
                    if (!IsSave) Alive(i); Free(i, city); Put(i, "봉록", 0);
                    if (st < 2 && G(i, "등장년") > Year) Put(i, "등장년", Year);
                    BuildCorps(); if (!IsSave && st == 3 && old >= 0 && old < NC) FixGov(old);
                });
                return;
            }
            if (IsRuler(i) && CityForce(city) != ForceOf(i)) throw new Exception(Name(i) + ": 군주는 자기 세력의 도시로만 옮길 수 있습니다.");
            if (IsRuler(i) && CityCorps[city] != G(i, "군단")) throw new Exception(Name(i) + ": 군주는 직접 다스리는 도시로만 옮길 수 있습니다.");
            if (IsSave) { Place1(i, city, CityCorps[city]); return; }
            All(delegate
            {
                int old = G(i, "소재");
                Place1(i, city, CityCorps[city]);
                if (IsRuler(i)) YGov.Set(P(0x82), city * YR, i);
                BuildCorps(); FixGov(city); if (old >= 0 && old < NC) FixGov(old);
            });
        }

        // 아직 등장하지 않았거나 사망한 무장을 지금 살아 있게 한다
        void Alive(int i) { int st = G(i, "신분"), y = Year; if (st != 0 && st != 5) return; if (G(i, "등장년") > y) Put(i, "등장년", y); if (G(i, "몰년") <= y) Put(i, "몰년", y + 20); }
        // 그 도시에 있는 재야 무장
        public List<int> FreeIn(int c) { List<int> r = new List<int>(); for (int i = 0; i < Count; i++) if (G(i, "신분") == 2 && G(i, "소재") == c && Name(i).Trim() != "") r.Add(i); return r; }
        void Place1(int i, int city, int corps)
        {
            int st = G(i, "신분"), oldF = st == 3 ? ForceOf(i) : -1, r = i * Rec;
            if (!IsSave) Alive(i);
            Put(i, "소재", city); Put(i, "군단", corps); Put(i, "신분", 3); GFac.Set(Gen, r, -1); GTribe.Set(Gen, r, -1);
            int nf = corps >= 0 ? BForce.Get(P(0x85), corps * CR) : -1;
            if (oldF != nf) { Put(i, "충성", 100); if (GRefuse.Get(Gen, r) == nf) GRefuse.Set(Gen, r, -1); if (!IsSave) GJoin.Set(Gen, r, Year); }
        }

        void Free(int i, int city) { Put(i, "소재", city); Put(i, "군단", -1); Put(i, "신분", 2); Put(i, "충성", 0); Put(i, "관직", -1); GFac.Set(Gen, i * Rec, -1); GJoin.Set(Gen, i * Rec, 0); GTribe.Set(Gen, i * Rec, -1); }

        // 태수가 없거나 그 도시에 없으면 새로 정한다: 군주 > 군단장 > 통솔+정치
        void FixGov(int c)
        {
            byte[] y = P(0x82); int k = YCorps.Get(y, c * YR), cur = YGov.Get(y, c * YR);
            if (k < 0) { YGov.Set(y, c * YR, -1); return; }
            int best = -1, score = -1, ruler = FRuler.Get(P(0x87), BForce.Get(P(0x85), k * CR) * FR), chief = BChief.Get(P(0x85), k * CR);
            foreach (int i in InCity(c))
            {
                if (G(i, "군단") != k) continue;
                int v = i == ruler ? 9999 : i == chief ? 9998 : i == cur ? 9997 : G(i, "통솔") + G(i, "정치");
                if (v > score) { score = v; best = i; }
            }
            YGov.Set(y, c * YR, best);
        }
        public void SetGov(int c, int who)
        {
            if (IsSave) throw new Exception("세이브에서는 태수를 바꿀 수 없습니다.");
            All(delegate
            {
                if (!InCity(c).Contains(who)) throw new Exception("그 도시에 있는 무장만 태수가 될 수 있습니다.");
                YGov.Set(P(0x82), c * YR, who); FixGovIfRuler(c);
            });
        }
        void FixGovIfRuler(int c) { foreach (int i in InCity(c)) if (IsRuler(i) || IsChief(i)) YGov.Set(P(0x82), c * YR, i); }

        // 무장을 마지막 저장 상태로. 그대로 되돌리면 도시·세력과 어긋날 때는 소속과 위치만 지금 것을 남긴다(그때 true)
        public bool RevertGen(int i)
        {
            byte[] now = new byte[Rec]; int r = i * Rec; Buffer.BlockCopy(Gen, r, now, 0, Rec);
            int n0 = Check().Count; Buffer.BlockCopy(Orig, r, Gen, r, Rec);
            if (IsSave || Check().Count <= n0) return false;
            foreach (string k in new string[] { "소재", "군단", "신분", "충성", "관직", "등장년", "몰년" }) Schema.ByKey[k].Set(Gen, r, Schema.ByKey[k].Get(now, 0));
            GJoin.Set(Gen, r, GJoin.Get(now, 0)); GTribe.Set(Gen, r, GTribe.Get(now, 0)); BuildCorps(); return true;
        }

        // ---------- 친애·혐오 ----------
        // 다섯 칸씩. 빈칸이 중간에 있어도 되고(실제 자료에 많다) 한쪽만 적혀 있어도 된다
        public static int[] Bonds(byte[] gen, int i, bool like) { int[] r = new int[5]; for (int k = 0; k < 5; k++) r[k] = BitConverter.ToInt32(gen, i * Rec + (like ? 0xb8 : 0xcc) + 4 * k); return r; }
        static void SetBonds(byte[] gen, int i, bool like, int[] v) { for (int k = 0; k < 5; k++) I(gen, i * Rec + (like ? 0xb8 : 0xcc) + 4 * k, v[k]); }
        public static void Unbond(byte[] gen, int i, int who, bool like)
        {
            int[] v = Bonds(gen, i, like); bool c = false;
            for (int k = 0; k < 5; k++) if (v[k] == who) { v[k] = -1; c = true; }
            if (c) SetBonds(gen, i, like, v);
        }
        // 넣지 못하면(빈칸 없음) false. push 면 첫 칸을 지우고 당겨서 끝에 넣는다. 반대쪽 목록에 있던 같은 사람은 뺀다
        public static bool Bond(byte[] gen, int i, int who, bool like, bool push)
        {
            if (i == who) return true;
            int[] v = Bonds(gen, i, like);
            if (Array.IndexOf(v, who) < 0)
            {
                int k = Array.FindIndex(v, delegate(int x) { return x < 0; });
                if (k < 0) { if (!push) return false; Array.Copy(v, 1, v, 0, 4); k = 4; }
                v[k] = who; SetBonds(gen, i, like, v);
            }
            Unbond(gen, i, who, !like); return true;
        }
        // op 0 넣기, 1 빼기, 2 모두 비우기. both = 상대 쪽 목록도 똑같이. full 에는 자리가 없어 못 넣은 «무장, 상대»가 쌓인다
        public static byte[] BondAll(byte[] src, List<int> who, List<int> to, bool like, int op, bool both, bool push, List<int[]> full)
        {
            byte[] gen = (byte[])src.Clone();
            foreach (int a in who)
            {
                if (op == 2)
                {
                    SetBonds(gen, a, like, new int[] { -1, -1, -1, -1, -1 });
                    if (both) for (int j = 0; j < Count; j++) Unbond(gen, j, a, like);
                    continue;
                }
                foreach (int b in to)
                {
                    if (a == b) continue;
                    if (op == 1) { Unbond(gen, a, b, like); if (both) Unbond(gen, b, a, like); continue; }
                    if (!Bond(gen, a, b, like, push)) full.Add(new int[] { a, b });
                    if (both && !Bond(gen, b, a, like, push)) full.Add(new int[] { b, a });
                }
            }
            return gen;
        }

        // ---------- 도시 주인 ----------
        void NeedScenario() { if (IsSave) throw new Exception("세력과 도시 주인은 시나리오에서만 바꿀 수 있습니다. 진행 중인 세이브에는 부대·시설 근무 같은 자료가 얽혀 있어 막아 두었습니다."); }

        void Own(int c, int corps)
        {
            byte[] y = P(0x82);
            YCorps.Set(y, c * YR, corps); YGov.Set(y, c * YR, -1);
            if (corps < 0) { foreach (Field f in new Field[] { Troops, Wounded, Ram, Cata }) f.Set(y, c * YR, 0); SpecialZero(c); }
            else if (Troops.Get(y, c * YR) == 0) Troops.Set(y, c * YR, 5000);
        }
        void SpecialZero(int c)
        {
            foreach (Field f in Arms) f.Set(P(0x82), c * YR, 0);
        }

        // force = -1 이면 주인 없음. join: 도시에 있던 무장이 새 주인을 따른다(아니면 원래 세력의 다른 도시로 간다)
        public void SetOwner(int city, int force, bool join)
        {
            NeedScenario();
            if (force >= 0 && !ForceUsed(force)) throw new Exception("없는 세력입니다.");
            All(delegate { Transfer(city, force < 0 ? -1 : MainCorps(force), join); });
        }

        // 도시를 잃은 무장이 물러날 곳: 같은 군단 도시가 먼저, 그중 병력이 가장 많은 곳. 없으면 -1
        public int Refuge(int city)
        {
            int oc = CityCorps[city], of = oc >= 0 ? CorpsForce[oc] : -1, r = -1;
            for (int pass = 0; pass < 2 && r < 0 && of >= 0; pass++)
                foreach (int c in Cities(of)) if (c != city && (pass == 1 || CityCorps[c] == oc) && (r < 0 || Troops.Get(P(0x82), c * YR) > Troops.Get(P(0x82), r * YR))) r = c;
            return r;
        }
        // 그 도시에 있는, 도시 주인에게 소속된 무장. skip = 따로 데려가기로 한 무장
        public List<int> Staff(int city, ICollection<int> skip)
        {
            int oc = CityCorps[city]; List<int> r = oc >= 0 ? InCity(city) : new List<int>(); r.RemoveAll(delegate(int i) { return G(i, "군단") != oc || (skip != null && skip.Contains(i)); }); return r;
        }
        string Few(List<int> v) { List<string> n = new List<string>(); foreach (int i in v) if (n.Count < 5) n.Add(Name(i)); return string.Join(", ", n.ToArray()) + (v.Count > 5 ? " 등 " : " ") + v.Count + "명"; }
        // 도시 주인이 바뀌면 누가 어떻게 되는지 미리 보여 주는 글. to = 새 주인 이름(null 이면 주인 없음). Transfer 와 같은 규칙이어야 한다
        public string Moves(int city, string to, bool join, ICollection<int> skip)
        {
            List<int> here = Staff(city, skip), top = new List<int>(), free = new List<int>(); int oc = CityCorps[city], of = CityForce(city), to2 = Refuge(city); string t = "", at = Names["도시"][city]; if (string.IsNullOrEmpty(to)) join = false;
            if (to2 >= 0) { foreach (int i in here) if (i == ForceRuler[of] || i == CorpsChief[oc]) top.Add(i); if (join) here.RemoveAll(delegate(int i) { return top.Contains(i); }); }
            if (here.Count > 0) t += "· " + Few(here) + ": " + (join ? to + "의 부하가 되어 " + at + "에 남습니다." : to2 >= 0 ? ForceName(of) + " 소속 그대로 " + Names["도시"][to2] + "(으)로 갑니다." : "갈 도시가 없어 " + at + "의 재야가 됩니다.") + "\n";
            if (join && top.Count > 0) t += "· " + Few(top) + ": 군주나 군단장이라 따르지 않고 " + Names["도시"][to2] + "(으)로 갑니다.\n";
            for (int i = 0; i < Count; i++) if (G(i, "신분") == 2 && G(i, "소재") == city && Name(i).Trim() != "" && (skip == null || !skip.Contains(i))) free.Add(i);
            if (free.Count > 0) t += "· 재야 " + Few(free) + ": 그대로 재야로 남습니다.\n";
            return t == "" ? "· 이 도시에는 달라질 무장이 없습니다." : t.TrimEnd();
        }

        void Transfer(int city, int nc, bool join)
        {
            BuildCorps();
            int oc = CityCorps[city]; if (oc == nc) return;
            List<int> here = oc >= 0 ? InCity(city) : new List<int>();
            here.RemoveAll(delegate(int i) { return G(i, "군단") != oc; });
            int of = oc >= 0 ? CorpsForce[oc] : -1, refuge = Refuge(city);
            int ruler = of >= 0 ? ForceRuler[of] : -1, chief = oc >= 0 ? CorpsChief[oc] : -1;
            Own(city, nc);
            if (refuge >= 0)
            {
                foreach (int i in here)
                    if (i == ruler || i == chief || !join || nc < 0) Place1(i, refuge, CityCorps[refuge]); else Place1(i, city, nc);
                if (CityCorps[refuge] != oc)                    // 그 군단에는 도시가 남지 않았다
                {
                    if (chief == ruler) BChief.Set(P(0x85), CityCorps[refuge] * CR, ruler);
                    ClearCorps(oc);
                }
                BuildCorps(); FixGov(refuge);
            }
            else if (of >= 0)
            {
                foreach (int i in here) if (nc >= 0 && join) Place1(i, city, nc); else Free(i, city);
                ClearForce(of);
            }
            BuildCorps(); FixGov(city);
        }

        void ClearCorps(int k)
        {
            byte[] b = P(0x85); BForce.Set(b, k * CR, -1); BChief.Set(b, k * CR, -1); Gold.Set(b, k * CR, 1000); Food.Set(b, k * CR, 1000);
        }

        void ClearForce(int f)
        {
            FRuler.Set(P(0x87), f * FR, -1); FUser.Set(P(0x87), f * FR, 0);
            for (int k = 0; k < CorpsForce.Length; k++) if (BForce.Get(P(0x85), k * CR) == f) ClearCorps(k);
            ForgetForce(f);
        }
        // 다른 자료가 이 번호의 세력을 기억하지 않게 한다
        void ForgetForce(int f)
        {
            for (int k = 0; k < NF; k++)
            {
                if (k != f) { SetRelation(f, k, 0, 50); SetRelation(f, k, 1, 0); SetRelation(f, k, 2, 0); }
                foreach (Field d in DipRef) if (d.Get(P(0x88), k * DR) == f) d.Set(P(0x88), k * DR, -1);
            }
            for (int i = 0; i < Count; i++) if (GRefuse.Get(Gen, i * Rec) == f) GRefuse.Set(Gen, i * Rec, -1);
        }

        // to = -1 이면 무장은 재야, 도시는 주인 없음. 아니면 모두 그 세력으로 넘어간다
        public void RemoveForce(int f, int to)
        {
            NeedScenario();
            if (!ForceUsed(f)) throw new Exception("없는 세력입니다."); if (to == f) throw new Exception("같은 세력입니다.");
            int left = 0; for (int k = 0; k < NF; k++) if (ForceUsed(k)) left++;
            if (left <= 1) throw new Exception("마지막 세력은 없앨 수 없습니다.");
            All(delegate
            {
                int nc = to >= 0 ? MainCorps(to) : -1; List<int> cs = Cities(f);
                foreach (int c in cs) foreach (int i in InCity(c)) if (ForceOf(i) == f) { if (nc >= 0) Place1(i, c, nc); else Free(i, c); }
                foreach (int c in cs) Own(c, nc);
                ClearForce(f); BuildCorps(); foreach (int c in cs) FixGov(c);
            });
        }

        // ---------- 새 세력 ----------
        public string RulerBlock(int i)
        {
            if (Name(i).Trim() == "") return "이름이 없습니다.";
            if (IsRuler(i)) return "이미 군주입니다."; if (IsChief(i)) return "군단장입니다.";
            int st = G(i, "신분"); if (st > 5) return "이름만 쓰이는 인물입니다."; if (st == 3 && G(i, "군단") < 0) return "이민족의 무장입니다. [이민족 편집]에서 먼저 빼 주세요.";
            return null;
        }

        public void CreateForce(int slot, int ruler, int city, bool join, List<int> members, int gold, int food, int troops)
        {
            NeedScenario();
            if (slot < 0 || slot >= NF || ForceUsed(slot)) throw new Exception("비어 있지 않은 세력 자리입니다.");
            string no = RulerBlock(ruler); if (no != null) throw new Exception(Name(ruler) + ": 군주로 삼을 수 없습니다. " + no);
            foreach (int m in members) { no = RulerBlock(m); if (no != null) throw new Exception(Name(m) + ": 데려올 수 없습니다. " + no); }
            int nc = -1; for (int k = 0; k < CorpsForce.Length && nc < 0; k++) if (CorpsChief[k] < 0 && Array.IndexOf(CityCorps, k) < 0) nc = k;
            if (nc < 0) throw new Exception("빈 군단 자리가 없습니다.");
            All(delegate
            {
                byte[] f = P(0x87), d = P(0x88), b = P(0x85); int fo = slot * FR, dO = slot * DR, bo = nc * CR;
                ForgetForce(slot);
                FRuler.Set(f, fo, ruler); FUser.Set(f, fo, 0);
                I(f, fo + 4, 0xff); Credit.Set(f, fo, 500);
                for (int o = 0xc; o < 0x98; o += 4) I(f, fo + o, 0);
                I(f, fo + 0x98, 0xfff); for (int o = 0x12c; o < 0x138; o += 4) I(f, fo + o, -1); I(f, fo + 0x138, 0x7f);
                I(f, fo + 0x13c + 4 * slot, 100); I(f, fo + 0x31c, 0xff);
                new Field("", "", 0, 0, 29, false, Kind.Num, null, 0, 0).Set(d, dO, 0x3fff);           // 요청 없음, 연합·악행 없음
                new Field("", "", 4, 0, 7, false, Kind.Num, null, 0, 0).Set(d, dO, 0); DipRef[2].Set(d, dO, -1);
                for (int o = 8; o < 0xa8; o += 4) I(d, dO + o, -1);
                I(d, dO + 0xa8, 0); new Field("", "", 0xac, 0, 16, false, Kind.Num, null, 0, 0).Set(d, dO, 0);
                BForce.Set(b, bo, slot); BChief.Set(b, bo, ruler); Gold.Set(b, bo, gold); Food.Set(b, bo, food); I(b, bo + 0xc, 0xfe3f8);
                for (int o = 0x10; o < 0x44; o += 4) I(b, bo + o, 0);
                List<int> touched = new List<int>(); List<int> all = new List<int>(members); all.Remove(ruler); all.Insert(0, ruler);
                foreach (int m in all) { int at = G(m, "소재"); if (G(m, "신분") == 3 && at >= 0 && at < NC && !touched.Contains(at)) touched.Add(at); Place1(m, city, nc); }
                Transfer(city, nc, join);
                Troops.Set(P(0x82), city * YR, troops);
                BuildCorps(); foreach (int c in touched) FixGov(c); FixGov(city);
            });
        }
        static void I(byte[] b, int o, int v) { Buffer.BlockCopy(BitConverter.GetBytes(v), 0, b, o, 4); }

        public void ChangeRuler(int f, int who)
        {
            NeedScenario();
            if (!ForceUsed(f) || G(who, "신분") != 3 || ForceOf(who) != f || IsRuler(who)) throw new Exception("그 세력에 속한 일반 무장만 군주로 바꿀 수 있습니다.");
            int k = MainCorps(f); if (G(who, "군단") != k) throw new Exception("군주가 직접 다스리는 도시의 무장이어야 합니다.");
            All(delegate
            {
                int oldAt = G(ForceRuler[f], "소재"), at = G(who, "소재");
                FRuler.Set(P(0x87), f * FR, who); BChief.Set(P(0x85), k * CR, who); BuildCorps(); FixGov(at); FixGov(oldAt);
            });
        }

        // ---------- 자동 임관 ----------
        static readonly Field GTribe = N("이민족군단", 0x110, 6, 8, true, -1, 5);
        // 게임의 등장 처리는 0~1299번만 본다(뒤는 화타·헌제 같은 특수 인물). 미등장이면 되고, 시나리오에서는 미발견과 재야도 된다(그때까지 미등장으로 돌린다)
        public bool CanJoin(int i) { int s = G(i, "신분"); return i < 1300 && Name(i).Trim() != "" && (s == 0 || (!IsSave && (s == 1 || s == 2))); }
        // 이민족 지역(64~69)에서 등장하는 무장은 게임이 먼저 이민족에 넣으므로, 세력을 정하면 있는 곳을 그 세력의 도시로 바꾼다
        public bool Tribal(int i) { int c = G(i, "소재"); return c >= 64 && c <= 69; }
        // 등장 처리는 해마다 1월이라 올해 안에는 들어가지 않는다
        public int JoinYear(int i) { return G(i, "신분") == 0 ? Math.Max(G(i, "등장년"), Year + 1) : Year + 1; }
        // 자동 임관에 쓰이는 값들. 게임은 배우자 → 부친 → 모친 → 혈연(또는 부친)이 같은 군주의 순서로 따라가게 한다(ANALYSIS.md 82절)
        static readonly string[] JoinKeys = { "신분", "군단", "충성", "소재", "생년", "등장년", "몰년", "혈연", "부친", "모친", "배우자1", "배우자2", "배우자3", "의형" };
        public bool JoinChanged(int i) { foreach (string k in JoinKeys) if (Schema.ByKey[k].Get(Gen, i * Rec) != Schema.ByKey[k].Get(Orig, i * Rec)) return true; return false; }
        public void UndoJoin(List<int> who) { foreach (int i in who) if (CanJoin(i))
            {
                foreach (string k in JoinKeys) Schema.ByKey[k].Set(Gen, i * Rec, Schema.ByKey[k].Get(Orig, i * Rec)); GTribe.Set(Gen, i * Rec, GTribe.Get(Orig, i * Rec)); }
            for (int p = 0; p < 1300; p++)                                                 // 의형제로 넣느라 적은 군주 쪽 값도, 남은 의형제가 없으면 되돌린다
            {
                if (!IsRuler(p) || G(p, "의형") != p || Schema.ByKey["의형"].Get(Orig, p * Rec) >= 0) continue;
                bool any = false; for (int o = 0; o < Count && !any; o++) any = o != p && G(o, "의형") == p; if (!any) Put(p, "의형", -1);
            }
        }
        // 등장하면 들어갈 세력들. 비어 있으면 미발견, -2 = 이민족
        public List<int> JoinForces(int i)
        {
            List<int> r = new List<int>(); if (Tribal(i)) { r.Add(-2); return r; } string why;
            foreach (int p in Kin(i, out why)) { int f = ForceOf(p) >= 0 ? ForceOf(p) : -2; if (!r.Contains(f)) r.Add(f); } return r;
        }
        bool Goes(int i, int force) { List<int> r = JoinForces(i); return r.Count == 1 && r[0] == force; }
        // 군주와의 관계 등급(게임 함수 0x5a2bb0): 4 부모·자녀, 3 배우자, 2 형제자매·조손·의형제, 1 혈연만 같음, 0 남. 2 이상이면 월급이 나가지 않는다(0x59c120)
        public int Bond(int i, int lord, out string what)
        {
            Func<int, string, int> g = delegate(int p, string key) { int x = p >= 0 && p < Count ? G(p, key) : -1; return x < Count ? x : -1; };
            int f = g(i, "부친"), m = g(i, "모친"), lf = g(lord, "부친"), lm = g(lord, "모친");
            if (f == lord || m == lord) { what = "군주의 자녀"; return 4; } if (lf == i || lm == i) { what = "군주의 부모"; return 4; }
            for (int k = 1; k <= 3; k++) if (G(i, "배우자" + k) == lord || G(lord, "배우자" + k) == i) { what = "군주의 배우자"; return 3; }
            if ((f >= 0 && f == lf) || (m >= 0 && m == lm)) { what = "군주의 형제자매"; return 2; }
            foreach (int p in new int[] { f, m }) if (g(p, "부친") == lord || g(p, "모친") == lord) { what = "군주의 손자녀"; return 2; }
            foreach (int p in new int[] { lf, lm }) if (g(p, "부친") == i || g(p, "모친") == i) { what = "군주의 조부모"; return 2; }
            if (G(i, "의형") >= 0 && G(i, "의형") == G(lord, "의형")) { what = "군주의 의형제"; return 2; }
            if (G(i, "혈연") >= 0 && G(i, "혈연") == G(lord, "혈연")) { what = "군주의 친척"; return 1; } what = ""; return 0;
        }
        // 등장해서 들어갈 세력에서 봉급이 나가는지
        public string JoinPay(int i)
        {
            string r = null; foreach (int f in JoinForces(i)) { string w; string t = f < 0 ? "" : Bond(i, ForceRuler[f], out w) >= 2 ? "없음 (" + w + ")" : "있음"; if (r != null && r != t) return "세력에 따라 다름"; r = t; } return r ?? "";
        }
        public const int Paid = 0, Child = 1, Sworn = 2, Spouse = 3, Under = 4, LastYear = 353;      // 353 = 게임이 생년·몰년에 받는 가장 늦은 해(0x5e40e0)
        // 등장하는 해를 y 로 바꿀 때의 생년과 몰년. 게임의 무장 등록 화면처럼 태어난 해와 죽는 해를 같은 만큼 옮긴다(등장 나이와 활동 기간이 그대로). 그래도 그해까지 못 살면 20년을 더 준다
        public void JoinLife(int i, int y, out int birth, out int death)
        {
            int by = y - JoinYear(i); birth = Math.Max(0, Math.Min(LastYear, G(i, "생년") + by)); death = Math.Min(LastYear, G(i, "몰년") + by);
            // 태어나기도 전에 등장하게 되어 있는 판이 있다(제공자 사본의 사마염 236년 출생·185년 등장). 해를 바꿀 때는 15세에 등장하게 하고 살아 있는 햇수는 그대로 둔다
            if (by != 0 && birth >= y) { int span = G(i, "몰년") - G(i, "생년"); birth = Math.Max(0, y - 15); death = Math.Min(LastYear, birth + span); }
            if (death <= y) death = Math.Min(LastYear, y + 20);
        }
        // 봉급을 받는 자녀로 넣을 때의 부친: 그 세력의 남자 무장 가운데 군주의 가족이 아니고, 나이가 맞고, 오래 사는 사람
        bool SetUnder(int i, int force, Predicate<int> done)
        {
            int old = G(i, "부친"), y = G(i, "등장년"), b = G(i, "생년"); List<int> c = new List<int>(); for (int p = 0; p < 1300; p++) if (p != i && ForceOf(p) == force && !IsRuler(p) && G(p, "성별") == 0 && G(p, "부친") != i) c.Add(p);
            Func<int, int> rank = delegate(int p) { return (G(p, "생년") + 15 <= b ? 0 : 2000) + (G(p, "몰년") >= y ? 0 : 1000) - G(p, "몰년"); }; c.Sort(delegate(int p, int o) { int r = rank(p).CompareTo(rank(o)); return r != 0 ? r : p.CompareTo(o); });
            foreach (int p in c) { Put(i, "부친", p); if (done(i)) return true; } Put(i, "부친", old); return false;
        }
        // 그 세력으로 들어가도록 관계 값을 맞춘다. 이미 원하는 대로인 무장은 해만 바꾼다. year = 0 이면 등장 연도를 그대로 둔다
        // life = 해를 바꿀 때 수명도 맞출지. how = 봉급 있음(혈연·세력 무장의 자녀) / 없음(자녀·의형제·배우자). cut = 이미 적힌 관계를 지워도 되는지. 아니면 그런 무장이 있을 때 예외로 알린다
        public void SetJoin(List<int> who, int force, int year, bool cut, int how, bool life)
        {
            if (!ForceUsed(force)) throw new Exception("없는 세력입니다."); if (year != 0 && (year <= Year || year > LastYear - 3)) throw new Exception("등장하는 해는 " + (Year + 1) + "년부터 " + (LastYear - 3) + "년까지 정할 수 있습니다."); bool paid = how == Paid || how == Under;
            List<string> dead = new List<string>(), tied = new List<string>(), fail = new List<string>(); int lord = ForceRuler[force]; string w;
            foreach (int i in who)
            {
                if (!CanJoin(i)) throw new Exception(Name(i) + ": 이미 어느 세력에 있거나 사망한 무장입니다."); int y = year != 0 ? year : JoinYear(i); 
                if (life) { int b, m; JoinLife(i, y, out b, out m); Put(i, "생년", b); Put(i, "몰년", m); }
                else if (y > G(i, "몰년")) { dead.Add(Name(i) + " (" + G(i, "몰년") + "년 사망)"); continue; } else if (y != JoinYear(i) && y <= G(i, "생년")) { dead.Add(Name(i) + " (" + G(i, "생년") + "년 출생)"); continue; }
                if (G(i, "신분") != 0) { Put(i, "신분", 0); Put(i, "군단", -1); Put(i, "충성", 0); Put(i, "등장년", y); } else if (year != 0) Put(i, "등장년", y);
                if (Tribal(i))
                {
                    int c = G(lord, "소재"); List<int> cs = Cities(force); if (!cs.Contains(c)) { if (cs.Count == 0) throw new Exception(ForceName(force) + "에는 도시가 없어 이민족 지역의 무장을 받을 수 없습니다."); c = cs[0]; } Put(i, "소재", c); GTribe.Set(Gen, i * Rec, -1);
                }
                Predicate<int> done = delegate(int x) { string t; return Goes(x, force) && (Bond(x, lord, out t) < 2) == paid; };
                if (done(i)) continue;
                // 1) 다른 세력으로 데려가는 배우자·부모. 배우자로 넣을 때는 부모가, 자녀로 넣을 때는 모친이 걸림돌이 아니다
                string why; List<int> kin; bool stop = false;
                for (int n = 0; n < 6 && !stop; n++)
                {
                    kin = Kin(i, out why); if (kin.Count == 0 || why == "친척" || Goes(i, force) || (how == Spouse && why != "배우자") || ((how == Child || how == Under) && why == "모친")) break;
                    if (!cut) { tied.Add(Name(i) + " — " + why + " " + Name(kin[0]) + "이(가) 다른 세력(" + (ForceOf(kin[0]) >= 0 ? ForceName(ForceOf(kin[0])) : "이민족") + ")에 있음"); stop = true; }
                    else foreach (string k in new string[] { "배우자1", "배우자2", "배우자3", "부친", "모친" }) if (k.StartsWith(why) && G(i, k) == kin[0]) Put(i, k, -1);
                }
                if (stop) continue;
                // 2) 봉급
                if (paid && Bond(i, lord, out w) >= 2)
                {
                    if (!cut) { tied.Add(Name(i) + " — " + w + "라서 봉급이 없음"); continue; }
                    if (w == "군주의 의형제") Put(i, "의형", -1);
                    for (int n = 0; n < 4 && Bond(i, lord, out w) >= 2; n++)
                    {
                        if (w == "군주의 배우자") for (int k = 1; k <= 3; k++) { if (G(i, "배우자" + k) == lord) Put(i, "배우자" + k, -1); }
                        else if (w == "군주의 의형제") Put(i, "의형", -1); else { Put(i, "부친", -1); Put(i, "모친", -1); }
                    }
                }
                else if (how == Child && Bond(i, lord, out w) < 2)
                {
                    if (G(i, "부친") >= 0 && !cut) { tied.Add(Name(i) + " — 부친 " + (G(i, "부친") < Count ? Name(G(i, "부친")) : "") + "이(가) 이미 있음"); continue; } if (i != lord) Put(i, "부친", lord);
                }
                else if (how == Sworn && Bond(i, lord, out w) < 2)
                {
                    if (G(i, "의형") >= 0 && !cut) { tied.Add(Name(i) + " — 다른 의형제가 이미 있음"); continue; } if (G(lord, "의형") < 0) Put(lord, "의형", lord); Put(i, "의형", G(lord, "의형"));
                }
                else if (how == Spouse && Bond(i, lord, out w) < 2)
                {
                    int s = 1; while (s <= 3 && G(i, "배우자" + s) >= 0) s++; if (s > 3) { if (!cut) { tied.Add(Name(i) + " — 배우자 세 칸이 모두 차 있음"); continue; } s = 3; } Put(i, "배우자" + s, lord);
                }
                if (how == Under && !done(i))
                {
                    if (G(i, "부친") >= 0 && !cut) { tied.Add(Name(i) + " — 부친 " + (G(i, "부친") < Count ? Name(G(i, "부친")) : "") + "이(가) 이미 있음"); continue; } if (!SetUnder(i, force, done)) fail.Add(Name(i)); continue;
                }
                // 3) 아직 그 세력으로 가지 않으면 혈연을 맞춘다
                if (!Goes(i, force)) { int blood = G(lord, "혈연"); if (blood >= 0 && blood < Count) Put(i, "혈연", blood); }
                if (!done(i)) fail.Add(Name(i));
            }
            string e = "", ask = "\n그래도 하려면 «이미 있는 가족 관계를 끊고 넣기»를 켜 주세요.\n\n";
            if (dead.Count > 0) e += "그해에는 살아 있지 않은 무장이 있습니다. «수명도 자동으로 맞추기»를 켜 주세요.\n" + Few(dead) + "\n\n";
            if (tied.Count > 0) e += "지금 관계 때문에 그대로는 정할 수 없는 무장이 있습니다.\n" + Few(tied) + ask;
            if (fail.Count > 0) e += (how == Paid || how == Sworn ? ForceName(force) + "의 군주와 핏줄이 같은 군주가 또 있거나 관계가 겹쳐서 이 방법으로는 정할 수 없습니다. " + (how == Paid ? "봉급 «있음»에서 «세력 무장의 자녀로»를 골라 보세요." : "봉급 «없음»에서 «군주의 자녀로»를 골라 보세요.") : "관계가 겹쳐서 이 방법으로는 정할 수 없습니다. 다른 방법을 골라 주세요.") + "\n" + Few(fail) + "\n\n";
            if (e != "") throw new Exception(e.Trim());
        }
        static string Few(List<string> v) { return "  " + string.Join("\n  ", v.GetRange(0, Math.Min(12, v.Count)).ToArray()) + (v.Count > 12 ? "\n  … 외 " + (v.Count - 12) + "명" : ""); }
        // 게임이 따라가게 하는 사람. 지금 세력을 기준으로 본 것이라 게임 안에서 달라질 수 있다
        public List<int> Kin(int i, out string why)
        {
            List<int> r = new List<int>(); why = ""; Predicate<int> tribe = delegate(int p) { return GTribe.Get(Gen, p * Rec) >= 0 && GTribe.Get(Gen, p * Rec) <= 5; };
            for (int k = 1; k <= 3; k++) { int p = G(i, "배우자" + k); if (p >= 0 && p < Count && ForceOf(p) >= 0) { r.Clear(); r.Add(p); why = "배우자"; } } if (r.Count > 0) return r;
            foreach (string k in new string[] { "부친", "모친" }) { int p = G(i, k); if (p >= 0 && p < Count && (ForceOf(p) >= 0 || tribe(p))) { r.Add(p); why = k; return r; } }
            int f = G(i, "부친"), a = G(i, "혈연");
            for (int p = 0; p < 1300; p++) if (IsRuler(p) && ((a < 1500 && G(p, "혈연") == a) || (f >= 0 && G(p, "부친") == f))) r.Add(p);
            why = "친척"; return r;
        }
        public string JoinName(int i) { List<int> r = JoinForces(i); if (r.Count == 0) return "없음 (미발견으로 등장)"; List<string> n = new List<string>(); foreach (int f in r) n.Add(f >= 0 ? ForceName(f) : "이민족"); return string.Join(" 또는 ", n.ToArray()); }
        public string JoinWhy(int i)
        {
            if (Tribal(i)) return "이민족 지역에서 등장"; string why; List<int> k = Kin(i, out why); if (k.Count == 0) return "따라갈 가족이나 친척 군주가 없음"; if (why != "친척") return why + " " + Name(k[0]);
            List<string> n = new List<string>(); foreach (int p in k) n.Add(Name(p)); return "같은 핏줄의 군주 " + string.Join(", ", n.ToArray());
        }

        // ---------- 시설 ----------
        public int Facility(int c, int k) { return FacType.Get(P(0x8d), (c * 12 + k) * 20); }
        public void SetFacility(int c, int k, int v)
        {
            if (v >= 0 && k >= MaxFac.Get(P(0x82), c * YR)) throw new Exception("이 도시의 시설 칸 수를 넘습니다.");
            int o = (c * 12 + k) * 20;
            if (v < 0 && IsSave) for (int i = 0; i < Count; i++) if (GFac.Get(Gen, i * Rec) == c * 12 + k) throw new Exception(Name(i) + "이(가) 근무 중인 시설은 없앨 수 없습니다.");
            FacType.Set(P(0x8d), o, v); FacDone.Set(P(0x8d), o, 1); FacLeft.Set(P(0x8d), o, 0);
        }
        public string FacKind(int k) { string[] n = Names["시설"]; return k * 5 < n.Length ? n[k * 5] : k + "번 건물"; }
        public string FacName(int v) { if (v < 0) return "빈칸"; string[] n = Names["시설"]; return (v < n.Length ? n[v] : v.ToString()) + " " + (v % 5 + 1) + "단계"; }

        // ---------- 시나리오 머리글 ----------
        public int Id { get { return HId.Get(P(0x95), 0) & 255; } }
        public int Year { get { return HYear.Get(P(0x95), 0); } set { HYear.Set(P(0x95), 0, value); } }
        public int Month { get { return HMonth.Get(P(0x95), 0) + 1; } set { HMonth.Set(P(0x95), 0, value - 1); } }
        public string Story { get { return Cp.Read(P(0x95), HText, HTextLen + 1); } }
        public void SetTitle(string t) { NeedScenario(); Buffer.BlockCopy(Cp.Write(t, 21, "제목"), 0, P(0x95), 4, 21); }
        public void SetStory(string t) { NeedScenario(); Buffer.BlockCopy(Cp.Write(t, HTextLen + 1, "해설"), 0, P(0x95), HText, HTextLen + 1); }

        // 시나리오 고르는 화면의 지도 색: 도시마다 주인의 세력색. 주인이 하나라도 바뀌었을 때만 다시 쓴다
        void SyncMap()
        {
            if (IsSave) return;
            bool diff = false; byte[] y0 = Sec[0x82].Orig, b0 = Sec[0x85].Orig;
            for (int c = 0; c < NC && !diff; c++) { int k = YCorps.Get(y0, c * YR); diff = (k < 0 ? -1 : BForce.Get(b0, k * CR)) != CityForce(c); }
            if (!diff) { Buffer.BlockCopy(Sec[0x95].Orig, HMap, P(0x95), HMap, 4 * NC); return; }
            for (int c = 0; c < NC; c++) I(P(0x95), HMap + 4 * c, CityForce(c) < 0 ? -1 : FColor.Get(P(0x87), CityForce(c) * FR));
        }

        // ---------- 점검 ----------
        public List<string> Check()
        {
            BuildCorps();
            List<string> r = new List<string>(); if (IsSave) return r;
            for (int f = 0; f < NF; f++)
            {
                if (!ForceUsed(f)) { if (Cities(f).Count > 0) r.Add(f + "번 세력: 군주가 없는데 도시가 있습니다"); continue; }
                int u = ForceRuler[f], at = G(u, "소재"); string n = ForceName(f);
                if (G(u, "신분") != 3) r.Add(n + ": 군주의 신분이 일반이 아닙니다");
                if (ForceOf(u) != f) r.Add(n + ": 군주의 소속이 다릅니다");
                if (MainCorps(f) < 0) r.Add(n + ": 군주의 군단이 없습니다");
                if (Cities(f).Count == 0) r.Add(n + ": 도시가 없습니다");
                if (at < 0 || at >= NC || CityGov[at] != u) r.Add(n + ": 군주가 머무는 도시의 태수가 아닙니다");
                for (int k = 0; k < f; k++) if (ForceUsed(k)) for (int t = 0; t < 3; t++) if (Relation(f, k, t) != Relation(k, f, t)) { r.Add(ForceName(k) + "·" + n + ": 외교 값이 서로 다릅니다"); break; }
            }
            for (int k = 0; k < CorpsForce.Length; k++) if (CorpsChief[k] >= 0 && !ForceUsed(CorpsForce[k])) r.Add(k + "번 군단: 세력이 없습니다");
            for (int c = 0; c < NC; c++)
            {
                if (CityCorps[c] >= 0 && CorpsChief[CityCorps[c]] < 0) r.Add(Names["도시"][c] + ": 없는 군단의 도시입니다");
                int gv = CityGov[c]; if (gv >= 0 && (G(gv, "소재") != c || G(gv, "군단") != CityCorps[c])) r.Add(Names["도시"][c] + ": 태수가 그 도시에 없습니다");
            }
            for (int i = 0; i < Count; i++)
            {
                if (G(i, "신분") != 3 || G(i, "군단") < 0 || Name(i).Trim() == "") continue;
                int at = G(i, "소재"); if (at < 0 || at >= NC || CityCorps[at] != G(i, "군단")) r.Add(Name(i) + "(" + i + "번): 있는 도시와 소속이 다릅니다");
            }
            CheckTribes(r); return r;
        }

        // 저장 전에 보여 줄 도시·세력 쪽 변경
        public List<string> DiffWorld()
        {
            List<string> r = new List<string>(); if (!OtherChanged && TechOffs == 0) return r;
            Doc o = Old(); byte[] y = P(0x82), y0 = o.P(0x82);
            if (!IsSave)
            {
                if (Title != o.Title) r.Add("시나리오 제목: " + o.Title + " → " + Title);
                if (Year != o.Year || Month != o.Month) r.Add("시작 시기: " + o.Year + "년 " + o.Month + "월 → " + Year + "년 " + Month + "월");
                if (Story != o.Story) r.Add("시나리오 해설을 고침");
            }
            for (int f = 0; f < NF; f++)
            {
                if (!ForceUsed(f) && !o.ForceUsed(f)) continue;
                if (!o.ForceUsed(f)) { r.Add("새 세력: " + ForceName(f)); continue; } if (!ForceUsed(f)) { r.Add("없어진 세력: " + o.ForceName(f)); continue; }
                List<string> p = new List<string>();
                if (ForceRuler[f] != o.ForceRuler[f]) p.Add("군주 " + o.Name(o.ForceRuler[f]) + " → " + Name(ForceRuler[f]));
                foreach (Field x in new Field[] { Credit, State8 }) { int a = x.Get(o.P(0x87), f * FR), b = x.Get(P(0x87), f * FR); if (a != b) p.Add(x.Label + " " + a + " → " + b); }
                int k = MainCorps(f), k0 = o.MainCorps(f);
                if (k >= 0 && k0 >= 0) foreach (Field x in new Field[] { Gold, Food }) { int a = x.Get(o.P(0x85), k0 * CR), b = x.Get(P(0x85), k * CR); if (a != b) p.Add(x.Label + " " + a + " → " + b); }
                for (int g = 0; g < f; g++) if (ForceUsed(g) && o.ForceUsed(g)) for (int t = 0; t < 3; t++) if (Relation(f, g, t) != o.Relation(f, g, t)) p.Add(ForceName(g) + "와(과) " + new string[] { "우호", "동맹 개월", "정전 개월" }[t] + " " + o.Relation(f, g, t) + " → " + Relation(f, g, t));
                if (p.Count > 0) r.Add(ForceName(f) + ": " + string.Join(", ", p.ToArray()));
            }
            DiffTribes(o, r); DiffItems(o, r);
            for (int c = 0; c < NC; c++)
            {
                List<string> p = new List<string>();
                string a1 = o.CityForce(c) < 0 ? "없음" : o.ForceName(o.CityForce(c)), b1 = CityForce(c) < 0 ? "없음" : ForceName(CityForce(c));
                if (a1 != b1) p.Add("주인 " + a1 + " → " + b1);
                if (CityGov[c] != o.CityGov[c]) p.Add("태수 " + (o.CityGov[c] < 0 ? "없음" : o.Name(o.CityGov[c])) + " → " + (CityGov[c] < 0 ? "없음" : Name(CityGov[c])));
                if (CityKind.Get(y, c * YR) != CityKind.Get(y0, c * YR)) p.Add("종류 " + Names["도시종류"][CityKind.Get(y0, c * YR)] + " → " + Names["도시종류"][CityKind.Get(y, c * YR)]);
                if (Ill(c) != o.Ill(c)) p.Add("재해 " + IllNames[o.Ill(c)] + " → " + IllNames[Ill(c)]);
                List<int> tn = Techs(c), t0 = o.Techs(c); foreach (int v in t0) if (!tn.Contains(v)) p.Add("기술 뺌: " + TechName(v)); foreach (int v in tn) if (!t0.Contains(v)) p.Add("기술 넣음: " + TechName(v)); if (TechOff(c) && !tn.Exists(delegate(int v) { return !t0.Contains(v); }) && !t0.Exists(delegate(int v) { return !tn.Contains(v); })) p.Add("게임 속 기술 설명을 지금 기술에 맞춤");
                { int a = ArtNo.Get(y0, c * YR), b = ArtNo.Get(y, c * YR); if (a != b) p.Add("도시 그림 " + ArtText(a - 1) + " → " + ArtText(b - 1)); }
                { int a = MaxFac.Get(y0, c * YR), b = MaxFac.Get(y, c * YR); if (a != b) p.Add("시설 칸 수 " + a + " → " + b); }
                bool war = false; foreach (bool two in new bool[] { false, true }) if (War(c, two) != o.War(c, two)) { war = true; p.Add((two ? "두 번째 전장 " : "전장 ") + o.WarName(o.War(c, two)) + " → " + WarName(War(c, two)) + " (" + WarParts(War(c, two)) + ")"); }
                foreach (Field x in CityNums) { int a = x.Get(y0, c * YR), b = x.Get(y, c * YR); if (a != b && !(war && (a < 0 || b < 0))) p.Add(x.Label + " " + a + " → " + b); }
                for (int k = 0; k < 12; k++) if (Facility(c, k) != o.Facility(c, k)) p.Add("시설 " + (k + 1) + " " + o.FacName(o.Facility(c, k)) + " → " + FacName(Facility(c, k)));
                if (p.Count > 0) r.Add(Names["도시"][c] + ": " + string.Join(", ", p.ToArray()));
            }
            return r;
        }
        string ArtText(int n)
        {
            if (n < 0) return "공통 그림"; List<string> l = new List<string>(); for (int c = 0; c < NC; c++) if (CityArt.Orig[c] == n) l.Add(Names["도시"][c]);
            return n + "번 (" + string.Join("·", l.ToArray()) + ")";
        }
        Doc Old()
        {
            Doc o = new Doc { Path = Path, IsSave = IsSave, Cp = Cp, Gen = Orig, Orig = Orig };
            foreach (KeyValuePair<string, string[]> kv in Names) o.Names[kv.Key] = kv.Value;
            foreach (KeyValuePair<int, Section> kv in Sec) o.Sec[kv.Key] = new Section { Id = kv.Value.Id, Size = kv.Value.Size, Off = kv.Value.Off, Plain = kv.Value.Orig, Orig = kv.Value.Orig };
            o.BuildCorps(); return o;
        }

        // 원본은 두고 다른 파일로 쓴다. 이미 있는 파일이면 같은 종류인지 보고 먼저 백업한다
        public static int NumberOf(string path)
        {
            string n = System.IO.Path.GetFileName(path).ToLowerInvariant(); int v;
            return n.StartsWith("scenario") && n.EndsWith(".dat") && int.TryParse(n.Substring(8, n.Length - 12), System.Globalization.NumberStyles.None, null, out v) && v < 256 ? v : -1;
        }
        public void SaveNew(string target, string root)
        {
            target = System.IO.Path.GetFullPath(target);
            if (string.Equals(target, System.IO.Path.GetFullPath(Path), StringComparison.OrdinalIgnoreCase)) throw new Exception("지금 열어 둔 파일입니다. 원본을 바꾸려면 [저장]을 쓰세요.");
            int num = IsSave ? -1 : NumberOf(target), id = HId.Get(P(0x95), 0); byte[] data;
            if (num == 0) throw new Exception("Scenario0.dat 은 모든 시나리오가 함께 쓰는 공통 파일이라 이 이름으로는 저장할 수 없습니다.");
            // 게임은 파일 이름의 번호와 안에 적힌 번호가 다르면 열지 않는다
            if (num > 0) HId.Set(P(0x95), 0, id & ~255 | num);
            try { data = BuildAll(); } finally { if (num > 0) HId.Set(P(0x95), 0, id); }
            if (!File.Exists(target)) { Allowed(delegate { WriteNew(target, data); }); return; }
            string g = RunningGame(); if (g != null) throw new Exception("게임이 켜져 있습니다 (" + g + "). 게임을 끄고 다시 저장해 주세요.");
            Doc t = new Doc { Path = target, Disk = File.ReadAllBytes(target) }; bool sv;
            try { Layout(t.Disk, out sv); } catch (Exception) { throw new Exception("고른 파일은 삼국지12 시나리오나 세이브가 아닙니다. 덮어쓰지 않았습니다."); }
            if (sv != IsSave) throw new Exception(IsSave ? "시나리오 파일에 세이브를 덮어쓸 수 없습니다." : "세이브 파일에 시나리오를 덮어쓸 수 없습니다.");
            Allowed(delegate { t.Backup(root); }); Swap(target, data); t.Note(root, data);
        }
        static void WriteNew(string path, byte[] data)
        {
            string tmp = path + ".tmp_무장편집";
            try { File.WriteAllBytes(tmp, data); if (!Same(File.ReadAllBytes(tmp), data)) throw new Exception("쓴 내용이 다릅니다. 저장하지 않았습니다."); File.Move(tmp, path); }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        // 지금 내용을 다른 시나리오 자리에 덮어쓴다(그 파일은 먼저 백업). 번호와 그 옆 4비트(뜻은 모름)만 그 자리 것을 쓴다
        public void SaveToSlot(string target, string root, Doc baseData)
        {
            NeedScenario();
            if (string.Equals(System.IO.Path.GetFullPath(target), System.IO.Path.GetFullPath(Path), StringComparison.OrdinalIgnoreCase)) throw new Exception("지금 열어 둔 파일입니다. [저장]을 쓰세요.");
            Doc t = Open(target, Cp, baseData); if (t.IsSave) throw new Exception("시나리오 파일이 아닙니다.");
            int id = HId.Get(P(0x95), 0); byte[] data;
            HId.Set(P(0x95), 0, HId.Get(t.P(0x95), 0)); try { data = BuildAll(); } finally { HId.Set(P(0x95), 0, id); }
            t.WriteDisk(data, root);
        }
    }
}
