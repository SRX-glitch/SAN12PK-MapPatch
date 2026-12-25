// 삼국지12 PK 편집기 — 보물 화면
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GenEdit
{
    // 보물 그림: 0~178 = resfiles_01.bin 의 5번째 묶음, 179~199 = resfiles_additem20_pk.bin. 256x256 B·G·R·A, 머리 0x2c
    public class ItemPics
    {
        const int Main = 179; string game; Dictionary<int, Bitmap> cache = new Dictionary<int, Bitmap>();
        public ItemPics(string g) { game = g; }
        public Bitmap Get(int id)
        {
            Bitmap b; if (game == null || id < 0) return null; if (cache.TryGetValue(id, out b)) return b;
            try { b = Read(id); } catch (Exception) { b = null; }
            if (cache.Count > 60) cache.Clear();          // 화면에 떠 있을 수 있어 지우기만 하고 없애지는 않는다
            cache[id] = b; return b;
        }
        Bitmap Read(int id)
        {
            bool add = id >= Main; int k = add ? id - Main : id;
            using (FileStream f = new FileStream(Path.Combine(game, add ? "resfiles_additem20_pk.bin" : "resfiles_01.bin"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long at = BitConverter.ToUInt32(Faces.At(f, 16 + (add ? 0 : 8 * 4), 4), 0); byte[] h = Faces.At(f, at, 8);
                if (h[0] != 'L' || h[1] != 'I' || k >= BitConverter.ToInt32(h, 4)) return null;
                byte[] e = Faces.At(f, at + 0x20 + 8 * k, 8); if (BitConverter.ToInt32(e, 4) != 256 * 256 * 4 + 0x2c) return null;
                byte[] raw = Faces.At(f, at + BitConverter.ToUInt32(e, 0) + 0x2c, 256 * 256 * 4);
                using (Bitmap full = new Bitmap(256, 256, PixelFormat.Format32bppArgb))
                {
                    BitmapData d = full.LockBits(new Rectangle(0, 0, 256, 256), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); Marshal.Copy(raw, 0, d.Scan0, raw.Length); full.UnlockBits(d);
                    int n = raw[(250 * 256 + 250) * 4 + 3] == 0 ? 240 : 256;      // 대부분 240x240 이고 나머지는 빈 자리
                    return full.Clone(new Rectangle(0, 0, n, n), PixelFormat.Format32bppArgb);
                }
            }
        }
    }

    public partial class Shell
    {
        const int TItem = 3, TScen = 4; DataGridView gi = new DataGridView(); int curI = -1; Panel pi = new Panel(); TextBox iq = new TextBox(), iName = new TextBox(), iText = new TextBox(); ComboBox iWhere = new ComboBox(), iKind = new ComboBox(), iForce = new ComboBox(), iCity = new ComboBox(), iK = new ComboBox(), iE = new ComboBox(), iS = new ComboBox();
        NumericUpDown iV, iW; Label iN = new Label(), iHead = new Label(), iAt = new Label(), iNote = new Label(); Button iGive, iStore, iHide, iOut, iSet; bool iload; Doc itemDoc; GroupBox iBox; PictureBox iPic = new PictureBox(); Label iNoPic = new Label(); ItemPics pics;

        void BuildItem()
        {
            TabPage t = tabs.TabPages[TItem]; int h = t.ClientSize.Height; t.Controls.Add(U.Lab("찾기", 6, 8, 36)); iq.SetBounds(44, 8, 150, 24); t.Controls.Add(iq);
            iWhere.Items.AddRange(new object[] { new Item(-1, "모든 보물"), new Item(0, "무장이 가진 것"), new Item(1, "세력 창고에 있는 것"), new Item(2, "도시에 숨겨진 것"), new Item(3, "게임에 안 나오는 것") }); iWhere.SetBounds(200, 8, 150, 24);
            iKind.Items.Add(new Item(-1, "모든 종류")); for (int k = 0; k < Doc.ItemKinds.Length; k++) iKind.Items.Add(new Item(k, Doc.ItemKinds[k])); iKind.SetBounds(356, 8, 100, 24); iN.SetBounds(466, 8, 90, 23); iN.TextAlign = ContentAlignment.MiddleLeft; t.Controls.Add(iN);
            foreach (ComboBox b in new ComboBox[] { iWhere, iKind }) { b.DropDownStyle = ComboBoxStyle.DropDownList; b.MaxDropDownItems = 24; b.SelectedIndex = 0; t.Controls.Add(b); b.SelectedIndexChanged += delegate { if (!iload) ItemFill(); }; } iq.TextChanged += delegate { if (!iload) ItemFill(); }; FindKeys(iq, gi);
            Style(gi, new string[] { "번호", "이름", "종류", "효과", "특기", "가치", "있는 곳", "주인·도시" }, new int[] { 44, 116, 50, 84, 60, 42, 98, 140 }); gi.MultiSelect = true; gi.SetBounds(6, 38, 654, h - 44); gi.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom; t.Controls.Add(gi);
            gi.SelectionChanged += delegate { if (!iload) ItemPick(); };
            pi.SetBounds(668, 4, t.ClientSize.Width - 674, h - 10); pi.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom; pi.AutoScroll = true; t.Controls.Add(pi);
            iHead.SetBounds(4, 4, 400, 24); iHead.Font = new Font("맑은 고딕", 12f, FontStyle.Bold); pi.Controls.Add(iHead); iAt.SetBounds(4, 32, 400, 22); pi.Controls.Add(iAt);
            pics = new ItemPics(game); iPic.SetBounds(416, 67, 242, 242); iPic.SizeMode = PictureBoxSizeMode.Zoom; iPic.BorderStyle = BorderStyle.FixedSingle; iPic.BackColor = Color.FromArgb(40, 40, 48); pi.Controls.Add(iPic);
            iNoPic.Dock = DockStyle.Fill; iNoPic.TextAlign = ContentAlignment.MiddleCenter; iNoPic.ForeColor = Color.Silver; iPic.Controls.Add(iNoPic);
            GroupBox a = new GroupBox { Text = "있는 곳 바꾸기 (여러 개를 골라 한꺼번에 해도 됩니다)", Left = 4, Top = 60, Width = 400, Height = 190 }; pi.Controls.Add(a);
            iGive = U.Btn("무장에게 주기…", 12, 24, 150, 30); a.Controls.Add(iGive); a.Controls.Add(new Label { Text = "그 무장이 가지고 시작합니다.", Left = 172, Top = 31, Width = 220, Height = 20, ForeColor = Color.DimGray });
            iForce.SetBounds(12, 66, 150, 24); iStore = U.Btn("이 세력 창고에 넣기", 172, 62, 150, 30); iCity.SetBounds(12, 106, 150, 24); iHide = U.Btn("이 도시에 숨기기", 172, 102, 150, 30); iOut = U.Btn("게임에 안 나오게 하기", 12, 144, 150, 30); a.Controls.AddRange(new Control[] { iForce, iStore, iCity, iHide, iOut });
            a.Controls.Add(new Label { Text = "아무도 갖지 않고 찾을 수도 없습니다.", Left = 172, Top = 151, Width = 220, Height = 20, ForeColor = Color.DimGray });
            GroupBox e = iBox = new GroupBox { Text = "보물 내용 (하나만 골랐을 때)", Left = 4, Top = 260, Width = 400, Height = 270 }; pi.Controls.Add(e);
            e.Controls.Add(U.Lab("이름", 12, 26, 76)); iName.SetBounds(90, 26, 150, 24); iName.MaxLength = 12; e.Controls.Add(iName); e.Controls.Add(new Label { Text = "한글 6자까지", Left = 250, Top = 30, Width = 120, Height = 20, ForeColor = Color.DimGray });
            e.Controls.Add(U.Lab("종류", 12, 58, 76)); iK.SetBounds(90, 58, 100, 24); e.Controls.Add(U.Lab("효과", 12, 90, 76)); iE.SetBounds(90, 90, 100, 24); iV = Num(e, "효과 값", 204, 90, 54, 70, 1000); e.Controls.Add(U.Lab("배우는 특기", 12, 122, 76)); iS.SetBounds(90, 122, 100, 24); iW = Num(e, "가치", 204, 122, 54, 70, 255); e.Controls.Add(U.Lab("설명 글", 12, 154, 76)); iText.SetBounds(90, 154, 296, 24); iText.MaxLength = 28; e.Controls.Add(iText); iSet = U.Btn("내용 적용", 90, 188, 100, 30); e.Controls.AddRange(new Control[] { iK, iE, iS, iSet });
            iNote.SetBounds(12, 224, 380, 40); iNote.ForeColor = Color.DimGray; e.Controls.Add(iNote); foreach (ComboBox b in new ComboBox[] { iForce, iCity, iK, iE, iS }) { b.DropDownStyle = ComboBoxStyle.DropDownList; b.MaxDropDownItems = 24; }
            iE.SelectedIndexChanged += delegate { ItemNote(); }; iGive.Click += delegate { AskGive(); }; iStore.Click += delegate { Item x = iForce.SelectedItem as Item; if (x != null) MoveItem(1, x.V); }; iHide.Click += delegate { Item x = iCity.SelectedItem as Item; if (x != null) MoveItem(2, x.V); }; iOut.Click += delegate { MoveItem(3, -1); }; iSet.Click += delegate { ApplyItem(); };
        }

        static void Choose(ComboBox b, int v, string other) { foreach (object o in b.Items) if (((Item)o).V == v) { b.SelectedItem = o; return; } if (other == null) { b.SelectedIndex = b.Items.Count > 0 ? 0 : -1; return; } Item x = new Item(v, other); b.Items.Add(x); b.SelectedItem = x; }
        public List<int> PickedItems() { List<int> r = new List<int>(); foreach (DataGridViewRow x in gi.SelectedRows) r.Add((int)x.Tag); r.Sort(); return r; }
        public void PickItems(List<int> l) { iload = true; gi.ClearSelection(); bool first = true; foreach (DataGridViewRow r in gi.Rows) if (l.Contains((int)r.Tag)) { if (first) { gi.CurrentCell = r.Cells[0]; first = false; } r.Selected = true; } iload = false; ItemPick(); }
        bool ItemHit(int i, string s) { return s == "" || doc.ItemName(i).Contains(s) || doc.ItemPlace(i).Contains(s) || doc.ItemEffect(i).Contains(s) || doc.ItemText(i).Contains(s) || doc.SkillName(doc.ItemGet(i, Doc.ISkill)).Contains(s); }

        public void ItemFill()
        {
            if (doc == null || iK == null) return; bool ok = doc.HasItems; pi.Enabled = ok; List<int> keep = PickedItems(); iload = true;
            if (itemDoc != doc) { itemDoc = doc; keep.Clear(); iq.Text = ""; iWhere.SelectedIndex = iKind.SelectedIndex = 0; }
            int line = gi.FirstDisplayedScrollingRowIndex, sort = gi.SortedColumn == null ? -1 : gi.SortedColumn.Index; SortOrder so = gi.SortOrder; int w = ((Item)iWhere.SelectedItem).V, k = ((Item)iKind.SelectedItem).V; string s = iq.Text.Trim(); gi.Rows.Clear();
            if (ok) for (int i = 0; i < Doc.NI; i++)
            {
                if (!doc.ItemUsed(i)) continue; int at = doc.ItemWhere(i), kd = doc.ItemGet(i, Doc.IKind), sk = doc.ItemGet(i, Doc.ISkill); if ((w >= 0 && at != w) || (k >= 0 && kd != k) || !ItemHit(i, s)) continue;
                int r = gi.Rows.Add(i, doc.ItemName(i), Doc.KindName(kd), doc.ItemEffect(i), sk < 0 ? "" : doc.SkillName(sk), doc.ItemGet(i, Doc.IWorth), Doc.Wheres[at], doc.ItemPlace(i)); gi.Rows[r].Tag = i; if (at == 3) gi.Rows[r].DefaultCellStyle.ForeColor = Color.Gray;
            }
            if (sort >= 0 && so != SortOrder.None) gi.Sort(gi.Columns[sort], so == SortOrder.Descending ? System.ComponentModel.ListSortDirection.Descending : System.ComponentModel.ListSortDirection.Ascending);
            int f = iForce.SelectedItem == null ? -1 : ((Item)iForce.SelectedItem).V, c = iCity.SelectedItem == null ? -1 : ((Item)iCity.SelectedItem).V; iForce.Items.Clear(); iCity.Items.Clear();
            for (int i = 0; i < Doc.NF; i++) if (doc.ForceUsed(i)) iForce.Items.Add(new Item(i, doc.ForceName(i))); for (int i = 0; i < Doc.NC; i++) iCity.Items.Add(new Item(i, doc.CityLabel(i))); Choose(iForce, f, null); Choose(iCity, c, null);
            iN.Text = ok ? gi.RowCount + "개" : "자료 없음"; if (line >= 0 && line < gi.RowCount) gi.FirstDisplayedScrollingRowIndex = line;
            gi.ClearSelection(); foreach (DataGridViewRow r in gi.Rows) if (keep.Contains((int)r.Tag)) r.Selected = true; if (gi.SelectedRows.Count == 0 && gi.RowCount > 0) { gi.CurrentCell = gi.Rows[0].Cells[0]; gi.Rows[0].Selected = true; } iload = false; ItemPick();
        }

        void ItemPic()
        {
            Bitmap b = curI < 0 ? null : pics.Get(doc.ItemGet(curI, Doc.IPic)); iPic.Image = b; iNoPic.Visible = b == null;
            iNoPic.Text = curI < 0 ? "보물을 하나만 고르면\n그림이 나옵니다" : "그림을 찾지 못했습니다";
        }
        void ItemPick()
        {
            if (doc == null) return; List<int> p = PickedItems(); bool one = p.Count == 1; iGive.Enabled = iStore.Enabled = iHide.Enabled = iOut.Enabled = p.Count > 0; iBox.Enabled = one; curI = one ? p[0] : -1; ItemPic();
            iHead.Text = one ? doc.ItemName(curI) : p.Count > 0 ? "보물 " + p.Count + "개" : "보물을 골라 주세요"; iAt.Text = ""; if (!one) { iNote.Text = ""; return; }
            int w = doc.ItemWhere(curI); iAt.Text = "지금 있는 곳: " + (w == 3 ? "게임에 안 나옴" : doc.ItemPlace(curI) + (w == 1 ? " 창고" : w == 2 ? "에 숨겨져 있음 (탐색으로 찾을 수 있음)" : "")); iload = true;
            iK.Items.Clear(); iE.Items.Clear(); iS.Items.Clear(); for (int i = 0; i < Doc.ItemKinds.Length; i++) iK.Items.Add(new Item(i, Doc.ItemKinds[i])); iE.Items.Add(new Item(-1, "없음")); for (int i = 0; i < Doc.ItemEffects.Length; i++) iE.Items.Add(new Item(i, Doc.ItemEffects[i])); iS.Items.Add(new Item(-1, "없음")); for (int i = 0; i < 20; i++) iS.Items.Add(new Item(i, doc.SkillName(i)));
            int k = doc.ItemGet(curI, Doc.IKind), e = doc.ItemGet(curI, Doc.IEff), s = doc.ItemGet(curI, Doc.ISkill); iName.Text = doc.ItemName(curI); iText.Text = doc.ItemText(curI); Choose(iK, k, Doc.KindName(k)); Choose(iE, e, e + "번"); Choose(iS, s, doc.SkillName(s));
            iV.Value = Math.Max(0, Math.Min(iV.Maximum, doc.ItemGet(curI, Doc.IVal))); iW.Value = doc.ItemGet(curI, Doc.IWorth); iload = false; ItemNote();
        }
        void ItemNote()
        {
            Item x = iE.SelectedItem as Item; if (x == null) return; iV.Enabled = Doc.Counts(x.V);
            iNote.Text = x.V >= 0 && x.V <= 3 ? "한 무장이 같은 효과의 보물을 여러 개 가지면 가장 큰 값 하나만 적용됩니다." : x.V == 4 ? "전투에서 확실히 퇴각합니다. 효과 값은 쓰지 않습니다." : x.V == 5 ? "가진 쪽의 명성이 오릅니다. 원래는 옥새에만 있습니다." : x.V == 6 ? "수명이 늘어납니다. 효과 값은 쓰지 않습니다." : "";
        }

        public bool MoveItem(int where, int v)
        {
            List<int> p = PickedItems(); if (p.Count == 0) return false; string n = p.Count == 1 ? doc.ItemName(p[0]) : "보물 " + p.Count + "개";
            string t = where == 0 ? doc.Name(v) + "에게 주기" : where == 1 ? doc.ForceName(v) + " 창고에 넣기" : where == 2 ? doc.Names["도시"][v] + "에 숨기기" : "게임에 안 나오게 하기"; return Try(n + ": " + t, delegate { doc.MoveItems(p, where, v); });
        }
        public bool ApplyItem()
        {
            if (curI < 0) return false; int i = curI, k = ((Item)iK.SelectedItem).V, e = ((Item)iE.SelectedItem).V, s = ((Item)iS.SelectedItem).V, v = Doc.Counts(e) ? (int)iV.Value : doc.ItemGet(i, Doc.IVal), w = (int)iW.Value; string n = iName.Text, tx = iText.Text;
            return Try("보물 " + doc.ItemName(i) + " 내용 바꾸기", delegate { doc.EditItem(i, n, k, e, v, s, w, tx); });
        }
        void AskGive() { if (PickedItems().Count == 0) return; using (PersonDialog d = new PersonDialog(doc, "보물을 줄 무장", curI >= 0 ? doc.ItemGen(curI) : -1, false, delegate(int i) { return doc.ItemGenBlock(i) == null; }, false)) if (d.ShowDialog(this) == DialogResult.OK && d.Result >= 0) MoveItem(0, d.Result); }
    }
}
