// 삼국지12 PK 편집기 — 등장할 때 저절로 들어갈 세력 정하기
// 게임이 원래 보는 값(배우자·부모·혈연·등장년)만 고친다. 해를 바꾸면 생년·몰년도 맞춘다. 근거: ANALYSIS.md 82절
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GenEdit
{
    public class JoinDialog : Form
    {
        Doc doc; Func<string, Action, bool> run; bool load; List<int> all = new List<int>(); const string KAll = "정할 수 있는 무장 모두", KIn = "세력에 들어가는 무장", KNo = "미발견으로 나오는 무장", KPay = "봉급을 받을 무장", KFree = "봉급이 없는 무장", KNew = "이번에 고친 무장", KSel = "고른 무장만";
        ComboBox show = new ComboBox(), to = new ComboBox(); Label n = new Label(), sum = new Label(); Button set, clear; TextBox q = new TextBox(); DataGridView v = new DataGridView();
        RadioButton own = new RadioButton(), fix = new RadioButton(); NumericUpDown year = new NumericUpDown(); CheckBox cut = new CheckBox(), life = new CheckBox(); RadioButton paid = new RadioButton(), free = new RadioButton(); ComboBox rel = new ComboBox();

        public JoinDialog(Doc d, List<int> pick, int force, Func<string, Action, bool> act)
        {
            doc = d; run = act; U.Dialog(this, "자동 임관 정하기", 900, 660); load = true;
            Controls.Add(new Label { Text = "게임은 해마다 1월에 새로 등장하는 무장을 배우자, 부친, 모친, 핏줄이 같은 군주의 순서로 따라가게 합니다. 군주의 부모·자녀·배우자·형제·손자·의형제는 봉급을 받지 않고, 나머지는 받습니다. 세력, 해, 봉급을 고르면 알아서 맞춥니다.", Left = 12, Top = 10, Width = 876, Height = 36 });
            Controls.Add(U.Lab("찾기", 12, 52, 34)); q.SetBounds(48, 52, 150, 24); Controls.Add(q); show.SetBounds(206, 52, 190, 24); show.DropDownStyle = ComboBoxStyle.DropDownList; Controls.Add(show);
            show.Items.AddRange(new object[] { KAll, KIn, KPay, KFree, KNo }); if (!d.IsSave) show.Items.AddRange(new object[] { "미발견", "재야" }); show.Items.Add(KNew);
            n.SetBounds(404, 52, 484, 24); n.TextAlign = ContentAlignment.MiddleLeft; Controls.Add(n);
            v.AllowUserToAddRows = false; v.AllowUserToResizeRows = false; v.RowHeadersVisible = false; v.ReadOnly = true; v.BackgroundColor = Color.White; v.SelectionMode = DataGridViewSelectionMode.FullRowSelect; v.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing; v.ColumnHeadersHeight = 26; v.RowTemplate.Height = 22;
            string[] h = { "번호", "무장", "신분", "등장하는 해", "죽는 해", "등장하는 도시", "들어갈 세력", "봉급", "까닭" }; int[] w = { 46, 86, 60, 84, 60, 96, 126, 146, 152 };
            for (int i = 0; i < h.Length; i++) v.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h[i], Width = w[i], ValueType = typeof(object) }); v.SetBounds(12, 82, 876, 388); Controls.Add(v);
            GroupBox g = new GroupBox { Text = "고른 무장 (Ctrl·Shift 로 여러 명)", Left = 12, Top = 474, Width = 876, Height = 146 }; Controls.Add(g);
            g.Controls.Add(U.Lab("들어갈 세력", 12, 24, 76)); to.SetBounds(90, 24, 190, 24); to.DropDownStyle = ComboBoxStyle.DropDownList; to.DropDownHeight = 400; g.Controls.Add(to);
            for (int f = 0; f < Doc.NF; f++) if (d.ForceUsed(f)) { to.Items.Add(new Item(f, d.ForceName(f))); if (f == force) to.SelectedIndex = to.Items.Count - 1; } if (to.SelectedIndex < 0 && to.Items.Count > 0) to.SelectedIndex = 0;
            set = U.Btn("정하기", 660, 21, 96, 30); clear = U.Btn("원래대로", 762, 21, 104, 30); g.Controls.Add(set); g.Controls.Add(clear);
            g.Controls.Add(U.Lab("등장하는 해", 12, 54, 76)); own.Text = "그대로"; own.SetBounds(90, 54, 66, 24); own.Checked = true; fix.Text = "바꾸기"; fix.SetBounds(160, 54, 66, 24); year.Minimum = d.Year + 1; year.Maximum = Doc.LastYear - 3; year.Value = d.Year + 1; year.SetBounds(228, 54, 64, 24); year.Enabled = false;
            life.Text = "수명도 자동으로 맞추기 (태어난 해와 죽는 해를 함께 옮김)"; life.SetBounds(376, 54, 480, 24); life.Checked = true; g.Controls.AddRange(new Control[] { own, fix, year, U.Lab("년 1월", 296, 54, 60), life });
            g.Controls.Add(U.Lab("봉급", 12, 84, 76)); Panel pp = new Panel(); pp.SetBounds(90, 84, 136, 24); paid.Text = "있음"; paid.SetBounds(0, 0, 66, 24); free.Text = "없음"; free.SetBounds(70, 0, 66, 24); pp.Controls.Add(paid); pp.Controls.Add(free); g.Controls.Add(pp);
            rel.SetBounds(228, 84, 136, 24); rel.DropDownStyle = ComboBoxStyle.DropDownList; g.Controls.Add(rel); paid.CheckedChanged += delegate { Rels(); }; rel.SelectedIndexChanged += delegate { Sum(); }; paid.Checked = true;
            cut.Text = "이미 있는 가족 관계를 끊고 넣기 (필요한 무장만)"; cut.SetBounds(376, 84, 400, 24); g.Controls.Add(cut); sum.SetBounds(12, 109, 856, 34); sum.TextAlign = ContentAlignment.MiddleLeft; g.Controls.Add(sum);
            Button ca = U.Btn("닫기", 798, 624, 90, 30); ca.DialogResult = DialogResult.Cancel; CancelButton = ca; Controls.Add(ca); Controls.Add(new Label { Text = "정한 것은 위쪽 [저장]을 눌러야 파일에 써집니다.", Left = 12, Top = 630, Width = 770, Height = 22, ForeColor = Color.DimGray });
            foreach (int i in pick) if (d.CanJoin(i)) all.Add(i); if (all.Count > 0) show.Items.Add(KSel); show.SelectedIndex = all.Count > 0 ? show.Items.Count - 1 : 0; load = false;
            q.TextChanged += delegate { Fill(null); }; show.SelectedIndexChanged += delegate { Fill(null); }; v.SelectionChanged += delegate { Near(); Sum(); }; to.SelectedIndexChanged += delegate { Sum(); };
            life.CheckedChanged += delegate { Sum(); }; fix.CheckedChanged += delegate { year.Enabled = fix.Checked; Sum(); }; year.ValueChanged += delegate { Sum(); }; set.Click += delegate { Go(false); }; clear.Click += delegate { Go(true); };
            Fill(all.Count > 0 ? all : null);
        }

        void Rels()
        {
            rel.Items.Clear(); rel.Items.AddRange(paid.Checked ? new object[] { new Item(Doc.Paid, "군주의 친척으로"), new Item(Doc.Under, "세력 무장의 자녀로") } : new object[] { new Item(Doc.Sworn, "군주의 의형제로"), new Item(Doc.Child, "군주의 자녀로"), new Item(Doc.Spouse, "군주의 배우자로") }); rel.SelectedIndex = 0;
        }
        // 해를 바꾸지 않을 때는 고른 무장의 지금 해를 보여 준다
        void Near() { if (load || fix.Checked) return; List<int> p = Picked(); if (p.Count > 0) year.Value = Math.Max(year.Minimum, Math.Min(year.Maximum, doc.JoinYear(p[0]))); }
        public List<int> Picked() { List<int> r = new List<int>(); foreach (DataGridViewRow x in v.SelectedRows) r.Add((int)x.Tag); r.Sort(); return r; }
        void Fill(List<int> pick)
        {
            if (load) return; load = true; List<int> sel = pick ?? Picked(); string s = q.Text.Trim(), k = show.Text; v.SuspendLayout(); v.Rows.Clear(); int c = 0; Field st = Schema.ByKey["신분"], at = Schema.ByKey["소재"];
            for (int i = 0; i < Doc.Count; i++)
            {
                if (!doc.CanJoin(i)) continue; bool wait = st.Get(doc.Gen, i * Doc.Rec) == 0; string sn = doc.Show(st, i); if ((k == "미발견" || k == "재야") && sn != k) continue; if (k == KSel && !all.Contains(i)) continue; if (k == KNew && !doc.JoinChanged(i)) continue;
                List<int> fs = wait ? doc.JoinForces(i) : new List<int>(); if (k == KIn && fs.Count == 0) continue; if (k == KNo && (!wait || fs.Count > 0)) continue;
                string py = wait ? doc.JoinPay(i) : ""; if ((k == KPay && py != "있음") || (k == KFree && !py.StartsWith("없음"))) continue; string jn = wait ? doc.JoinName(i) : "지금 " + sn, why = wait ? doc.JoinWhy(i) : "이미 등장함"; if (s != "" && !doc.Name(i).Contains(s) && !(s.Length > 1 && (jn.Contains(s) || why.Contains(s) || py.Contains(s)))) continue;
                int r = v.Rows.Add(i, doc.Name(i), sn, wait ? (object)doc.JoinYear(i) : "", Schema.ByKey["몰년"].Get(doc.Gen, i * Doc.Rec), doc.Show(at, i), jn, py, why); v.Rows[r].Tag = i; if (doc.JoinChanged(i)) v.Rows[r].DefaultCellStyle.ForeColor = Color.Firebrick; else if (fs.Count > 0) v.Rows[r].Cells[6].Style.ForeColor = Color.RoyalBlue; if (py != "") v.Rows[r].Cells[7].Style.BackColor = py == "있음" ? Color.FromArgb(226, 242, 226) : py.StartsWith("없음") ? Color.FromArgb(253, 236, 214) : Color.Empty; c++;
            }
            if (v.SortedColumn != null) v.Sort(v.SortedColumn, v.SortOrder == SortOrder.Descending ? System.ComponentModel.ListSortDirection.Descending : System.ComponentModel.ListSortDirection.Ascending);
            v.ClearSelection(); DataGridViewRow top = null; foreach (DataGridViewRow r in v.Rows) if (sel.Contains((int)r.Tag)) { r.Selected = true; if (top == null) top = r; } if (top != null) v.FirstDisplayedScrollingRowIndex = top.Index;
            v.ResumeLayout(); n.Text = c + "명" + (c == 0 && k == KNew ? " — 아직 고친 무장이 없습니다." : "   (붉은 줄: 이번에 고친 무장)"); load = false; Near(); Sum();
        }
        void Sum()
        {
            if (load) return; List<int> p = Picked(); Item f = to.SelectedItem as Item; set.Enabled = p.Count > 0 && f != null; clear.Enabled = p.Exists(delegate(int i) { return doc.JoinChanged(i); }); sum.ForeColor = Color.Black;
            if (p.Count == 0) { sum.Text = "위 표에서 무장을 골라 주세요."; return; } int hide = 0; foreach (int i in p) if (Schema.ByKey["신분"].Get(doc.Gen, i * Doc.Rec) != 0) hide++;
            sum.Text = "[정하기]를 누르면 " + doc.Name(p[0]) + (p.Count > 1 ? " 등 " + p.Count + "명이 " : ": ") + (fix.Checked ? (int)year.Value + "년 1월" : p.Count == 1 ? doc.JoinYear(p[0]) + "년 1월" : "각자 등장하는 해 1월") + "에 " + (f == null ? "" : f.ToString()) + "에 들어갑니다. 봉급은 " + (paid.Checked ? "있습니다." : "없습니다.") + Life(p) + (hide > 0 ? " 미발견·재야 " + hide + "명은 그때까지 게임에 나오지 않습니다." : "");
        }
        string Life(List<int> p)
        {
            if (!fix.Checked) return ""; if (!life.Checked) return " 수명은 그대로 둡니다."; if (p.Count > 1) return " 수명도 각자 맞춥니다."; int i = p[0], b, m, b0 = Schema.ByKey["생년"].Get(doc.Gen, i * Doc.Rec), m0 = Schema.ByKey["몰년"].Get(doc.Gen, i * Doc.Rec); doc.JoinLife(i, (int)year.Value, out b, out m);
            return b == b0 && m == m0 ? " 수명은 그대로입니다." : " 태어난 해 " + b0 + " → " + b + ", 죽는 해 " + m0 + " → " + m + ".";
        }
        public void Go(bool undo)
        {
            List<int> p = Picked(); Item f = to.SelectedItem as Item; if (p.Count == 0 || (!undo && f == null)) return; int y = fix.Checked ? (int)year.Value : 0; bool c = cut.Checked, lf = life.Checked; int how = ((Item)rel.SelectedItem).V;
            if (!run(undo ? "자동 임관 원래대로 " + p.Count + "명" : "자동 임관: " + f + " " + p.Count + "명", delegate { if (undo) doc.UndoJoin(p); else doc.SetJoin(p, f.V, y, c, how, lf); })) return;
            Fill(p); sum.ForeColor = Color.DarkGreen; sum.Text = undo ? "마지막 저장 상태로 되돌렸습니다." : "정했습니다. 표에서 들어갈 세력, 봉급, 해를 확인해 주세요.";
        }
    }

    public partial class Shell
    {
        void BuildJoin()
        {
            Button b = U.Btn("자동 임관 정하기…", 526, 86, 146, 30); move.Parent.Controls.Add(b); role.Width = 404; b.Click += delegate { AskJoin(Selected(), -1); };
            Button f = U.Btn("자동 임관 정하기…", 336, 8, 130, 32); tabs.TabPages[TForce].Controls.Add(f); f.Click += delegate { AskJoin(new List<int>(), curF); };
        }
        public JoinDialog NewJoin(List<int> pick, int force) { return new JoinDialog(doc, pick, force, delegate(string what, Action a) { return Try(what, a); }); }
        void AskJoin(List<int> pick, int force)
        {
            if (doc == null) { Say("먼저 [파일 열기]로 시나리오나 세이브를 열어 주세요.", true); return; } if (cur >= 0) Settle(); using (JoinDialog d = NewJoin(pick, force)) d.ShowDialog(this);
        }
    }
}
