// 삼국지12 PK 편집기 — 친애·혐오를 여러 무장에게 한꺼번에
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GenEdit
{
    public class BondDialog : Form
    {
        Doc doc; Action<byte[], string> commit; public List<int> Who, To = new List<int>();
        ListBox a = new ListBox(), b = new ListBox(); public RadioButton[] Op = new RadioButton[6]; public CheckBox Both = new CheckBox(), Push = new CheckBox();
        GroupBox gb; DataGridView v = new DataGridView(); Label sum = new Label(); Button ok, same; byte[] next;
        static readonly string[] Ops = { "친애에 넣기", "친애에서 빼기", "친애 모두 비우기", "혐오에 넣기", "혐오에서 빼기", "혐오 모두 비우기" };

        public BondDialog(Doc d, List<int> who, Action<byte[], string> apply)
        {
            doc = d; Who = new List<int>(who); commit = apply; U.Dialog(this, "친애·혐오 한꺼번에 고치기", 860, 640);
            GroupBox ga = Side("고칠 무장", 12, a, Who); gb = Side("상대 무장", 292, b, To);
            same = U.Btn("왼쪽과 똑같이", 166, 218, 92, 27); gb.Controls.Add(same); same.Click += delegate { To.Clear(); To.AddRange(Who); Fill(); };
            GroupBox go = new GroupBox { Text = "할 일", Left = 572, Top = 8, Width = 276, Height = 254 }; Controls.Add(go);
            for (int i = 0; i < 6; i++) { Op[i] = new RadioButton { Text = Ops[i], Left = i < 3 ? 12 : 142, Top = 24 + (i % 3) * 28, Width = 130, Height = 24 }; go.Controls.Add(Op[i]); Op[i].CheckedChanged += delegate(object s, EventArgs e) { if (((RadioButton)s).Checked) See(); }; }
            Both.SetBounds(12, 122, 256, 24); Both.Text = "상대 쪽 목록도 똑같이 (서로)"; Both.Checked = true; go.Controls.Add(Both);
            Push.SetBounds(12, 150, 256, 24); Push.Text = "자리가 없으면 1번 칸을 지우고 넣기"; go.Controls.Add(Push);
            Both.CheckedChanged += delegate { See(); }; Push.CheckedChanged += delegate { See(); };
            go.Controls.Add(new Label { Text = "한 사람당 친애 5명, 혐오 5명까지입니다.\n친애에 넣으면 혐오에서는 빠지고, 혐오에 넣으면 친애에서 빠집니다.", Left = 12, Top = 182, Width = 256, Height = 62, ForeColor = Color.DimGray });
            sum.SetBounds(12, 268, 836, 24); sum.Font = U.FB; sum.TextAlign = ContentAlignment.MiddleLeft; Controls.Add(sum);
            v.AllowUserToAddRows = false; v.AllowUserToResizeRows = false; v.RowHeadersVisible = false; v.ReadOnly = true; v.BackgroundColor = Color.White; v.SelectionMode = DataGridViewSelectionMode.FullRowSelect; v.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing; v.ColumnHeadersHeight = 26; v.RowTemplate.Height = 22;
            string[] h = { "무장", "친애 (바꾼 뒤)", "혐오 (바꾼 뒤)", "자리가 없어 못 넣은 상대" }; int[] w = { 90, 280, 280, 164 };
            for (int i = 0; i < 4; i++) v.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h[i], Width = w[i], SortMode = DataGridViewColumnSortMode.NotSortable });
            v.SetBounds(12, 296, 836, 292); Controls.Add(v);
            ok = U.Btn("적용", 660, 598, 90, 32); Button ca = U.Btn("닫기", 758, 598, 90, 32); ca.DialogResult = DialogResult.Cancel; CancelButton = ca; Controls.Add(ok); Controls.Add(ca);
            Controls.Add(new Label { Text = "적용한 뒤에도 창이 남아 있어 이어서 고칠 수 있습니다. 파일은 [저장]을 눌러야 바뀝니다.", Left = 12, Top = 602, Width = 630, Height = 24, ForeColor = Color.DimGray });
            ok.Click += delegate { Do(); }; Op[0].Checked = true; Fill();
        }

        GroupBox Side(string t, int x, ListBox l, List<int> set)
        {
            GroupBox g = new GroupBox { Text = t, Left = x, Top = 8, Width = 268, Height = 254 }; Controls.Add(g);
            l.SetBounds(12, 22, 246, 190); l.IntegralHeight = false; l.SelectionMode = SelectionMode.MultiExtended; g.Controls.Add(l);
            Button add = U.Btn("추가…", 12, 218, 72, 27), del = U.Btn("빼기", 89, 218, 72, 27); g.Controls.Add(add); g.Controls.Add(del);
            add.Click += delegate
            {
                using (PersonDialog p = new PersonDialog(doc, t + " (여러 명은 Ctrl·Shift, «조조군»처럼 세력으로도 찾기)", -1, false, delegate(int i) { return !set.Contains(i); }, true))
                    if (p.ShowDialog(this) == DialogResult.OK) { set.AddRange(p.Many); Fill(); }
            };
            del.Click += delegate { foreach (object o in l.SelectedItems) set.Remove(((Item)o).V); Fill(); };
            return g;
        }

        public void Fill()
        {
            foreach (ListBox l in new ListBox[] { a, b })
            {
                l.BeginUpdate(); l.Items.Clear();
                foreach (int i in l == a ? Who : To) l.Items.Add(new Item(i, doc.Name(i) + "   (" + (doc.ForceOf(i) >= 0 ? doc.ForceName(doc.ForceOf(i)) : doc.Show(Schema.ByKey["신분"], i)) + ")"));
                l.EndUpdate();
            }
            See();
        }

        int K { get { for (int i = 0; i < 6; i++) if (Op[i].Checked) return i; return 0; } }
        string List(byte[] gen, int i, bool like) { List<string> r = new List<string>(); foreach (int x in Doc.Bonds(gen, i, like)) if (x >= 0) r.Add(x < Doc.Count ? doc.Name(x) : x + "번"); return r.Count == 0 ? "없음" : string.Join(", ", r.ToArray()); }

        // 적용하면 어떻게 되는지 미리 계산해 보여 준다
        void See()
        {
            int k = K; bool clear = k % 3 == 2; gb.Enabled = !clear; Push.Enabled = k % 3 == 0;
            List<int[]> full = new List<int[]>(); next = Doc.BondAll(doc.Gen, Who, To, k < 3, k % 3, Both.Checked, Push.Checked && Push.Enabled, full);
            Dictionary<int, string> no = new Dictionary<int, string>(); foreach (int[] f in full) no[f[0]] = (no.ContainsKey(f[0]) ? no[f[0]] + ", " : "") + doc.Name(f[1]);
            v.Rows.Clear(); int n = 0;
            for (int i = 0; i < Doc.Count; i++)
            {
                bool c = false; for (int o = 0xb8; o < 0xe0 && !c; o++) c = next[i * Doc.Rec + o] != doc.Gen[i * Doc.Rec + o];
                if (c) n++; if (!c && !no.ContainsKey(i)) continue;
                int r = v.Rows.Add(doc.Name(i), List(next, i, true), List(next, i, false), no.ContainsKey(i) ? no[i] : "");
                if (no.ContainsKey(i)) v.Rows[r].Cells[3].Style.ForeColor = Color.Firebrick;
            }
            v.ClearSelection(); ok.Enabled = n > 0;
            sum.Text = Who.Count == 0 ? "고칠 무장을 추가해 주세요." : !clear && To.Count == 0 ? "상대 무장을 추가해 주세요." : n == 0 ? "바뀌는 무장이 없습니다." + (no.Count > 0 ? " 자리가 없는 무장 " + no.Count + "명." : "") : "적용하면 " + n + "명이 바뀝니다." + (no.Count > 0 ? " 자리가 없어 못 넣는 무장 " + no.Count + "명." : "");
            sum.ForeColor = no.Count > 0 ? Color.Firebrick : Color.Black;
        }
        public void Do() { if (!ok.Enabled) return; commit(next, Ops[K]); See(); sum.ForeColor = Color.DarkGreen; sum.Text = "적용했습니다. 이어서 고치거나 창을 닫으세요."; }
    }

    public partial class Shell
    {
        public BondDialog NewBonds()
        {
            return new BondDialog(doc, Selected(), delegate(byte[] gen, string what)
            {
                Step("친애·혐오: " + what); doc.Gen = gen; Mark();
                int c = cur; Refill(); ShowGen(c); g.Invalidate(); Enable(); Say("친애·혐오를 고쳤습니다. 아직 저장하지 않았습니다.", false);
            });
        }
        void AskBonds() { if (doc == null || cur < 0) return; Settle(); using (BondDialog d = NewBonds()) d.ShowDialog(this); }
    }
}
