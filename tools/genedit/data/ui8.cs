// 삼국지12 PK 편집기 — 이민족 화면
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GenEdit
{
    public class TribeDialog : Form
    {
        Doc doc; Func<string, Action, bool> run; bool load; int cur = -1; public DataGridView gt = new DataGridView(), gm = new DataGridView(); GroupBox box = new GroupBox(); Label sum = new Label();
        NumericUpDown gold = new NumericUpDown(), food = new NumericUpDown(); public NumericUpDown year = new NumericUpDown(); public RadioButton now = new RadioButton(), later = new RadioButton(); public CheckBox life = new CheckBox(); Button stock, add, free, head, clone, book, unbook; public ComboBox rc = new ComboBox(), rf = new ComboBox();

        public TribeDialog(Doc d, Func<string, Action, bool> act)
        {
            doc = d; run = act; U.Dialog(this, "이민족 편집", 860, 676);
            Controls.Add(new Label { Text = "이민족의 우두머리와 소속 무장을 정합니다. 앞으로 나올 무장은 등장하는 해 1월에 저절로 들어갑니다.", Left = 12, Top = 10, Width = 836, Height = 20 });
            Shell.Grid(gt, new string[] { "이민족", "우두머리", "지금 무장", "앞으로 나올 무장", "금", "병량", "침공 예약" }, new int[] { 80, 110, 80, 120, 90, 90, 250 }); gt.SetBounds(12, 36, 836, 162); Controls.Add(gt);
            box.SetBounds(12, 204, 836, 428); Controls.Add(box);
            box.Controls.Add(U.Lab("금", 12, 22, 24)); gold.SetBounds(38, 22, 100, 24); box.Controls.Add(U.Lab("병량", 154, 22, 36)); food.SetBounds(192, 22, 100, 24); foreach (NumericUpDown n in new NumericUpDown[] { gold, food }) { n.Maximum = Doc.TGold.Max; n.Increment = 1000; box.Controls.Add(n); }
            stock = U.Btn("금·병량 적용", 304, 19, 110, 30); box.Controls.Add(stock); box.Controls.Add(new Label { Text = "이민족이 가지고 있는 금과 병량입니다. 시나리오에서는 보통 0입니다.", Left = 424, Top = 26, Width = 404, Height = 20, ForeColor = Color.DimGray });
            box.Controls.Add(U.Lab("침공 예약", 12, 58, 62)); rc.SetBounds(76, 57, 190, 24); box.Controls.Add(U.Lab("부탁한 세력", 280, 58, 76)); rf.SetBounds(358, 57, 190, 24); foreach (ComboBox b in new ComboBox[] { rc, rf }) { b.DropDownStyle = ComboBoxStyle.DropDownList; b.MaxDropDownItems = 20; box.Controls.Add(b); }
            book = U.Btn("예약하기", 562, 54, 100, 30); unbook = U.Btn("예약 취소", 668, 54, 100, 30); box.Controls.Add(book); box.Controls.Add(unbook); book.Click += delegate { Book(); }; unbook.Click += delegate { Unbook(); };
            Shell.Grid(gm, new string[] { "번호", "무장", "상태", "등장하는 해", "죽는 해", "통솔", "무력", "지력", "정치", "역할" }, new int[] { 50, 120, 110, 90, 70, 60, 60, 60, 60, 110 }); gm.MultiSelect = true; gm.SetBounds(12, 90, 812, 222); box.Controls.Add(gm);
            head = U.Btn("우두머리로 정하기", 12, 320, 130, 30); clone = U.Btn("클론 대장을 우두머리로", 148, 320, 200, 30); free = U.Btn("이민족에서 빼기…", 354, 320, 130, 30); box.Controls.Add(clone); box.Controls.Add(head); box.Controls.Add(free);
            box.Controls.Add(new Label { Text = "뺀 무장은 고른 도시의 재야가 됩니다.", Left = 496, Top = 327, Width = 330, Height = 20, ForeColor = Color.DimGray });
            add = U.Btn("무장 넣기…", 12, 358, 140, 30); now.Text = "지금부터"; now.SetBounds(164, 361, 80, 24); now.Checked = true; later.Text = "등장하는 해"; later.SetBounds(248, 361, 92, 24); year.Minimum = d.Year + 1; year.Maximum = Doc.LastYear - 3; year.Value = year.Minimum; year.SetBounds(342, 361, 64, 24); year.Enabled = false;
            life.Text = "수명도 자동으로 맞추기"; life.SetBounds(476, 361, 200, 24); life.Checked = true; life.Enabled = false; box.Controls.AddRange(new Control[] { add, now, later, year, U.Lab("년 1월", 410, 361, 56), life }); sum.SetBounds(12, 394, 812, 28); sum.TextAlign = ContentAlignment.MiddleLeft; box.Controls.Add(sum);
            Button ca = U.Btn("닫기", 758, 638, 90, 30); ca.DialogResult = DialogResult.Cancel; CancelButton = ca; Controls.Add(ca); Controls.Add(new Label { Text = "정한 것은 위쪽 [저장]을 눌러야 파일에 써집니다. 침공 예약은 게임에서 다음 달로 넘어갈 때 출발합니다.", Left = 12, Top = 644, Width = 700, Height = 22, ForeColor = Color.DimGray });
            gt.CurrentCellChanged += delegate { if (!load && gt.CurrentCell != null) { cur = gt.CurrentCell.RowIndex; ShowOne(null); } }; gm.SelectionChanged += delegate { if (!load) Buttons(); }; later.CheckedChanged += delegate { year.Enabled = life.Enabled = later.Checked; };
            stock.Click += delegate { SetStock((int)gold.Value, (int)food.Value); }; head.Click += delegate { MakeHead(); }; clone.Click += delegate { MakeClone(); }; add.Click += delegate { AskAdd(); }; free.Click += delegate { AskFree(); };
            cur = 0; Fill(null);
        }

        public List<int> Picked() { List<int> r = new List<int>(); foreach (DataGridViewRow x in gm.SelectedRows) r.Add((int)x.Tag); r.Sort(); return r; }
        public void Select(int t) { cur = t; Fill(null); }
        void Fill(List<int> pick)
        {
            load = true; gt.Rows.Clear();
            for (int t = 0; t < Doc.NT; t++) gt.Rows.Add(doc.TribeName(t), doc.Name(doc.TribeRuler(t)), doc.TribeMembers(t, false).Count, doc.TribeMembers(t, true).Count, doc.TribeStock(t, Doc.TGold), doc.TribeStock(t, Doc.TFood), doc.HasRaids ? doc.RaidText(t) : "");
            gt.CurrentCell = gt.Rows[cur].Cells[0]; load = false; ShowOne(pick);
        }
        void ShowOne(List<int> pick)
        {
            load = true; box.Text = doc.TribeName(cur); gold.Value = Math.Max(0, Math.Min(gold.Maximum, doc.TribeStock(cur, Doc.TGold))); food.Value = Math.Max(0, Math.Min(food.Maximum, doc.TribeStock(cur, Doc.TFood))); FillRaid(); gm.Rows.Clear(); int top = doc.TribeRuler(cur);
            foreach (bool next in new bool[] { false, true }) foreach (int i in doc.TribeMembers(cur, next))
            {
                Func<string, int> v = delegate(string k) { return Schema.ByKey[k].Get(doc.Gen, i * Doc.Rec); }; bool who = i < 1300;
                int r = gm.Rows.Add(i, doc.Name(i), next ? "앞으로 나올 무장" : doc.TribeOut(i) ? "출진 중" : "지금 있음", next ? (object)doc.JoinYear(i) : who ? (object)v("등장년") : "", who ? (object)v("몰년") : "", v("통솔"), v("무력"), v("지력"), v("정치"), i == top ? "우두머리" : who ? "" : "이름뿐인 무장"); gm.Rows[r].Tag = i; if (next) gm.Rows[r].DefaultCellStyle.ForeColor = Color.RoyalBlue; if (i == top) gm.Rows[r].DefaultCellStyle.Font = U.FB;
            }
            gm.ClearSelection(); if (pick != null) foreach (DataGridViewRow r in gm.Rows) if (pick.Contains((int)r.Tag)) r.Selected = true; load = false; Buttons();
        }
        // 그 이민족이 갈 수 있고 주인이 있는 도시만 보인다
        void FillRaid()
        {
            int c = doc.RaidCity(cur), f = doc.RaidAsk(cur); bool on = doc.HasRaids && !doc.Marching(cur); rc.Items.Clear(); rf.Items.Clear(); rc.Items.Add(new Item(-1, "칠 도시 고르기")); rf.Items.Add(new Item(-1, "없음 (스스로 쳐들어옴)"));
            for (int i = 0; i < Doc.NC; i++) if (doc.CityForce(i) >= 0 && doc.CanRaid(cur, i)) rc.Items.Add(new Item(i, doc.CityLabel(i))); for (int i = 0; i < doc.ForceRuler.Length; i++) if (doc.ForceUsed(i)) rf.Items.Add(new Item(i, doc.ForceName(i)));
            if (rc.Items.Count == 1) { on = false; rc.Items[0] = new Item(-1, "칠 수 있는 도시가 없음"); } PickRaid(c, f); rc.Enabled = rf.Enabled = book.Enabled = on; unbook.Enabled = on && c >= 0;
        }
        public void PickRaid(int c, int f) { rc.SelectedIndex = rf.SelectedIndex = 0; foreach (object o in rc.Items) if (((Item)o).V == c) rc.SelectedItem = o; foreach (object o in rf.Items) if (((Item)o).V == f) rf.SelectedItem = o; }
        public void Book() { int t = cur, c = ((Item)rc.SelectedItem).V, f = ((Item)rf.SelectedItem).V; Do(doc.TribeName(t) + " 침공 예약", null, delegate { doc.SetRaid(t, c, f); }); }
        public void Unbook() { int t = cur; Do(doc.TribeName(t) + " 침공 예약 취소", null, delegate { doc.ClearRaid(t); }); }
        void Buttons()
        {
            List<int> p = Picked(); int top = doc.TribeRuler(cur); head.Enabled = p.Count == 1 && p[0] != top && doc.TribeOf(p[0]) == cur; clone.Text = doc.Name(doc.TribeClone(cur)) + "을(를) 우두머리로"; clone.Enabled = doc.CloneBlock(cur) == null; free.Enabled = p.Count > 0 && !p.Contains(top) && p.TrueForAll(delegate(int i) { return i < 1300; }); sum.ForeColor = Color.Black;
            sum.Text = p.Count == 0 ? "위 표에서 무장을 고르거나 [무장 넣기]를 눌러 주세요. (Ctrl·Shift 로 여러 명)" : p.Contains(top) ? doc.Name(top) + "은(는) 우두머리입니다. 빼려면 먼저 다른 무장이나 클론 대장을 우두머리로 정해 주세요." : p.Count + "명을 골랐습니다.";
        }
        bool Do(string what, List<int> pick, Action a) { if (!run(what, a)) return false; Fill(pick); sum.ForeColor = Color.DarkGreen; sum.Text = what + " — 바꿨습니다."; return true; }
        public void SetStock(int a, int b) { int t = cur; Do(doc.TribeName(t) + " 금·병량 바꾸기", null, delegate { doc.SetTribeStock(t, Doc.TGold, a); doc.SetTribeStock(t, Doc.TFood, b); }); }
        public void MakeHead() { List<int> p = Picked(); if (p.Count != 1) return; int t = cur; Do(doc.TribeName(t) + " 우두머리를 " + doc.Name(p[0]) + "(으)로 바꾸기", p, delegate { doc.TribeSetRuler(t, p[0]); }); }
        public void MakeClone() { int t = cur, old = doc.TribeRuler(t); Do(doc.TribeName(t) + " 우두머리를 " + doc.Name(doc.TribeClone(t)) + "(으)로 바꾸기", new List<int> { old }, delegate { doc.TribeSetClone(t); }); }
        public bool Add(List<int> who) { int t = cur, y = later.Checked ? (int)year.Value : 0; bool l = life.Checked; return Do(doc.TribeName(t) + "에 무장 " + who.Count + "명 넣기", who, delegate { doc.TribeAdd(t, who, y, l); }); }
        public bool Free(List<int> who, int city) { return Do(doc.TribeName(cur) + "에서 무장 " + who.Count + "명 빼기", null, delegate { doc.TribeFree(who, city); }); }
        void AskAdd()
        {
            bool l = later.Checked; int t = cur;
            using (PersonDialog d = new PersonDialog(doc, doc.TribeName(t) + "에 넣을 무장", -1, false, delegate(int i) { return doc.TribeBlock(i, l) == null && doc.TribeOf(i) != t; }, true)) if (d.ShowDialog(this) == DialogResult.OK && d.Many.Count > 0) Add(d.Many);
        }
        void AskFree() { List<int> p = Picked(); if (p.Count == 0) return; using (CityDialog d = new CityDialog(doc, p)) if (d.ShowDialog(this) == DialogResult.OK) Free(p, d.Result); }
    }

    public partial class Shell
    {
        public static void Grid(DataGridView v, string[] cols, int[] w) { Style(v, cols, w); }
        void BuildTribe() { Button b = U.Btn("이민족 편집…", 470, 8, 102, 32); tabs.TabPages[TForce].Controls.Add(b); b.Click += delegate { AskTribe(); }; }
        public TribeDialog NewTribe() { return new TribeDialog(doc, delegate(string what, Action a) { return Try(what, a); }); }
        void AskTribe()
        {
            if (doc == null) { Say("먼저 [파일 열기]로 시나리오나 세이브를 열어 주세요.", true); return; } if (!doc.HasTribes) { Say("이 파일에는 이민족 자료가 없습니다.", true); return; } if (cur >= 0) Settle(); using (TribeDialog d = NewTribe()) d.ShowDialog(this);
        }
    }
}
