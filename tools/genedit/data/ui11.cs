// 삼국지12 PK 편집기 — 전장 고르기
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace GenEdit
{
    public class WarDialog : Form
    {
        Doc doc; int city; WarPics pics; ComboBox when = new ComboBox(); ListBox lb = new ListBox(); PictureBox pb = new PictureBox(); Label none = new Label(), head = new Label(), see = new Label(); bool load;
        public int[] Pick = new int[2];          // 고른 전장: 보통 때, 두 번째 전장을 쓸 때(-1 = 없음)
        bool Two { get { return when.SelectedIndex == 1; } }
        public WarDialog(Doc d, int c, WarPics w)
        {
            doc = d; city = c; pics = w; Pick[0] = d.War(c, false); Pick[1] = d.War(c, true); List<int> from = d.WarFrom(c); string n = d.Names["도시"][c]; U.Dialog(this, n + "에서 싸울 전장", 640, 520);
            Controls.Add(U.Lab("바꿀 때", 12, 12, 52)); when.SetBounds(66, 12, 562, 24); when.DropDownStyle = ComboBoxStyle.DropDownList; when.Items.Add(Pick[1] < 0 ? "이 도시에서 싸울 때" : "보통 때 (그 밖의 곳에서 쳐들어올 때)");
            if (Pick[1] >= 0) when.Items.Add(string.Join("·", from.ConvertAll<string>(delegate(int x) { return d.Names["도시"][x]; }).ToArray()) + "에서 쳐들어올 때"); when.SelectedIndex = 0; when.Enabled = Pick[1] >= 0; Controls.Add(when);
            lb.SetBounds(12, 44, 340, 426); lb.IntegralHeight = false; Controls.Add(lb);
            pb.SetBounds(364, 44, 264, 264); pb.SizeMode = PictureBoxSizeMode.Zoom; pb.BorderStyle = BorderStyle.FixedSingle; pb.BackColor = Color.FromArgb(40, 40, 48); none.Dock = DockStyle.Fill; none.TextAlign = ContentAlignment.MiddleCenter; none.ForeColor = Color.Silver; none.Text = "그림을 찾지 못했습니다"; pb.Controls.Add(none); Controls.Add(pb);
            head.SetBounds(364, 316, 264, 22); head.Font = U.FB; Controls.Add(head); see.SetBounds(364, 340, 264, 130); Controls.Add(see);
            Button back = U.Btn("원래 전장으로", 12, 480, 120, 30), ok = U.Btn("바꾸기", 440, 480, 90, 30), ca = U.Btn("취소", 538, 480, 90, 30); ca.DialogResult = DialogResult.Cancel; ok.DialogResult = DialogResult.OK; CancelButton = ca; Controls.AddRange(new Control[] { back, ok, ca });
            when.SelectedIndexChanged += delegate { Fill(); }; lb.SelectedIndexChanged += delegate { if (load || lb.SelectedItem == null) return; Pick[Two ? 1 : 0] = ((Item)lb.SelectedItem).V; Info(); };
            back.Click += delegate { Select(Doc.WarOrig(city, Two)); }; Fill();
        }
        public void Select(int v) { foreach (object o in lb.Items) if (((Item)o).V == v) { lb.SelectedItem = o; return; } }
        public void When(int k) { when.SelectedIndex = k; }
        void Fill()
        {
            load = true; lb.BeginUpdate(); lb.Items.Clear(); int o = Doc.WarOrig(city, Two), v = Pick[Two ? 1 : 0];
            List<int> l = new List<int>(); for (int c = 0; c < Doc.NC; c++) { l.Add(Doc.WarOrig(c, false)); int t = Doc.WarOrig(c, true); if (t >= 0) l.Add(t); }
            foreach (int k in l) lb.Items.Add(new Item(k, doc.WarName(k) + "   (" + Doc.WarParts(k) + ")" + (k == o ? "   ← 원래" : ""))); lb.EndUpdate(); Select(v); load = false; Info();
        }
        void Info()
        {
            int v = Pick[Two ? 1 : 0]; Bitmap b = pics.Get(v); pb.Image = b; none.Visible = b == null; head.Text = doc.WarName(v); List<string> u = new List<string>();
            foreach (int c in doc.WarUsers(v)) if (c != city) u.Add(doc.Names["도시"][c]); string t = v < Doc.Wars && v >= 0 ? Doc.WarParts(v) + "\n" : "";
            if (u.Count > 0) t += "같은 전장을 쓰는 도시: " + string.Join("·", u.ToArray()) + "\n함께 써도 됩니다. 실행 파일을 고쳐야 하면 저장할 때 물어봅니다.\n"; if (v == 39) t += "성문이 없는 전장입니다.\n";
            if (!Two && Pick[1] >= 0) t += "쳐들어오는 곳에 따라 전장이 둘인 도시입니다. 다른 쪽은 위 «바꿀 때»에서 고릅니다."; see.Text = t;
        }
    }

    public partial class Shell
    {
        Label cWar = new Label(); Button cWarGo; WarPics warPics; bool warLack;
        void BuildWar(Control b)
        {
            b.Controls.Add(U.Lab("전장", 382, 114, 34)); cWar.SetBounds(418, 114, 196, 23); cWar.TextAlign = ContentAlignment.MiddleLeft; b.Controls.Add(cWar);
            cWarGo = U.Btn("전장 바꾸기…", 622, 111, 124, 28); b.Controls.Add(cWarGo); cWarGo.Click += delegate { AskWar(); };
        }
        void ShowWar()
        {
            int c = curC, v = doc.War(c, false), w = doc.War(c, true); cWar.Text = doc.WarName(v) + (w >= 0 ? (w >= 40 ? " / 두 번째" : " / " + doc.WarName(w)) : "");
            cWar.ForeColor = v != Doc.WarOrig(c, false) || (w >= 0 && w != Doc.WarOrig(c, true)) ? Color.RoyalBlue : Color.Black;
        }
        void AskWar()
        {
            if (curC < 0 || doc == null) return; if (arts == null) ArtOpen(); if (warPics == null) warPics = new WarPics(game, arts != null && arts.Count > 0 ? arts[0] : null);
            using (WarDialog d = new WarDialog(doc, curC, warPics)) if (d.ShowDialog(this) == DialogResult.OK) SetWar(d.Pick);
        }
        public bool SetWar(int[] pick)
        {
            int c = curC; bool a = pick[0] != doc.War(c, false), b = pick[1] >= 0 && pick[1] != doc.War(c, true); if (!a && !b) return false;
            return Try(doc.Names["도시"][c] + " 전장 바꾸기", delegate { if (a) doc.SetWar(c, false, pick[0]); if (b) doc.SetWar(c, true, pick[1]); });
        }

        // 두 도시가 같은 전장을 쓰는데 그 기능이 없는 실행 파일. 넣을 수 없는 것은 can 에 넣지 않는다
        List<CityArt> WarNeed(out bool any)
        {
            if (arts == null) ArtOpen(); any = false; List<CityArt> r = new List<CityArt>(); if (arts != null) foreach (CityArt a in arts) if (a.War != null) { any = true; if (!a.War.On) r.Add(a); } return r;
        }
        void WarLook() { bool any; warLack = doc != null && doc.WarShared && WarNeed(out any).Count > 0; }
        // 저장하기 전에 부른다. 저장을 이어 가도 되면 true
        bool WarReady()
        {
            if (!doc.WarShared) { warLack = false; return true; } bool any; List<CityArt> l = WarNeed(out any); string t = "전장 기능";
            if (!any) return MessageBox.Show(this, "두 도시 이상이 같은 전장을 쓰는데, 게임 폴더에 전장 기능을 넣을 수 있는 실행 파일이 없습니다. (스팀판은 코드가 잠겨 있습니다)\n\n이대로 저장하면 다른 도시의 성문 내구로 싸우게 됩니다. 그래도 저장할까요?", t, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
            if (l.Count == 0) { warLack = false; return true; } string n = string.Join("\n  ", l.ConvertAll<string>(delegate(CityArt a) { return a.FileName; }).ToArray());
            if (MessageBox.Show(this, "두 도시 이상이 같은 전장을 씁니다. 게임이 두 도시를 헷갈리지 않도록 실행 파일에 작은 기능을 한 번 넣어야 합니다.\n\n  " + n + "\n\n고치기 전 파일은 «백업» 폴더에 남깁니다. 넣고 저장을 계속할까요?", t, MessageBoxButtons.YesNo) != DialogResult.Yes) return false;
            return WarPut(l);
        }
        public bool WarPut(List<CityArt> l)
        {
            foreach (CityArt a in l)
            {
                Cursor = Cursors.WaitCursor; string err = null; try { a.Apply(a.Now, new List<Doc>(), backups, a.Hooked, true); } catch (Exception e) { err = e.Message; } finally { Cursor = Cursors.Default; }
                if (err != null) { MessageBox.Show(this, "전장 기능을 넣지 못해 저장하지 않았습니다.\n\n" + a.FileName + "\n" + err, "전장 기능"); return false; }
            }
            warLack = false; return true;
        }
    }
}
