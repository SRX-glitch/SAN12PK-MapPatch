// 삼국지12 PK 편집기 — 도시·세력·시나리오 화면
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace GenEdit
{
    // 도시를 어느 세력에 줄지 고르기. city = -1 이면 세력을 통째로 넘기는 것
    public class OwnerDialog : Form
    {
        public int Force = -2; public bool Follow; ListBox lb = new ListBox(); RadioButton a = new RadioButton(), b = new RadioButton(); Label see = new Label();
        public OwnerDialog(Doc d, string head, int except, int city)
        {
            U.Dialog(this, head, 460, 560); lb.SetBounds(12, 40, 436, 270); lb.IntegralHeight = false;
            Controls.Add(new Label { Text = "새 주인을 고르세요.", Left = 12, Top = 12, Width = 436, Height = 22 });
            for (int f = 0; f < Doc.NF; f++) if (d.ForceUsed(f) && f != except) lb.Items.Add(new Item(f, d.ForceName(f) + "   (도시 " + d.Cities(f).Count + "곳)"));
            lb.Items.Add(new Item(-1, "주인 없음"));
            GroupBox g = new GroupBox { Left = 12, Top = 318, Width = 436, Height = 190 }; int n = city < 0 ? 0 : d.Staff(city, null).Count, to = city < 0 ? -1 : d.Refuge(city);
            g.Text = city < 0 ? "이렇게 됩니다" : except < 0 ? "이 도시에 있는 무장" : "이 도시에 있는 " + d.ForceName(except) + " 무장 " + n + "명을"; a.SetBounds(12, 22, 412, 24); b.SetBounds(12, 48, 412, 24); a.Checked = true;
            a.Text = "새 주인의 부하로 만들기"; b.Text = to >= 0 ? "원래 세력에 남기기 — " + d.Names["도시"][to] + "(으)로 옮겨 감" : "재야로 만들기"; a.Visible = b.Visible = n > 0;
            see.SetBounds(12, n > 0 ? 80 : 26, 412, n > 0 ? 104 : 156); g.Controls.AddRange(new Control[] { a, b, see });
            Button ok = U.Btn("바꾸기", 260, 518, 90, 30), ca = U.Btn("취소", 358, 518, 90, 30); ca.DialogResult = DialogResult.Cancel; AcceptButton = ok; CancelButton = ca;
            EventHandler show = delegate
            {
                Item x = lb.SelectedItem as Item; bool none = x != null && x.V < 0; a.Enabled = b.Enabled = !none;
                if (city < 0) see.Text = x == null ? "" : none ? "· 도시는 모두 주인 없는 도시가 됩니다.\n· 소속 무장은 모두 있던 도시의 재야가 됩니다." : "· 도시와 소속 무장이 모두 " + d.ForceName(x.V) + " 것이 됩니다.\n· 재야 무장은 그대로 재야로 남습니다.";
                else see.Text = x == null ? "" : d.Moves(city, none ? null : d.ForceName(x.V), a.Checked, null);
            };
            lb.SelectedIndexChanged += show; a.CheckedChanged += show;
            EventHandler go = delegate { Item x = lb.SelectedItem as Item; if (x != null) { Force = x.V; Follow = a.Checked; DialogResult = DialogResult.OK; } };
            ok.Click += go; lb.DoubleClick += go; Controls.AddRange(new Control[] { lb, g, ok, ca });
        }
    }

    // 새 세력 만들기
    public class NewForceDialog : Form
    {
        Doc doc; public int Ruler = -1; public List<int> With = new List<int>(); Button ok; Label warn = new Label(), see = new Label(); GroupBox here;
        Button rb = U.Btn("고르기…", 110, 16, 200, 26); ComboBox city = new ComboBox(), slot = new ComboBox(); ListBox lb = new ListBox();
        NumericUpDown gold = new NumericUpDown(), food = new NumericUpDown(), men = new NumericUpDown(); RadioButton stay = new RadioButton(), join = new RadioButton();
        public int City { get { return ((Item)city.SelectedItem).V; } } public int Slot { get { return ((Item)slot.SelectedItem).V; } } public bool Join { get { return join.Checked; } }
        public int GoldV { get { return (int)gold.Value; } } public int FoodV { get { return (int)food.Value; } } public int Men { get { return (int)men.Value; } }
        public NewForceDialog(Doc d, int startCity)
        {
            doc = d; U.Dialog(this, "새 세력 만들기", 470, 620);
            Controls.Add(U.Lab("군주", 14, 16, 90)); Controls.Add(rb);
            Controls.Add(U.Lab("본거지 도시", 14, 50, 90)); city.SetBounds(110, 50, 345, 24);
            Controls.Add(U.Lab("세력 색", 14, 84, 90)); slot.SetBounds(110, 84, 345, 24);
            foreach (ComboBox c in new ComboBox[] { city, slot }) { c.DropDownStyle = ComboBoxStyle.DropDownList; c.DropDownHeight = 400; Controls.Add(c); }
            for (int c = 0; c < Doc.NC; c++) { city.Items.Add(new Item(c, d.CityLabel(c))); if (c == startCity) city.SelectedIndex = city.Items.Count - 1; }
            if (city.SelectedIndex < 0) city.SelectedIndex = 0;
            // 번호 순으로 모두 보이고, 이 시나리오에서 쓰는 색에는 세력 이름을 적는다. 처음에는 지금 쓰는 색과 가장 다른 색을 골라 둔다
            int first = -1, far = -1;
            for (int f = 0; f < Doc.NF; f++)
            {
                slot.Items.Add(new Item(f, f + "번" + (d.ForceUsed(f) ? "  —  " + d.ForceName(f) + " 사용 중" : ""))); if (d.ForceUsed(f)) continue;
                int m = 999999; Color x = Shell.ForceColor(d.ColorOf(f)); for (int k = 0; k < Doc.NF; k++) if (d.ForceUsed(k)) { Color y = Shell.ForceColor(d.ColorOf(k)); m = Math.Min(m, (x.R - y.R) * (x.R - y.R) + (x.G - y.G) * (x.G - y.G) + (x.B - y.B) * (x.B - y.B)); }
                if (m > far) { far = m; first = f; }
            }
            slot.SelectedIndex = Math.Max(0, first); slot.DrawMode = DrawMode.OwnerDrawFixed; slot.ItemHeight = 19;
            slot.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                e.DrawBackground(); if (e.Index < 0) return; Item it = (Item)slot.Items[e.Index]; Rectangle r = new Rectangle(e.Bounds.Left + 4, e.Bounds.Top + 2, 44, e.Bounds.Height - 5); bool sel = (e.State & DrawItemState.Selected) != 0;
                using (SolidBrush q = new SolidBrush(Shell.ForceColor(doc.ColorOf(it.V)))) e.Graphics.FillRectangle(q, r); e.Graphics.DrawRectangle(Pens.Gray, r);
                TextRenderer.DrawText(e.Graphics, it.ToString(), U.F, new Point(e.Bounds.Left + 54, e.Bounds.Top + 1), !sel && doc.ForceUsed(it.V) ? Color.Gray : e.ForeColor);
            };
            slot.SelectedIndexChanged += delegate { Warn(); };
            NumericUpDown[] ns = { gold, food, men }; string[] nt = { "금", "병량", "병력" }; int[] nv = { 8000, 20000, 10000 }, nm = { 9999999, 99999999, 999999 };
            for (int i = 0; i < 3; i++) { Controls.Add(U.Lab(nt[i], 14 + i * 150, 118, 40)); ns[i].Maximum = nm[i]; ns[i].Value = nv[i]; ns[i].SetBounds(56 + i * 150, 118, 92, 24); Controls.Add(ns[i]); }
            GroupBox g = here = new GroupBox { Left = 14, Top = 150, Width = 441, Height = 160 };
            join.Text = "새 세력의 부하로 만들기"; join.SetBounds(12, 20, 410, 24); join.Checked = true; stay.SetBounds(12, 46, 420, 24); see.SetBounds(12, 76, 420, 78); g.Controls.Add(see); join.CheckedChanged += delegate { Warn(); }; g.Controls.Add(join); g.Controls.Add(stay); Controls.Add(g);
            Controls.Add(U.Lab("따로 골라서 함께 데려올 무장 (다른 도시나 재야도 됩니다)", 14, 316, 440)); lb.SetBounds(14, 342, 330, 156); lb.IntegralHeight = false; lb.SelectionMode = SelectionMode.MultiExtended; Controls.Add(lb);
            Button add = U.Btn("추가…", 355, 342, 100, 28), del = U.Btn("빼기", 355, 376, 100, 28); Controls.Add(add); Controls.Add(del);
            warn.SetBounds(14, 504, 441, 62); warn.ForeColor = Color.Firebrick; Controls.Add(warn);
            ok = U.Btn("만들기", 267, 576, 90, 32); Button ca = U.Btn("취소", 365, 576, 90, 32); ca.DialogResult = DialogResult.Cancel; CancelButton = ca; Controls.Add(ok); Controls.Add(ca);
            rb.Click += delegate
            {
                using (PersonDialog p = new PersonDialog(doc, "군주", Ruler, false, delegate(int i) { return doc.RulerBlock(i) == null; }, false))
                    if (p.ShowDialog(this) == DialogResult.OK) SetRuler(p.Result);
            };
            add.Click += delegate
            {
                using (PersonDialog p = new PersonDialog(doc, "데려올 무장 (Ctrl·Shift 로 여러 명)", -1, false, delegate(int i) { return i != Ruler && !With.Contains(i) && doc.RulerBlock(i) == null; }, true))
                    if (p.ShowDialog(this) == DialogResult.OK) { With.AddRange(p.Many); Fill(); }
            };
            del.Click += delegate { foreach (object o in lb.SelectedItems) With.Remove(((Item)o).V); Fill(); };
            city.SelectedIndexChanged += delegate { Warn(); }; ok.Click += delegate { if (Ruler < 0) { MessageBox.Show(this, "군주를 골라 주세요.", Text); return; } DialogResult = DialogResult.OK; };
            Warn();
        }
        public void SetRuler(int i) { Ruler = i; With.Remove(i); rb.Text = doc.Name(i) + "  (" + doc.Show(Schema.ByKey["신분"], i) + (doc.ForceOf(i) >= 0 ? ", " + doc.ForceName(doc.ForceOf(i)) : "") + ")"; Fill(); }
        void Fill() { lb.Items.Clear(); foreach (int i in With) lb.Items.Add(new Item(i, doc.Name(i) + "   (" + doc.Show(Schema.ByKey["신분"], i) + ")")); Warn(); }
        void Warn()
        {
            string t = ""; int f = doc.CityForce(City), to = doc.Refuge(City); List<int> skip = new List<int>(With); if (Ruler >= 0) skip.Add(Ruler); int n = doc.Staff(City, skip).Count;
            here.Text = f < 0 ? "이 도시에 있는 무장 (주인 없는 도시)" : "이 도시에 있는 " + doc.ForceName(f) + " 무장 " + n + "명을"; join.Enabled = stay.Enabled = n > 0;
            stay.Text = f < 0 || to >= 0 ? "원래 세력에 남기기" + (to >= 0 ? " — " + doc.Names["도시"][to] + "(으)로 옮겨 감" : "") : "재야로 만들기 (원래 세력에 남은 도시가 없음)"; see.Text = doc.Moves(City, Ruler >= 0 ? doc.Name(Ruler) + "군" : "새 세력", join.Checked, skip);
            if (f >= 0 && doc.Cities(f).Count == 1) t += doc.ForceName(f) + "의 마지막 도시입니다. 만들면 " + doc.ForceName(f) + "은(는) 없어집니다.\n";
            if (Ruler >= 0) { int s = Schema.ByKey["신분"].Get(doc.Gen, Ruler * Doc.Rec); if (s == 5) t += "사망한 무장입니다. 다시 살아 있는 것으로 바꿉니다.\n"; if (s == 0) t += "아직 등장하지 않은 무장입니다. 바로 등장시킵니다.\n"; }
            bool taken = doc.ForceUsed(Slot); if (taken) t = doc.ForceName(Slot) + " 색이라 고를 수 없습니다. 세력 이름이 없는 색을 골라 주세요.\n" + t; ok.Enabled = !taken;
            warn.Text = t;
        }
    }

    public partial class Shell
    {
        TabControl tabs = new TabControl(); Button back; List<State> steps = new List<State>();
        DataGridView gc = new DataGridView(), gf = new DataGridView(), gr = new DataGridView(); int curC = -1, curF = -1; bool wload;
        Dictionary<Field, NumericUpDown> nc = new Dictionary<Field, NumericUpDown>(), nf = new Dictionary<Field, NumericUpDown>();
        Label cHead = new Label(), fHead = new Label(), sNote = new Label(); ComboBox cGov = new ComboBox(), fState8 = new ComboBox(); ComboBox[] cFac = new ComboBox[12], cLv = new ComboBox[12];   // 시설 칸: 건물, 단계
        ListBox cList = new ListBox();
        Button cOwn, cCall, fNew, fDel, fRul, sSlot; Panel pc = new Panel(), pf = new Panel(), ps = new Panel();
        TextBox sTitle = new TextBox(), sStory = new TextBox(); NumericUpDown sYear = new NumericUpDown(), sMonth = new NumericUpDown(); Label sLeft = new Label(); bool sBad;

        const int TForce = 1, TCity = 2;                       // 위쪽 화면 순서: 무장, 세력, 도시, 보물, 시나리오
        void BuildTabs()
        {
            tabs.SetBounds(6, 46, ClientSize.Width - 12, ClientSize.Height - 52); tabs.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
            foreach (string t in new string[] { "   무장   ", "   세력   ", "   도시   ", "   보물   ", "   시나리오   " }) tabs.TabPages.Add(new TabPage(t) { BackColor = SystemColors.Control });
            Controls.Add(tabs); IntPtr h = tabs.Handle; foreach (TabPage p in tabs.TabPages) p.Size = tabs.DisplayRectangle.Size;
            tabs.SelectedIndexChanged += delegate { bulk.Enabled = undo.Enabled = doc != null && cur >= 0 && tabs.SelectedIndex == 0; if (doc != null) WorldFill(); if (tabs.SelectedIndex == TCity) SideShow(); };
        }

        void Step(string what) { steps.Add(doc.Snap(what)); if (steps.Count > 30) steps.RemoveAt(0); }
        void Mark() { State s = steps[steps.Count - 1]; s.After = doc.Snap(s.What); }
        void StepBack()
        {
            if (doc == null || steps.Count == 0) return; if (cur >= 0) Settle(); State s = steps[steps.Count - 1];
            if ((s.After == null || !doc.At(s.After)) && MessageBox.Show(this, "취소할 작업: " + s.What + "\n\n그 뒤에 직접 고친 숫자나 글자도 함께 취소됩니다. 계속할까요?", "방금 작업 취소", MessageBoxButtons.YesNo) != DialogResult.Yes) return; steps.RemoveAt(steps.Count - 1);
            doc.Back(s); FillForceFilter(); WorldFill(); int c = cur; Refill(); if (c >= 0) ShowGen(cur); g.Invalidate(); Enable(); Say("취소했습니다: " + s.What, false);
        }

        // 세력·도시처럼 여러 자료를 함께 고치는 일
        public bool Try(string what, Action a)
        {
            State s = doc.Snap(what);
            try { a(); } catch (Exception e) { doc.Back(s); WorldFill(); MessageBox.Show(this, e.Message, "바꾸지 않았습니다"); return false; }
            steps.Add(s); if (steps.Count > 30) steps.RemoveAt(0); Mark();
            FillForceFilter(); WorldFill(); Refill(); if (cur >= 0) ShowGen(cur); g.Invalidate(); Enable(); Say(what + " — 아직 저장하지 않았습니다.", false); return true;
        }

        void FillForceFilter()
        {
            bool l = loading; loading = true; Item o = fForce.SelectedItem as Item; int v = o == null ? -2 : o.V;
            fForce.Items.Clear(); fForce.Items.Add(new Item(-2, "모든 세력"));
            for (int i = 0; i < doc.ForceRuler.Length; i++) if (doc.ForceName(i) != "") fForce.Items.Add(new Item(i, doc.ForceName(i)));
            fForce.Items.Add(new Item(-1, "소속 없음")); fForce.SelectedIndex = 0;
            foreach (object x in fForce.Items) if (((Item)x).V == v) { fForce.SelectedItem = x; break; }
            loading = l;
        }

        static void Style(DataGridView v, string[] cols, int[] w)
        {
            v.AllowUserToAddRows = false; v.AllowUserToResizeRows = false; v.AllowUserToDeleteRows = false; v.RowHeadersVisible = false; v.MultiSelect = false; v.SelectionMode = DataGridViewSelectionMode.FullRowSelect; v.BackgroundColor = Color.White;
            v.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing; v.ColumnHeadersHeight = 26; v.RowTemplate.Height = 22; v.ReadOnly = true;
            for (int i = 0; i < cols.Length; i++) v.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = cols[i], Width = w[i], ValueType = typeof(object) });
        }

        NumericUpDown Num(Control p, string t, int x, int y, int lw, int w, int max)
        {
            p.Controls.Add(U.Lab(t, x, y, lw)); NumericUpDown n = new NumericUpDown { Maximum = max, Left = x + lw, Top = y, Width = w, ThousandsSeparator = max > 9999 }; p.Controls.Add(n);
            n.Enter += delegate { n.Select(0, n.Text.Length); }; return n;
        }

        // ---------- 도시 ----------
        void BuildCity()
        {
            TabPage t = tabs.TabPages[TCity]; int h = t.ClientSize.Height;
            Style(gc, new string[] { "번호", "도시", "종류", "주인", "태수", "무장", "병력", "치안" }, new int[] { 40, 54, 78, 112, 78, 42, 74, 48 });
            gc.SetBounds(6, 74, 548, h - 80); gc.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom; t.Controls.Add(gc);
            pc.SetBounds(566, 40, t.ClientSize.Width - 572, h - 46); pc.AutoScroll = true; pc.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right; t.Controls.Add(pc);
            GroupBox b = new GroupBox { Text = "주인과 태수", Left = 0, Top = 0, Width = 760, Height = 92 }; pc.Controls.Add(b);
            cHead.SetBounds(12, 22, 520, 24); cHead.Font = U.FB; cHead.TextAlign = ContentAlignment.MiddleLeft; b.Controls.Add(cHead);
            cOwn = U.Btn("도시 주인 바꾸기…", 590, 20, 156, 30); b.Controls.Add(cOwn); b.Controls.Add(U.Lab("태수", 12, 56, 40)); cGov.SetBounds(54, 56, 190, 24); cGov.DropDownStyle = ComboBoxStyle.DropDownList; cGov.DropDownHeight = 400; b.Controls.Add(cGov);
            b.Controls.Add(U.Lab("종류", 262, 56, 36)); cKind.SetBounds(300, 56, 96, 24); cKind.DropDownStyle = ComboBoxStyle.DropDownList; b.Controls.Add(cKind); cKindNote.SetBounds(402, 56, 350, 24); cKindNote.TextAlign = ContentAlignment.MiddleLeft; cKindNote.ForeColor = Color.DimGray; b.Controls.Add(cKindNote);
            cKind.SelectedIndexChanged += delegate { if (wload || curC < 0 || cKind.SelectedIndex < 0) return; Doc.CityKind.Set(doc.P(0x82), curC * Doc.YR, cKind.SelectedIndex); KindNote(); CityRow(curC); Enable(); };
            b = new GroupBox { Text = "병력·병기·방어", Left = 0, Top = 98, Width = 760, Height = 146 }; pc.Controls.Add(b);
            for (int i = 0; i < Doc.CityNums.Length; i++)
            {
                Field f = Doc.CityNums[i]; NumericUpDown n = Num(b, f.Label, 12 + (i % 5) * 148, 22 + i / 5 * 30, 48, 86, f.Max); nc[f] = n;
                Hook(n, delegate(int v) { if (curC >= 0) { f.Set(doc.P(0x82), curC * Doc.YR, v); CityRow(curC); } });
            }
            b.Controls.Add(U.Lab("재해", 12, 114, 48)); cIll.SetBounds(60, 114, 86, 24); cIll.DropDownStyle = ComboBoxStyle.DropDownList; cIll.Items.AddRange(Doc.IllNames); b.Controls.Add(cIll);
            Label gn = U.Lab("흐린 성문·관은 이 전장에 없습니다.", 158, 114, 218); gn.ForeColor = Color.DimGray; b.Controls.Add(gn); BuildWar(b);
            cIll.SelectedIndexChanged += delegate { if (wload || curC < 0) return; doc.SetIll(curC, cIll.SelectedIndex); Enable(); };
            b = cFacBox = new GroupBox { Left = 0, Top = 250, Width = 760, Height = 128 }; pc.Controls.Add(b);
            for (int k = 0; k < 12; k++)
            {
                int kk = k; ComboBox c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DropDownHeight = 400, Left = 34 + (k % 4) * 184, Top = 22 + k / 4 * 33, Width = 92 }, l = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Left = 130 + (k % 4) * 184, Top = 22 + k / 4 * 33, Width = 44 }; for (int v = 1; v <= 5; v++) l.Items.Add(v); b.Controls.Add(l); cLv[k] = l; b.Controls.Add(U.Lab((k + 1).ToString(), 12 + (k % 4) * 184, c.Top, 22)); b.Controls.Add(c); cFac[k] = c;
                EventHandler set = delegate
                {
                    if (wload || curC < 0 || c.SelectedIndex < 0) return; int kind = c.SelectedIndex - 1, v = kind < 0 ? -1 : kind * 5 + Math.Max(0, l.SelectedIndex);
                    if (v != doc.Facility(curC, kk)) Try(doc.Names["도시"][curC] + " 시설 바꾸기", delegate { doc.SetFacility(curC, kk, v); });
                };
                foreach (ComboBox x in new ComboBox[] { c, l }) { ComboBox y = x; y.SelectedIndexChanged += set; y.MouseWheel += delegate(object s, MouseEventArgs e) { if (!y.DroppedDown) ((HandledMouseEventArgs)e).Handled = true; }; }
            }
            cTechBox = new GroupBox { Left = 0, Top = 384, Width = 580, Height = Math.Max(300, pc.Height - 388) }; pc.Controls.Add(cTechBox); b = cTechBox;
            cTech.SetBounds(12, 22, 556, b.Height - 34); cTech.IntegralHeight = false; cTech.CheckOnClick = true; cTech.HorizontalScrollbar = true; b.Controls.Add(cTech);
            cTech.ItemCheck += delegate(object s, ItemCheckEventArgs e)
            {
                if (wload || curC < 0) return; List<int> l = doc.Techs(curC); int v = ((Item)cTech.Items[e.Index]).V;
                if (e.NewValue == CheckState.Checked) { if (l.Count >= Doc.MaxTech) { e.NewValue = CheckState.Unchecked; Say("도시 기술은 " + Doc.MaxTech + "개까지 넣을 수 있습니다.", true); return; } l.Add(v); } else l.Remove(v);
                doc.SetTechs(curC, l); TechHead(); Enable(); Say("", false);
            };
            b = new GroupBox { Text = "무장 (두 번 누르면 열기)", Left = 586, Top = 384, Width = 174, Height = cTechBox.Height }; pc.Controls.Add(b);
            cList.SetBounds(8, 58, 158, b.Height - 70); cList.IntegralHeight = false; b.Controls.Add(cList);
            cCall = U.Btn("무장 데려오기…", 8, 22, 158, 30); b.Controls.Add(cCall);
            gc.CurrentCellChanged += delegate { if (!wload && gc.CurrentCell != null) PickCity((int)gc.Rows[gc.CurrentCell.RowIndex].Tag); };
            cOwn.Click += delegate { AskOwner(); };
            cGov.SelectedIndexChanged += delegate { if (wload || curC < 0 || cGov.SelectedItem == null) return; int v = ((Item)cGov.SelectedItem).V; if (v != doc.CityGov[curC]) Try(doc.Names["도시"][curC] + " 태수 바꾸기", delegate { doc.SetGov(curC, v); if (doc.CityGov[curC] != v) throw new Exception("군주나 군단장이 있는 도시는 그 사람이 태수를 맡습니다."); }); };
            cList.DoubleClick += delegate { Item x = cList.SelectedItem as Item; if (x != null) GoGen(x.V); };
            cCall.Click += delegate
            {
                using (PersonDialog p = new PersonDialog(doc, "데려올 무장 (Ctrl·Shift 로 여러 명)", -1, false, delegate(int i) { return doc.MoveBlock(i) == null && !(doc.InCity(curC).Contains(i)) && (doc.CityOwned(curC) || !doc.FreeIn(curC).Contains(i)); }, true))
                    if (p.ShowDialog(this) == DialogResult.OK) Try(doc.Names["도시"][curC] + "에 무장 " + p.Many.Count + "명 데려오기", delegate { foreach (int i in p.Many) doc.MoveTo(i, curC, true); });
            };
        }

        ComboBox cKind = new ComboBox(), cIll = new ComboBox(); Label cKindNote = new Label(); GroupBox cTechBox, cFacBox; CheckedListBox cTech = new CheckedListBox();
        void KindNote() { string[] n = doc.Names["도시종류설명"]; int k = Doc.CityKind.Get(doc.P(0x82), curC * Doc.YR); cKindNote.Text = k < n.Length ? n[k] : ""; }
        void TechHead() { cTechBox.Text = "도시 기술 (" + doc.Techs(curC).Count + "개, " + Doc.MaxTech + "개까지)   앞은 필요한 건물과 레벨 합계: 시2 = 시장 2"; }

        void Hook(NumericUpDown n, Action<int> set)
        {
            Action<int> go = delegate(int v) { if (wload || doc == null) return; set(v); Enable(); };
            n.ValueChanged += delegate { go((int)n.Value); };
            n.TextChanged += delegate { int v; if (!wload && int.TryParse(n.Text.Replace(",", ""), out v) && v >= n.Minimum && v <= n.Maximum) go(v); };
        }

        void GoGen(int i) { bool l = loading; loading = true; q.Text = ""; fForce.SelectedIndex = 0; fState.SelectedIndex = 0; fKind.SelectedIndex = 0; fChg.Checked = false; loading = l; tabs.SelectedIndex = 0; Refill(); SelectGen(i); }

        void AskOwner()
        {
            if (curC < 0) return; int f = doc.CityForce(curC); string n = doc.Names["도시"][curC];
            using (OwnerDialog d = new OwnerDialog(doc, n + "의 새 주인", f, curC))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (f >= 0 && doc.Cities(f).Count == 1 && MessageBox.Show(this, doc.ForceName(f) + "의 마지막 도시입니다. 계속하면 " + doc.ForceName(f) + "은(는) 없어집니다. 계속할까요?", "마지막 도시", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                Try(n + "의 주인을 " + (d.Force < 0 ? "없음" : doc.ForceName(d.Force)) + "(으)로 바꾸기", delegate { doc.SetOwner(curC, d.Force, d.Follow); });
            }
        }

        void CityRow(int c)
        {
            int f = doc.CityForce(c); object[] v = { c, doc.Names["도시"][c], doc.Names["도시종류"][Doc.CityKind.Get(doc.P(0x82), c * Doc.YR)], f < 0 ? "주인 없음" : doc.ForceName(f), doc.CityGov[c] < 0 ? "" : doc.Name(doc.CityGov[c]), doc.InCity(c).Count, Doc.Troops.Get(doc.P(0x82), c * Doc.YR), Doc.Order.Get(doc.P(0x82), c * Doc.YR) };
            DataGridViewRow r = gc.Rows[CityLine(c)]; for (int k = 0; k < v.Length; k++) r.Cells[k].Value = v[k];
            r.DefaultCellStyle.ForeColor = f < 0 ? Color.Gray : Color.Black;
        }

        void ShowCity()
        {
            bool l = wload; wload = true;
            try
            {
                int c = curC; if (c < 0) return; int f = doc.CityForce(c); byte[] y = doc.P(0x82);
                cHead.Text = doc.Names["도시"][c] + "   —   " + (f < 0 ? "주인 없음" : doc.ForceName(f)) + (doc.CityGov[c] >= 0 ? "   —   태수 " + doc.Name(doc.CityGov[c]) : "");
                foreach (KeyValuePair<Field, NumericUpDown> kv in nc) { int v = kv.Key.Get(y, c * Doc.YR); bool gate = Array.IndexOf(Doc.Gates, kv.Key) >= 0, none = gate && v < 0; kv.Value.Minimum = 0; kv.Value.Maximum = Math.Max(kv.Key.Max, v); kv.Value.Value = none ? 0 : v; kv.Value.Enabled = gate ? !none : f >= 0 || kv.Key == Doc.Order; }
                if (cKind.Items.Count == 0) foreach (string x in doc.Names["도시종류"]) cKind.Items.Add(x);
                cKind.SelectedIndex = Doc.CityKind.Get(y, c * Doc.YR); cIll.SelectedIndex = doc.Ill(c); KindNote(); TechHead(); ShowWar();
                List<int> tk = doc.Techs(c); int keep = cTech.TopIndex; cTech.BeginUpdate(); cTech.Items.Clear(); string[] tn = doc.Names["도시기술"], td = doc.Names["도시기술설명"], ne = doc.Names["도시기술조건"];
                for (int k = 0; k < tn.Length; k++) { bool has = tk.Contains(k), real = !doc.TechName(k).EndsWith("번 기술"); if (real || has) cTech.Items.Add(new Item(k, (k < ne.Length && ne[k] != "" ? ne[k] + "   " : "") + doc.TechName(k) + (real ? "  —  " + td[k] : "")), has); }
                cTech.EndUpdate(); if (keep > 0) cTech.TopIndex = keep;
                List<int> here = doc.InCity(c); here.Sort(delegate(int a, int b) { return doc.CityGov[c] == a ? -1 : doc.CityGov[c] == b ? 1 : a - b; });
                cGov.Items.Clear(); cList.Items.Clear();
                foreach (int i in here) { cGov.Items.Add(new Item(i, doc.Name(i))); cList.Items.Add(new Item(i, doc.Name(i) + (doc.Roles(i) != "" ? "  (" + doc.Roles(i) + ")" : ""))); }
                foreach (object o in cGov.Items) if (((Item)o).V == doc.CityGov[c]) cGov.SelectedItem = o;
                cGov.Enabled = !doc.IsSave && f >= 0; cOwn.Enabled = !doc.IsSave; cCall.Enabled = true; if (f < 0) foreach (int i in doc.FreeIn(c)) cList.Items.Add(new Item(i, doc.Name(i) + "  (재야)"));
                int m = Doc.MaxFac.Get(y, c * Doc.YR); cFacBox.Text = "시설 (이 도시는 " + m + "칸, 빈칸은 아직 짓지 않은 자리)   건물과 단계(1~5)";
                for (int k = 0; k < 12; k++)
                {
                    if (cFac[k].Items.Count == 0) { cFac[k].Items.Add(new Item(-1, "빈칸")); for (int v = 0; v < 8; v++) cFac[k].Items.Add(doc.FacKind(v)); }
                    int cv = doc.Facility(c, k); bool built = cv >= 0 && cv < 40; cFac[k].SelectedIndex = built ? cv / 5 + 1 : 0; cLv[k].SelectedIndex = built ? cv % 5 : -1; cFac[k].Enabled = k < m; cLv[k].Enabled = k < m && built;
                }
            }
            finally { wload = l; }
        }

        // ---------- 세력 ----------
        void BuildForce()
        {
            TabPage t = tabs.TabPages[TForce]; int h = t.ClientSize.Height;
            fNew = U.Btn("새 세력 만들기…", 6, 8, 118, 32); fRul = U.Btn("군주 바꾸기…", 128, 8, 100, 32); fDel = U.Btn("세력 없애기…", 232, 8, 100, 32); t.Controls.AddRange(new Control[] { fNew, fRul, fDel });
            Style(gf, new string[] { "번호", "군주", "도시", "무장", "병력", "금", "병량", "신용" }, new int[] { 46, 80, 50, 50, 84, 84, 94, 56 });
            gf.SetBounds(6, 48, 566, h - 54); gf.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom; t.Controls.Add(gf);
            pf.SetBounds(584, 4, t.ClientSize.Width - 590, h - 10); pf.AutoScroll = true; pf.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right; t.Controls.Add(pf);
            GroupBox b = new GroupBox { Text = "세력", Left = 0, Top = 0, Width = 740, Height = 130 }; pf.Controls.Add(b);
            fHead.SetBounds(12, 22, 716, 34); b.Controls.Add(fHead);
            Field[] fs = { Doc.Gold, Doc.Food, Doc.Credit };
            for (int i = 0; i < 3; i++)
            {
                Field f = fs[i]; NumericUpDown n = Num(b, f.Label, 12 + i * 170, 62, 40, 110, f.Max); nf[f] = n;
                Hook(n, delegate(int v) { if (curF < 0) return; if (f == Doc.Credit) f.Set(doc.P(0x87), curF * Doc.FR, v); else if (doc.MainCorps(curF) >= 0) f.Set(doc.P(0x85), doc.MainCorps(curF) * Doc.CR, v); ForceRow(gf.CurrentCell == null ? -1 : gf.CurrentCell.RowIndex); });
            }
            b.Controls.Add(U.Lab("국호", 12, 94, 40)); fState8.SetBounds(52, 94, 110, 24); fState8.DropDownStyle = ComboBoxStyle.DropDownList; fState8.DropDownHeight = 400; b.Controls.Add(fState8);
            fState8.SelectedIndexChanged += delegate { if (wload || curF < 0 || fState8.SelectedItem == null) return; Doc.State8.Set(doc.P(0x87), curF * Doc.FR, ((Item)fState8.SelectedItem).V); Enable(); };
            Label note = U.Lab("", 180, 94, 540); note.Text = "금과 병량은 군주가 직접 다스리는 군단의 것입니다."; note.ForeColor = Color.DimGray; b.Controls.Add(note);
            b = new GroupBox { Text = "외교 (칸을 두 번 눌러 고칩니다. 상대 쪽도 함께 바뀝니다)", Left = 0, Top = 138, Width = 740, Height = h - 154, Anchor = AnchorStyles.Left | AnchorStyles.Top }; pf.Controls.Add(b);
            Style(gr, new string[] { "상대 세력", "우호도 (0~100)", "동맹 남은 개월", "정전 남은 개월" }, new int[] { 190, 160, 160, 160 }); gr.ReadOnly = false; gr.Columns[0].ReadOnly = true; gr.SelectionMode = DataGridViewSelectionMode.CellSelect; gr.SetBounds(12, 24, 714, b.Height - 36); b.Controls.Add(gr);
            gf.CurrentCellChanged += delegate { if (!wload && gf.CurrentCell != null) { curF = (int)gf.Rows[gf.CurrentCell.RowIndex].Tag; ShowForce(); } };
            gr.CellEndEdit += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (wload || curF < 0) return; int o = (int)gr.Rows[e.RowIndex].Tag, v; object raw = gr.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
                try { if (!int.TryParse(raw == null ? "" : raw.ToString().Trim(), out v)) throw new Exception("숫자를 적어 주세요."); if (v != doc.Relation(curF, o, e.ColumnIndex - 1)) { doc.SetRelation(curF, o, e.ColumnIndex - 1, v); Enable(); Say("", false); } }
                catch (Exception x) { Say(x.Message, true); }
                gr.Rows[e.RowIndex].Cells[e.ColumnIndex].Value = doc.Relation(curF, o, e.ColumnIndex - 1);
            };
            fNew.Click += delegate { AskNew(); }; fDel.Click += delegate { AskRemove(); };
            fRul.Click += delegate
            {
                if (curF < 0) return; int f = curF, k = doc.MainCorps(f);
                using (PersonDialog p = new PersonDialog(doc, doc.ForceName(f) + "의 새 군주", -1, false, delegate(int i) { return doc.ForceOf(i) == f && doc.ForceRuler[f] != i && Schema.ByKey["신분"].Get(doc.Gen, i * Doc.Rec) == 3 && Schema.ByKey["군단"].Get(doc.Gen, i * Doc.Rec) == k; }, false))
                    if (p.ShowDialog(this) == DialogResult.OK) Try("군주를 " + doc.Name(p.Result) + "(으)로 바꾸기", delegate { doc.ChangeRuler(f, p.Result); });
            };
        }

        void AskNew()
        {
            using (NewForceDialog d = new NewForceDialog(doc, curC))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (Try("새 세력 " + doc.Name(d.Ruler) + "군 만들기", delegate { doc.CreateForce(d.Slot, d.Ruler, d.City, d.Join, d.With, d.GoldV, d.FoodV, d.Men); })) { curC = d.City; curF = d.Slot; WorldFill(); }
            }
        }

        void AskRemove()
        {
            if (curF < 0) return; int f = curF;
            using (OwnerDialog d = new OwnerDialog(doc, doc.ForceName(f) + " 없애기: 도시와 무장을 받을 세력", f, -1))
                if (d.ShowDialog(this) == DialogResult.OK) Try(doc.ForceName(f) + " 없애기", delegate { doc.RemoveForce(f, d.Force); });
        }

        void ForceRow(int r)
        {
            if (r < 0) return; int f = (int)gf.Rows[r].Tag, k = doc.MainCorps(f), men = 0; List<int> cs = doc.Cities(f); foreach (int c in cs) men += Doc.Troops.Get(doc.P(0x82), c * Doc.YR);
            object[] v = { f, doc.Name(doc.ForceRuler[f]), cs.Count, doc.Members(f).Count, men, k < 0 ? 0 : Doc.Gold.Get(doc.P(0x85), k * Doc.CR), k < 0 ? 0 : Doc.Food.Get(doc.P(0x85), k * Doc.CR), Doc.Credit.Get(doc.P(0x87), f * Doc.FR) };
            for (int i = 0; i < v.Length; i++) gf.Rows[r].Cells[i].Value = v[i];
        }

        void ShowForce()
        {
            bool l = wload; wload = true;
            try
            {
                pf.Enabled = curF >= 0; if (curF < 0) { fHead.Text = ""; gr.Rows.Clear(); return; }
                int f = curF, k = doc.MainCorps(f); List<string> cs = new List<string>(); foreach (int c in doc.Cities(f)) cs.Add(doc.Names["도시"][c]);
                fHead.Text = doc.ForceName(f) + "   —   도시 " + cs.Count + "곳: " + string.Join(", ", cs.ToArray());
                foreach (KeyValuePair<Field, NumericUpDown> kv in nf) { int v = kv.Key == Doc.Credit ? kv.Key.Get(doc.P(0x87), f * Doc.FR) : k < 0 ? 0 : kv.Key.Get(doc.P(0x85), k * Doc.CR); kv.Value.Maximum = Math.Max(kv.Key.Max, v); kv.Value.Value = Math.Max(0, v); }
                fState8.Items.Clear(); fState8.Items.Add(new Item(-1, "없음")); string[] n = doc.Names["국호"]; for (int i = 0; i < n.Length; i++) if (n[i].Trim() != "") fState8.Items.Add(new Item(i, n[i] + " (" + i + ")"));
                int s = Doc.State8.Get(doc.P(0x87), f * Doc.FR); fState8.SelectedIndex = 0; foreach (object o in fState8.Items) if (((Item)o).V == s) fState8.SelectedItem = o;
                gr.Rows.Clear();
                for (int o = 0; o < Doc.NF; o++) if (o != f && doc.ForceUsed(o)) { int r = gr.Rows.Add(doc.ForceName(o), doc.Relation(f, o, 0), doc.Relation(f, o, 1), doc.Relation(f, o, 2)); gr.Rows[r].Tag = o; }
            }
            finally { wload = l; }
        }

        // ---------- 시나리오 ----------
        void BuildScen()
        {
            TabPage t = tabs.TabPages[TScen]; ps.SetBounds(6, 8, 900, 560); t.Controls.Add(ps);
            ps.Controls.Add(U.Lab("제목", 6, 6, 60)); sTitle.SetBounds(70, 6, 240, 24); ps.Controls.Add(sTitle);
            sYear = Num(ps, "시작 연도", 6, 40, 64, 80, 511); sYear.Minimum = 1; sMonth = Num(ps, "월", 170, 40, 24, 56, 12); sMonth.Minimum = 1;
            ps.Controls.Add(U.Lab("해설", 6, 76, 60)); sStory.SetBounds(70, 76, 560, 190); sStory.Multiline = true; sStory.ScrollBars = ScrollBars.Vertical; ps.Controls.Add(sStory); sLeft.SetBounds(640, 76, 240, 60); ps.Controls.Add(sLeft);
            sSlot = U.Btn("다른 시나리오 자리에 덮어쓰기…", 70, 286, 230, 32); ps.Controls.Add(sSlot);
            sNote.SetBounds(70, 330, 780, 120); sNote.ForeColor = Color.DimGray; ps.Controls.Add(sNote);
            Hook(sYear, delegate(int v) { if (!doc.IsSave) doc.Year = v; }); Hook(sMonth, delegate(int v) { if (!doc.IsSave) doc.Month = v; });
            sTitle.TextChanged += delegate { ScenText(); }; sStory.TextChanged += delegate { ScenText(); };
            sSlot.Click += delegate { AskSlot(); };
        }
        static string Room(string x) { int n = 0; foreach (char c in x) n += c < 128 ? 1 : 2; n = (Doc.HTextLen - n) / 2; return n >= 0 ? "앞으로 한글 " + n + "자를 더 쓸 수 있습니다." : "한글 " + -n + "자를 줄여 주세요."; }
        void ScenText()
        {
            if (wload || doc == null || doc.IsSave) return; sBad = false;
            try { if (sTitle.Text != doc.Title) doc.SetTitle(sTitle.Text); sTitle.BackColor = SystemColors.Window; Say("", false); } catch (Exception e) { sTitle.BackColor = Color.MistyRose; Say(e.Message, true); sBad = true; }
            string x = sStory.Text.Replace("\r\n", "\n");
            try { if (x != doc.Story) doc.SetStory(x); sStory.BackColor = SystemColors.Window; if (!sBad) Say("", false); } catch (Exception e) { sStory.BackColor = Color.MistyRose; Say(e.Message, true); sBad = true; }
            sLeft.Text = Room(x); Enable();
        }
        void ShowScen()
        {
            bool l = wload; wload = true;
            try
            {
                ps.Enabled = !doc.IsSave; sTitle.Text = doc.Title; sYear.Value = Math.Max(1, doc.Year); sMonth.Value = Math.Min(12, doc.Month); sStory.Text = doc.IsSave ? "" : doc.Story.Replace("\n", "\r\n"); sTitle.BackColor = sStory.BackColor = SystemColors.Window; sBad = false;
                sLeft.Text = Room(doc.IsSave ? "" : doc.Story);
                sNote.Text = doc.IsSave ? "세이브를 열었습니다. 시나리오 정보와 세력 만들기는 시나리오 파일에서만 쓸 수 있습니다." : "원래 시나리오를 남겨 두고 싶으면, 안 쓰는 시나리오 자리에 덮어쓰세요. 덮어쓴 시나리오는 먼저 백업합니다.\n시나리오를 바꿔도 이미 진행 중인 세이브는 바뀌지 않습니다.\n시작 연도를 바꿔도 무장의 신분(미등장, 사망 등)과 있는 곳은 그대로입니다. 필요하면 무장 화면에서 따로 옮겨 주세요.";
            }
            finally { wload = l; }
        }
        void AskSlot()
        {
            if (Blocked()) return;
            using (OpenDialog d = new OpenDialog(game, cp, true))
            {
                d.Text = "덮어쓸 시나리오 고르기"; if (d.ShowDialog(this) != DialogResult.OK) return;
                string n = Path.GetFileName(d.Result), t = Doc.ReadTitle(d.Result, cp);
                if (MessageBox.Show(this, n + " 「" + t + "」 자리를 지금 내용 「" + doc.Title + "」(으)로 덮어씁니다.\n원래 내용은 먼저 백업합니다. 계속할까요?", "덮어쓰기 확인", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                if (!WarReady()) return; try { doc.SaveToSlot(d.Result, backups, baseData); } catch (Exception e) { MessageBox.Show(this, "저장하지 못했습니다.\n\n" + e.Message, "삼국지12 PK 편집기"); return; }
                if (OpenPath(d.Result)) Say(n + " 자리에 저장하고, 그 파일을 열었습니다.", false);
            }
        }
        bool Blocked()
        {
            if (cur >= 0) Settle(); if (bad.Count == 0 && !sBad) return false;
            MessageBox.Show(this, "붉게 표시된 글자 칸을 먼저 고쳐 주세요.", "삼국지12 PK 편집기"); return true;
        }

        public void WorldFill()
        {
            if (doc == null) return; wload = true;
            try
            {
                doc.Check();
                if (gc.RowCount != Doc.NC) { gc.RowCount = 0; gc.Rows.Add(Doc.NC); for (int c = 0; c < Doc.NC; c++) gc.Rows[c].Tag = c; } for (int c = 0; c < Doc.NC; c++) CityRow(c);
                if (curC < 0) curC = 0; CityFind(cNone ? -1 : curC);
                gf.Rows.Clear(); int at = -1;
                for (int f = 0; f < Doc.NF; f++) if (doc.ForceUsed(f)) { int r = gf.Rows.Add(); gf.Rows[r].Tag = f; ForceRow(r); if (f == curF) at = r; }
                if (at < 0 && gf.RowCount > 0) at = 0; curF = at < 0 ? -1 : (int)gf.Rows[at].Tag; if (at >= 0) gf.CurrentCell = gf.Rows[at].Cells[0];
                fNew.Enabled = fDel.Enabled = fRul.Enabled = !doc.IsSave; ShowCity(); ShowForce(); ShowScen(); if (tabs.SelectedIndex == TItem) ItemFill();
            }
            finally { wload = false; }
        }
        // 4 = 도시 화면의 도시 그림, 5 = 도시 화면의 지도
        public void ShowTab(int k) { if (k == 4) tArt.Checked = true; if (k == 5) tMap.Checked = true; tabs.SelectedIndex = k == 6 ? TItem : k >= 4 ? TCity : k == 3 ? TScen : k; }
    }
}
