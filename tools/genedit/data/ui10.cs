// 삼국지12 PK 편집기 — 다른 자료 가져오기 화면
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace GenEdit
{
    public class PackDialog : Form
    {
        Doc doc; Codec cp; Func<string, Action, bool> run; Pack pack; List<PackRow> plan = new List<PackRow>(); bool load;
        public ListView src = new ListView(); public DataGridView gv = new DataGridView(); public RadioButton rItem = new RadioButton(), rGen = new RadioButton(); public CheckBox cBody = new CheckBox(), cText = new CheckBox(); public CheckBox[] cPart = new CheckBox[Doc.GenParts.Length]; public ComboBox put = new ComboBox(); public Button go; Button all, none; Label sum = new Label(), putL; Panel pItem = new Panel(), pGen = new Panel();

        public PackDialog(Doc d, string game, Codec c, bool gens, Func<string, Action, bool> act)
        {
            doc = d; cp = c; run = act; U.Dialog(this, "다른 자료 가져오기", 1080, 660);
            Controls.Add(new Label { Text = "1. 자료 파일을 고르세요. (그 파일은 바뀌지 않습니다)", Left = 12, Top = 10, Width = 340, Height = 20 }); src.SetBounds(12, 34, 330, 566); src.View = View.Details; src.FullRowSelect = true; src.MultiSelect = false; src.HideSelection = false; src.Columns.Add("자료", 200); src.Columns.Add("파일", 104); Controls.Add(src);
            string sc = game == null ? null : Path.Combine(game, "Scenario"); ListViewGroup a = new ListViewGroup("보물·무장 자료 (게임 폴더의 Scenario)"), b = new ListViewGroup("Scenario 폴더의 시나리오"), e = new ListViewGroup("PK 시나리오"), m = new ListViewGroup("게임에서 등록한 것"); src.Groups.AddRange(new ListViewGroup[] { a, m, b, e });
            if (sc != null && Directory.Exists(sc))
            {
                foreach (string f in Directory.GetFiles(sc, "Sce*Data.s12", SearchOption.AllDirectories)) { string up = Path.GetFileName(Path.GetDirectoryName(f)); AddSrc(up == "Scenario" ? Path.GetFileName(f) : up, f, a); } AddScen(sc, b);
            }
            if (game != null) AddScen(Path.Combine(game, "PK\\Scenario"), e); string mk = Path.Combine(Path.GetDirectoryName(Shell.SaveDir()), "EDITPK\\MakeItemData.s12"); if (File.Exists(mk)) AddSrc("등록한 보물", mk, m);
            Button br = U.Btn("다른 곳에서 찾기…", 12, 614, 140, 32); Controls.Add(br); br.Click += delegate { using (OpenFileDialog o = new OpenFileDialog { Filter = "보물·무장 자료, 시나리오, 세이브|*.s12;*.dat|모든 파일|*.*", Title = "가져올 자료" }) if (o.ShowDialog(this) == DialogResult.OK) { AddSrc(Path.GetFileName(o.FileName), o.FileName, a); src.Items[src.Items.Count - 1].Selected = true; } };
            Controls.Add(new Label { Text = "2. 무엇을 가져올지 고르세요.", Left = 360, Top = 10, Width = 200, Height = 20 }); rItem.Text = "보물"; rItem.SetBounds(360, 34, 60, 24); rGen.Text = "무장"; rGen.SetBounds(424, 34, 60, 24); rItem.Checked = !gens; rGen.Checked = gens; Controls.Add(rItem); Controls.Add(rGen);
            pItem.SetBounds(496, 32, 574, 28); pGen.SetBounds(496, 32, 574, 28); Controls.Add(pItem); Controls.Add(pGen); cBody.Text = "효과·특기·가치·그림"; cBody.SetBounds(0, 2, 160, 24); cText.Text = "설명 글"; cText.SetBounds(166, 2, 90, 24); cBody.Checked = cText.Checked = true; pItem.Controls.Add(cBody); pItem.Controls.Add(cText);
            int[] px = { 0, 82, 176, 256, 352 }, pw = { 80, 92, 78, 94, 100 }; for (int i = 0; i < cPart.Length; i++) { cPart[i] = new CheckBox { Text = Doc.GenParts[i], Left = px[i], Top = 2, Width = pw[i], Height = 24, Checked = i == 0 }; pGen.Controls.Add(cPart[i]); cPart[i].CheckedChanged += delegate { Plan(); }; }
            Shell.Grid(gv, new string[] { "번호", "이름", "할 일", "내용" }, new int[] { 48, 110, 110, 380 }); gv.Columns.Insert(0, new DataGridViewCheckBoxColumn { HeaderText = "", Width = 30 }); gv.SetBounds(360, 66, 708, 500); Controls.Add(gv);
            gv.CellClick += delegate(object s, DataGridViewCellEventArgs v) { if (v.RowIndex >= 0 && v.ColumnIndex == 0) Tick(gv.Rows[v.RowIndex], !(bool)gv.Rows[v.RowIndex].Cells[0].Value); }; gv.KeyDown += delegate(object s, KeyEventArgs v) { if (v.KeyCode == Keys.Space && gv.CurrentRow != null) { bool on = !(bool)gv.CurrentRow.Cells[0].Value; foreach (DataGridViewRow r in gv.SelectedRows) Tick(r, on); v.Handled = true; } }; gv.MultiSelect = true;
            all = U.Btn("모두 체크", 360, 572, 80, 28); none = U.Btn("모두 끄기", 444, 572, 80, 28); Controls.Add(all); Controls.Add(none); all.Click += delegate { TickAll(true); }; none.Click += delegate { TickAll(false); };
            putL = U.Lab("새로 추가하는 보물은", 548, 574, 124); put.SetBounds(674, 574, 200, 24); put.DropDownStyle = ComboBoxStyle.DropDownList; put.Items.AddRange(new object[] { "자료에 적힌 도시에 숨기기", "게임에 안 나오게 두기" }); put.SelectedIndex = 0; Controls.Add(putL); Controls.Add(put);
            sum.SetBounds(360, 610, 490, 40); sum.TextAlign = ContentAlignment.MiddleLeft; Controls.Add(sum); go = U.Btn("가져오기", 868, 614, 100, 32); Button ca = U.Btn("닫기", 978, 614, 90, 32); ca.DialogResult = DialogResult.Cancel; CancelButton = ca; Controls.Add(go); Controls.Add(ca);
            src.SelectedIndexChanged += delegate { if (src.SelectedItems.Count > 0) Pick((string)src.SelectedItems[0].Tag); }; rItem.CheckedChanged += delegate { Plan(); }; cBody.CheckedChanged += delegate { Plan(); }; cText.CheckedChanged += delegate { Plan(); }; go.Click += delegate { Import(); }; Plan();
        }
        void AddSrc(string t, string f, ListViewGroup g) { src.Items.Add(new ListViewItem(new string[] { t, Path.GetFileName(f) }, g) { Tag = f }); }
        void AddScen(string dir, ListViewGroup g)
        {
            if (!Directory.Exists(dir)) return; List<string> l = new List<string>(Directory.GetFiles(dir, "Scenario*.dat")); l.Sort(delegate(string x, string y) { return x.Length != y.Length ? x.Length - y.Length : string.CompareOrdinal(x, y); });
            foreach (string f in l) { if (Path.GetFileName(f).ToLower() == "scenario0.dat") continue; string t; try { t = Doc.ReadTitle(f, cp); } catch (Exception) { continue; } if (t != null) AddSrc(t == "" ? "(제목 없음)" : t, f, g); }
        }

        public void Pick(string path)
        {
            load = true;
            try { pack = Pack.Load(path); bool i = pack.Items != null, n = pack.Gens != null; rItem.Enabled = i; rGen.Enabled = n; if (!i) rGen.Checked = true; else if (!n) rItem.Checked = true; }
            catch (Exception e) { pack = null; sum.ForeColor = Color.Firebrick; sum.Text = "읽지 못했습니다: " + e.Message; load = false; gv.Rows.Clear(); plan.Clear(); go.Enabled = false; return; }
            load = false; Plan();
        }
        bool[] Parts() { bool[] r = new bool[cPart.Length]; for (int i = 0; i < r.Length; i++) r[i] = cPart[i].Checked; return r; }
        void Plan()
        {
            if (load || go == null) return; bool it = rItem.Checked; pItem.Visible = putL.Visible = put.Visible = it; pGen.Visible = !it; gv.Rows.Clear(); plan.Clear(); sum.ForeColor = Color.Black; go.Enabled = false;
            if (pack == null) { sum.Text = "왼쪽에서 파일을 고르면 가져올 수 있는 것이 위에 나옵니다."; return; }
            int same; plan = it ? doc.PlanItems(pack, cBody.Checked, cText.Checked, out same) : doc.PlanGens(pack, Parts(), out same); List<PackRow> top = plan.FindAll(delegate(PackRow w) { return w.How == 1; }); top.AddRange(plan.FindAll(delegate(PackRow w) { return w.How != 1; })); plan = top; int[] n = new int[4]; load = true;
            foreach (PackRow w in plan)
            {
                n[w.How]++; int r = gv.Rows.Add(w.How < 2, w.To, w.Name, new string[] { "내용 바꾸기", "새로 추가", "덮어쓰기", "가져올 수 없음" }[w.How], w.Note); gv.Rows[r].Tag = w; if (w.How == 1) gv.Rows[r].DefaultCellStyle.ForeColor = Color.RoyalBlue; if (w.How == 2) gv.Rows[r].DefaultCellStyle.ForeColor = Color.Firebrick; if (w.How == 3) gv.Rows[r].DefaultCellStyle.ForeColor = Color.Gray;
            }
            load = false; string u = it ? "개" : "명"; sum.Text = (plan.Count == 0 ? "가져올 것이 없습니다." : "새로 추가 " + n[1] + u + ", 내용 바꾸기 " + n[0] + u + (n[2] > 0 ? ", 덮어쓰기 " + n[2] + u : "") + (n[3] > 0 ? ", 가져올 수 없음 " + n[3] + u : "") + ".") + (same > 0 ? " 이미 같은 " + same + u + "는 뺐습니다." : ""); go.Enabled = n[0] + n[1] + n[2] > 0;
        }
        void Tick(DataGridViewRow r, bool on) { r.Cells[0].Value = on && ((PackRow)r.Tag).How != 3; }
        public void TickAll(bool on) { foreach (DataGridViewRow r in gv.Rows) Tick(r, on); }
        public bool Import()
        {
            List<PackRow> l = new List<PackRow>(); foreach (DataGridViewRow r in gv.Rows) if ((bool)r.Cells[0].Value) l.Add((PackRow)r.Tag); bool it = rItem.Checked; if (pack == null) return false; Pack p = pack; bool b = cBody.Checked, t = cText.Checked; bool[] g = Parts(); int w = put.SelectedIndex;
            if (!run((it ? "보물 " + l.Count + "개" : "무장 " + l.Count + "명") + " 가져오기", delegate { if (it) doc.ImportItems(p, l, b, t, w); else doc.ImportGens(p, l, g); })) return false;
            Plan(); sum.ForeColor = Color.DarkGreen; sum.Text = (it ? "보물 " + l.Count + "개를" : "무장 " + l.Count + "명을") + " 가져왔습니다. 창을 닫고 확인한 뒤 위쪽 [저장]을 누르세요."; return true;
        }
    }

    public partial class Shell
    {
        void BuildPack() { Button b = U.Btn("다른 자료 가져오기…", 830, 8, 132, 32); Controls.Add(b); status.Left = 970; status.Width = ClientSize.Width - 978; b.Click += delegate { AskPack(); }; }
        public PackDialog NewPack() { return new PackDialog(doc, game, cp, tabs.SelectedIndex == 0, delegate(string what, Action a) { return Try(what, a); }); }
        void AskPack() { if (doc == null) { Say("먼저 [파일 열기]로 시나리오나 세이브를 열어 주세요.", true); return; } if (cur >= 0) Settle(); using (PackDialog d = NewPack()) d.ShowDialog(this); }
    }
}
