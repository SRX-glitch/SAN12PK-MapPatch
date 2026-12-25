// 삼국지12 PK 무장 편집기 — 화면 부분
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GenEdit
{
    // 게임 폴더의 얼굴 그림(읽기만 한다). 0 = 48x60 중간 그림, 3 = 90x128 전신
    public class Faces
    {
        class Src { public string Path; public long[] Off; public int[] Size; public int N; }
        Dictionary<int, KeyValuePair<Src, int>>[] map = { null, null, null, null };
        Dictionary<int, Bitmap> cache = new Dictionary<int, Bitmap>();
        public List<int> Ids = new List<int>();

        internal static byte[] At(FileStream f, long o, int n)
        {
            byte[] b = new byte[n]; f.Seek(o, SeekOrigin.Begin);
            int g = 0; while (g < n) { int r = f.Read(b, g, n - g); if (r <= 0) throw new Exception("파일이 짧습니다."); g += r; }
            return b;
        }

        public Faces(string game)
        {
            map[0] = new Dictionary<int, KeyValuePair<Src, int>>();
            map[3] = new Dictionary<int, KeyValuePair<Src, int>>();
            if (game == null) return;
            foreach (string n in new string[] { "resfiles_01.bin", "resfiles_addkao00_pk.bin", "resfiles_addkao20_pk.bin", "resfiles_addkao21_pk.bin", "resfiles_spkao0_pk.bin" })
            {
                string p = Path.Combine(game, n);
                try { if (File.Exists(p)) Load(p, n == "resfiles_01.bin"); } catch (Exception) { }
            }
            Ids.AddRange(map[0].Keys); Ids.Sort();
        }

        void Load(string p, bool main)
        {
            using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] h = At(f, 0, 64);
                int[] ids = null;
                if (!main)
                {
                    byte[] t = At(f, BitConverter.ToUInt32(h, 48), (int)BitConverter.ToUInt32(h, 52));
                    ids = new int[BitConverter.ToInt32(t, 0)];
                    for (int i = 0; i < ids.Length; i++) ids[i] = BitConverter.ToInt32(t, 4 + 4 * i);
                }
                foreach (int k in new int[] { 0, 3 })
                {
                    long so = BitConverter.ToUInt32(h, 16 + 8 * k);
                    int n = BitConverter.ToInt32(At(f, so, 8), 4);
                    byte[] tb = At(f, so + 0x20, 8 * n);
                    Src s = new Src { Path = p, Off = new long[n], Size = new int[n], N = k == 0 ? 64 : 128 };
                    for (int i = 0; i < n; i++)
                    {
                        s.Off[i] = so + BitConverter.ToUInt32(tb, 8 * i); s.Size[i] = BitConverter.ToInt32(tb, 8 * i + 4);
                        if (s.Size[i] != s.N * s.N * 4 + 0x2c) continue;
                        int id = ids == null ? i : ids[i];
                        map[k][id] = new KeyValuePair<Src, int>(s, i);
                    }
                }
            }
        }

        public Bitmap Get(int k, int id)
        {
            Bitmap b;
            if (cache.TryGetValue(k * 10000 + id, out b)) return b;
            KeyValuePair<Src, int> e;
            if (!map[k].TryGetValue(id, out e)) return null;
            try
            {
                using (FileStream f = new FileStream(e.Key.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    int c = e.Key.N;
                    byte[] raw = At(f, e.Key.Off[e.Value] + 0x2c, c * c * 4);
                    using (Bitmap full = new Bitmap(c, c, PixelFormat.Format32bppArgb))
                    {
                        BitmapData d = full.LockBits(new Rectangle(0, 0, c, c), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                        Marshal.Copy(raw, 0, d.Scan0, raw.Length); full.UnlockBits(d);
                        b = full.Clone(k == 0 ? new Rectangle(0, 0, 48, 60) : new Rectangle(0, 0, 90, 128), PixelFormat.Format32bppArgb);
                    }
                }
            }
            catch (Exception) { b = null; }
            cache[k * 10000 + id] = b;
            return b;
        }
    }

    public class Item { public int V; public string T; public Item(int v, string t) { V = v; T = t; } public override string ToString() { return T; } }

    static class U
    {
        public static Font F = new Font("맑은 고딕", 9f);
        public static Font FB = new Font("맑은 고딕", 9f, FontStyle.Bold);
        public static Button Btn(string t, int x, int y, int w, int h) { return new Button { Text = t, Left = x, Top = y, Width = w, Height = h, UseVisualStyleBackColor = true }; }
        public static Label Lab(string t, int x, int y, int w) { return new Label { Text = t, Left = x, Top = y, Width = w, Height = 23, TextAlign = ContentAlignment.MiddleLeft }; }
        public static void Fill(ComboBox c, Doc d, Field f, int cur, bool showCur)
        {
            c.BeginUpdate(); c.Items.Clear();
            if (f.Min == -1) c.Items.Add(new Item(-1, "없음"));
            string[] n = d.Names[f.ListName];
            for (int i = 0; i < n.Length; i++) if (n[i].Trim() != "") c.Items.Add(new Item(i, n[i]));
            if (showCur) Pick(c, d, f, cur);
            c.EndUpdate();
        }
        public static void Pick(ComboBox c, Doc d, Field f, int v)
        {
            foreach (object o in c.Items) if (((Item)o).V == v) { c.SelectedItem = o; return; }
            Item x = new Item(v, d.ListText(f, v)); c.Items.Add(x); c.SelectedItem = x;
        }
        public static void Dialog(Form f, string t, int w, int h)
        {
            f.Text = t; f.Font = F; f.AutoScaleMode = AutoScaleMode.None; f.ClientSize = new Size(w, h);
            f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
            f.StartPosition = FormStartPosition.CenterParent; f.KeyPreview = true;
        }
    }

    // 무장 고르기
    public class PersonDialog : Form
    {
        public int Result; public List<int> Many = new List<int>(); Predicate<int> only; Doc doc; TextBox q = new TextBox(); ListBox lb = new ListBox();
        public PersonDialog(Doc d, string what, int cur, bool none) : this(d, what, cur, none, null, false) { }
        public PersonDialog(Doc d, string what, int cur, bool none, Predicate<int> filter, bool many)
        {
            only = filter; if (many) lb.SelectionMode = SelectionMode.MultiExtended;
            doc = d; Result = cur; U.Dialog(this, what + " 고르기", 320, 440);
            q.SetBounds(12, 12, 296, 24); lb.SetBounds(12, 42, 296, 344); lb.IntegralHeight = false;
            Button no = U.Btn("없음으로", 12, 398, 90, 30), ok = U.Btn("고르기", 122, 398, 90, 30), ca = U.Btn("취소", 218, 398, 90, 30);
            no.Enabled = none || many; if (many) no.Text = "보이는 전부"; ca.DialogResult = DialogResult.Cancel; AcceptButton = ok; CancelButton = ca;
            Controls.AddRange(new Control[] { q, lb, no, ok, ca });
            q.TextChanged += delegate { Fill(); };
            no.Click += delegate { if (many) { lb.BeginUpdate(); for (int i = 0; i < lb.Items.Count; i++) lb.SetSelected(i, true); lb.EndUpdate(); return; } Result = -1; DialogResult = DialogResult.OK; };
            ok.Click += delegate { Take(); }; lb.DoubleClick += delegate { Take(); };
            q.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Down && lb.Items.Count > 0) { lb.SelectedIndex = Math.Min(lb.Items.Count - 1, lb.SelectedIndex + 1); e.Handled = true; } };
            Fill();
            foreach (object o in lb.Items) if (((Item)o).V == cur) { lb.ClearSelected(); lb.SelectedItem = o; break; }
        }
        void Take() { Item x = lb.SelectedItem as Item; if (x == null) return; Result = x.V; foreach (object o in lb.SelectedItems) Many.Add(((Item)o).V); DialogResult = DialogResult.OK; }
        void Fill()
        {
            string s = q.Text.Trim(); lb.BeginUpdate(); lb.Items.Clear();
            for (int i = 0; i < Doc.Count; i++)
            {
                string n = doc.Name(i); if (n.Trim() == "" || (s != "" && !n.Contains(s) && !(s.Length > 1 && s.EndsWith("군") && doc.ForceOf(i) >= 0 && doc.ForceName(doc.ForceOf(i)).Contains(s))) || (only != null && !only(i))) continue;
                lb.Items.Add(new Item(i, n + "   (" + i + "번, " + doc.Show(Schema.ByKey["신분"], i) + (doc.ForceOf(i) >= 0 ? ", " + doc.ForceName(doc.ForceOf(i)) : "") + ")"));
            }
            if (lb.Items.Count > 0) lb.SelectedIndex = 0;
            lb.EndUpdate();
        }
    }

    // 얼굴 고르기
    public class FaceDialog : Form
    {
        class Pane : Panel { public Pane() { DoubleBuffered = true; AutoScroll = true; BackColor = Color.White; } }
        const int CW = 61, CH = 84;
        public int Result; Faces fc; Pane p = new Pane(); int cols = 10;
        public FaceDialog(Faces f, int cur)
        {
            fc = f; Result = cur; U.Dialog(this, "얼굴 고르기 (두 번 누르면 정해집니다)", 660, 560);
            p.SetBounds(12, 12, 636, 494); Controls.Add(p);
            Button ok = U.Btn("고르기", 460, 518, 90, 30), ca = U.Btn("취소", 558, 518, 90, 30);
            ca.DialogResult = DialogResult.Cancel; ok.DialogResult = DialogResult.OK; AcceptButton = ok; CancelButton = ca; Controls.Add(ok); Controls.Add(ca);
            int rows = (f.Ids.Count + cols - 1) / cols; p.AutoScrollMinSize = new Size(cols * CW, rows * CH);
            p.Paint += Draw; p.Scroll += delegate { p.Invalidate(); }; p.MouseWheel += delegate { p.Invalidate(); };
            p.MouseDown += delegate(object s, MouseEventArgs e) { p.Focus(); int k = Hit(e); if (k >= 0) { Result = fc.Ids[k]; p.Invalidate(); } };
            p.MouseDoubleClick += delegate(object s, MouseEventArgs e) { if (Hit(e) >= 0) DialogResult = DialogResult.OK; };
            Shown += delegate { int k = fc.Ids.IndexOf(cur); if (k >= 0) p.AutoScrollPosition = new Point(0, k / cols * CH - 160); p.Focus(); p.Invalidate(); };
        }
        int Hit(MouseEventArgs e)
        {
            int c = e.X / CW, r = (e.Y - p.AutoScrollPosition.Y) / CH, k = r * cols + c;
            return c < cols && k >= 0 && k < fc.Ids.Count ? k : -1;
        }
        void Draw(object s, PaintEventArgs e)
        {
            int y0 = -p.AutoScrollPosition.Y;
            for (int r = y0 / CH; r <= (y0 + p.Height) / CH; r++)
                for (int c = 0; c < cols; c++)
                {
                    int k = r * cols + c; if (k >= fc.Ids.Count) return;
                    int id = fc.Ids[k], x = c * CW, y = r * CH - y0;
                    if (id == Result) e.Graphics.FillRectangle(SystemBrushes.Highlight, x + 1, y + 1, CW - 2, CH - 2);
                    Bitmap b = fc.Get(0, id); if (b != null) e.Graphics.DrawImage(b, x + 7, y + 4, 48, 60);
                    TextRenderer.DrawText(e.Graphics, id.ToString(), U.F, new Rectangle(x, y + 65, CW, 17), id == Result ? Color.White : Color.Black, TextFormatFlags.HorizontalCenter);
                }
        }
    }

    // 도시로 옮기기
    public class CityDialog : Form
    {
        public int Result = -1; public ListBox lb = new ListBox(); public CheckBox show = new CheckBox();      // show: 미등장·미발견 무장도 재야로
        // 무장 옮기기: 주인 없는 도시도 나온다
        public CityDialog(Doc d, string who, List<int> l) : this(d, who)
        {
            bool hid = l.Exists(delegate(int i) { return Schema.ByKey["신분"].Get(d.Gen, i * Doc.Rec) < 2; });
            ClientSize = new Size(440, 480); foreach (Control b in Controls) if (b is Button) b.Left += 80; Label t = (Label)Controls[0]; t.Width = 416; t.Height = 72; t.Text = who + "을(를) 옮길 도시를 고르세요.\n주인 있는 도시: 그 세력의 일반 무장 (새 세력이면 충성 100)\n주인 없는 도시: 재야" + (hid ? "\n   (미등장·미발견은 신분은 그대로, 나올 도시만 바뀜)" : "");
            show.Text = "주인 없는 도시면 미등장·미발견도 바로 재야로"; show.SetBounds(12, 86, 416, 22); show.Visible = hid; Controls.Add(show);
            int y = hid ? 112 : 70; lb.SetBounds(12, y, 416, 426 - y); lb.Items.Clear(); for (int i = 0; i < Doc.NC; i++) lb.Items.Add(new Item(i, d.CityLabel(i)));
        }
        public CityDialog(Doc d, string who)
        {
            U.Dialog(this, "다른 도시로 옮기기", 360, 480);
            Label t = new Label { Text = who + "을(를) 옮길 도시를 고르세요.\n소속은 그 도시의 세력으로 바뀌고, 신분은 일반이 됩니다.\n세력이 바뀌면 충성은 100이 됩니다.", Left = 12, Top = 10, Width = 336, Height = 56 };
            lb.SetBounds(12, 70, 336, 356); lb.IntegralHeight = false;
            for (int i = 0; i < d.Names["도시"].Length; i++) if (d.CityOwned(i)) lb.Items.Add(new Item(i, d.CityLabel(i)));
            Button ok = U.Btn("옮기기", 160, 438, 90, 30), ca = U.Btn("취소", 258, 438, 90, 30);
            ca.DialogResult = DialogResult.Cancel; AcceptButton = ok; CancelButton = ca;
            EventHandler go = delegate { Item x = lb.SelectedItem as Item; if (x != null) { Result = x.V; DialogResult = DialogResult.OK; } };
            ok.Click += go; lb.DoubleClick += go;
            Controls.AddRange(new Control[] { t, lb, ok, ca });
        }
        // 이민족에서 뺄 때: 주인 없는 도시도 고를 수 있다
        public CityDialog(Doc d, List<int> who) : this(d, "")
        {
            Text = "이민족에서 빼기"; Controls[0].Text = d.Name(who[0]) + (who.Count > 1 ? " 등 " + who.Count + "명을" : "을(를)") + " 보낼 도시를 고르세요.\n지금 있는 무장은 그 도시의 재야가 되고,\n앞으로 나올 무장은 그 도시에서 등장합니다."; Controls[2].Text = "빼기";
            lb.Items.Clear(); for (int i = 0; i < Doc.NC; i++) lb.Items.Add(new Item(i, d.CityLabel(i)));
        }
    }

    // 파일 열기: 시나리오와 세이브를 제목으로 보여 준다
    public class OpenDialog : Form
    {
        public string Result, NewGame; public ListView lv = new ListView(); public Label where = new Label();
        public OpenDialog(string game, Codec cp) : this(game, cp, false) { }
        public OpenDialog(string game, Codec cp, bool scenOnly)
        {
            if (game == "") game = null; U.Dialog(this, "편집할 파일 고르기", 640, scenOnly ? 520 : 562);
            lv.SetBounds(12, 12, 616, 450); lv.View = View.Details; lv.FullRowSelect = true; lv.MultiSelect = false; lv.HideSelection = false;
            lv.Columns.Add("제목", 220); lv.Columns.Add("파일", 170); lv.Columns.Add("마지막으로 바뀐 때", 190);
            ListViewGroup gs = new ListViewGroup("세이브 (진행 중인 게임)"), gc = new ListViewGroup("시나리오 (새로 시작하는 게임)");
            lv.Groups.Add(gc); lv.Groups.Add(gs);
            if (game != null) AddAll(Path.Combine(game, "PK\\Scenario"), "Scenario*.dat", gc, cp);
            if (!scenOnly) AddAll(Shell.SaveDir(), "SaveDat_*.S12", gs, cp);
            Button br = U.Btn("다른 곳에서 찾기…", 12, 476, 140, 32), ok = U.Btn("열기", 440, 476, 90, 32), ca = U.Btn("취소", 538, 476, 90, 32);
            ca.DialogResult = DialogResult.Cancel; AcceptButton = ok; CancelButton = ca;
            EventHandler go = delegate { if (lv.SelectedItems.Count > 0) { Result = (string)lv.SelectedItems[0].Tag; DialogResult = DialogResult.OK; } };
            ok.Click += go; lv.DoubleClick += go;
            br.Click += delegate
            {
                using (OpenFileDialog f = new OpenFileDialog { Filter = "시나리오·세이브|Scenario*.dat;SaveDat_*.S12|모든 파일|*.*", Title = "편집할 파일" })
                    if (f.ShowDialog(this) == DialogResult.OK) { Result = f.FileName; DialogResult = DialogResult.OK; }
            };
            Controls.AddRange(new Control[] { lv, br, ok, ca }); if (scenOnly) return;
            where.SetBounds(12, 520, 476, 32); where.TextAlign = ContentAlignment.MiddleLeft; where.AutoEllipsis = true; where.ForeColor = game == null ? Color.Firebrick : Color.DimGray; where.Text = game == null ? "게임 폴더를 정하지 않았습니다. 오른쪽 단추로 골라 주세요." : "지금 게임 폴더: " + game;
            Button gf = U.Btn("게임 폴더 바꾸기…", 494, 520, 134, 32); Controls.Add(where); Controls.Add(gf);
            gf.Click += delegate
            {
                using (FolderBrowserDialog f = new FolderBrowserDialog { Description = "삼국지12 PK 가 설치된 폴더를 골라 주세요. (San12PK.exe 나 San12WPK.exe 가 있는 폴더)", ShowNewFolderButton = false, SelectedPath = game ?? "" })
                    if (f.ShowDialog(this) == DialogResult.OK) PickGame(f.SelectedPath, game);
            };
        }
        public const string Mark = "PK\\Scenario\\Scenario0.dat";
        public void PickGame(string p, string old)
        {
            // 게임 폴더 안의 PK 나 Scenario 폴더를 골라도 알아듣는다
            string d = p; for (int i = 0; i < 3 && d != null; i++, d = Path.GetDirectoryName(d)) if (File.Exists(Path.Combine(d, Mark))) break;
            if (d == null || !File.Exists(Path.Combine(d, Mark))) { MessageBox.Show(this, "그 폴더에는 PK 시나리오가 없습니다. 게임이 설치된 폴더를 골라 주세요.\n\n" + p, Text); return; }
            if (old != null && string.Equals(d.TrimEnd('\\'), old.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
            NewGame = d; DialogResult = DialogResult.OK;
        }
        void AddAll(string dir, string pat, ListViewGroup g, Codec cp)
        {
            if (!Directory.Exists(dir)) return;
            List<FileInfo> l = new List<FileInfo>(new DirectoryInfo(dir).GetFiles(pat));
            l.Sort(delegate(FileInfo a, FileInfo b) { return a.Name.Length != b.Name.Length ? a.Name.Length - b.Name.Length : string.CompareOrdinal(a.Name, b.Name); });
            foreach (FileInfo f in l)
            {
                string t; try { t = Doc.ReadTitle(f.FullName, cp); } catch (Exception) { t = null; }
                if (t == null) continue;
                lv.Items.Add(new ListViewItem(new string[] { t == "" ? "(제목 없음)" : t, f.Name, f.LastWriteTime.ToString("yyyy-MM-dd HH:mm") }, g) { Tag = f.FullName });
            }
        }
    }

    // 백업에서 되돌리기
    // 거쳐 온 상태를 새것부터 보여 주고 하나를 고른다
    public class BackupDialog : Form
    {
        public string Result; List<Past> all; Doc doc, baseData; ListView lv = new ListView(); TextBox t = new TextBox(); Button ok; const int Most = 400;
        public BackupDialog(Doc d, Doc b, string dir)
        {
            doc = d; baseData = b; U.Dialog(this, "백업에서 되돌리기", 860, 560); all = Past.Load(dir, d, b); all.Reverse();
            Controls.Add(new Label { Text = "이 파일이 거쳐 온 상태입니다. 위가 새것입니다. 되돌릴 상태를 고르면 아래에 자세한 내용이 나옵니다.", Left = 12, Top = 12, Width = 836, Height = 22 });
            lv.SetBounds(12, 38, 836, 220); lv.View = View.Details; lv.FullRowSelect = true; lv.HideSelection = false; lv.MultiSelect = false; lv.HeaderStyle = ColumnHeaderStyle.Nonclickable; lv.Columns.Add("만든 때", 126); lv.Columns.Add("그때 바꾼 내용", 684);
            foreach (Past p in all) { ListViewItem x = new ListViewItem(new string[] { p.First ? "원본" : p.When, (p.Now ? "[지금 파일] " : "") + p.Head }); x.Tag = p; if (p.Now) x.ForeColor = Color.DimGray; else if (p.First) x.ForeColor = Color.RoyalBlue; lv.Items.Add(x); }
            t.SetBounds(12, 266, 836, 246); t.Multiline = true; t.ReadOnly = true; t.ScrollBars = ScrollBars.Vertical; t.BackColor = Color.White;
            ok = U.Btn("되돌리기", 660, 520, 90, 30); Button ca = U.Btn("취소", 758, 520, 90, 30); ca.DialogResult = DialogResult.Cancel; CancelButton = ca; ok.Enabled = false;
            ok.Click += delegate { Past p = Pick; if (p != null && !p.Now) { Result = p.Bak; DialogResult = DialogResult.OK; } };
            lv.SelectedIndexChanged += delegate { Info(); }; Controls.AddRange(new Control[] { lv, t, ok, ca }); if (all.Count == 1) t.Text = "아직 이 편집기로 고친 적이 없어서 되돌릴 백업이 없습니다."; else lv.Items[0].Selected = true;
        }
        Past Pick { get { return lv.SelectedItems.Count == 0 ? null : (Past)lv.SelectedItems[0].Tag; } }
        public void Select(int i) { lv.Items[i].Selected = true; }
        public string Detail { get { return t.Text; } }
        static string Lines(List<string> l) { string s = ""; for (int i = 0; i < l.Count && i < Most; i++) s += "  " + l[i] + "\r\n"; return l.Count > Most ? s + "  … 외 " + (l.Count - Most) + "건\r\n" : s; }
        void Info()
        {
            Past p = Pick; ok.Enabled = p != null && !p.Now; if (p == null) return; string s = "";
            if (!p.Now)
            {
                if (p.Back.Count == 0 && p.Id != Doc.Hash(doc.Disk)) try { p.Back = Doc.Between(doc.Disk, p.Data, doc.Path, doc.Cp, baseData); } catch (Exception) { p.Back.Add("비교하지 못했습니다."); }
                s = p.Back.Count == 0 ? "■ 지금 파일과 내용이 같습니다.\r\n\r\n" : "■ 여기로 되돌리면 이렇게 바뀝니다 (지금 → 되돌린 뒤)\r\n" + Lines(p.Back) + "\r\n";
            }
            if (p.First) s += "■ 원본입니다. 이 편집기로 처음 고치기 전의 파일입니다."; else s += "■ " + p.When + " 에 바꾼 내용" + (p.Outside ? " (게임이나 다른 프로그램이 바꾼 것이 들어 있습니다)" : "") + "\r\n" + (p.SameAs != null ? "  " + p.Head + "\r\n" : "") + Lines(p.Changes);
            t.Text = s;
        }
    }

    // 일괄 수정: 한 번에 한 항목씩
    public class BulkDialog : Form
    {
        class Act { public string T; public Field F; public int Mode; public override string ToString() { return T; } } // 0 값, 1 목록, 2 특기 하나, 3 특기 전부
        Doc doc; List<int> who; ComboBox what = new ComboBox(), how = new ComboBox(), list = new ComboBox(); NumericUpDown num = new NumericUpDown();
        public BulkDialog(Doc d, List<int> ids)
        {
            doc = d; who = ids; U.Dialog(this, "고른 무장 " + ids.Count + "명 한꺼번에 고치기", 420, 200);
            foreach (ComboBox c in new ComboBox[] { what, how, list }) { c.DropDownStyle = ComboBoxStyle.DropDownList; c.DropDownHeight = 360; }
            string who1 = ""; for (int i = 0; i < ids.Count && i < 6; i++) who1 += (i > 0 ? ", " : "") + d.Name(ids[i]); if (ids.Count > 6) who1 += " …";
            Controls.Add(new Label { Text = who1, Left = 12, Top = 12, Width = 396, Height = 22, ForeColor = Color.DimGray });
            Controls.Add(U.Lab("항목", 12, 44, 50)); what.SetBounds(70, 44, 338, 24);
            Controls.Add(U.Lab("방법", 12, 78, 50)); how.SetBounds(70, 78, 150, 24); num.SetBounds(230, 78, 90, 24); list.SetBounds(230, 78, 178, 24);
            foreach (string k in "통솔 무력 지력 정치 충성 봉록 생년 등장년 몰년 상성 의리".Split(' ')) what.Items.Add(new Act { T = k, F = Schema.ByKey[k], Mode = 0 });
            foreach (string k in "병과 전법 용맹 등급 음성".Split(' ')) what.Items.Add(new Act { T = k, F = Schema.ByKey[k], Mode = 1 });
            for (int i = 1; i <= 5; i++) what.Items.Add(new Act { T = "비책 " + i, F = Schema.ByKey["비책" + i], Mode = 1 });
            what.Items.Add(new Act { T = "특기 전부", Mode = 3 });
            for (int i = 0; i < 20; i++) what.Items.Add(new Act { T = "특기 · " + d.LabelOf(Schema.ByKey["특기" + i]), F = Schema.ByKey["특기" + i], Mode = 2 });
            what.SelectedIndexChanged += delegate { Setup(); }; how.SelectedIndexChanged += delegate { Range(); };
            Button ok = U.Btn("적용", 220, 156, 90, 32), ca = U.Btn("취소", 318, 156, 90, 32); ca.DialogResult = DialogResult.Cancel; AcceptButton = ok; CancelButton = ca;
            ok.Click += delegate { Apply(); DialogResult = DialogResult.OK; };
            Controls.AddRange(new Control[] { what, how, num, list, ok, ca });
            Controls.Add(new Label { Text = "정해진 범위를 넘는 값은 범위 끝에서 멈춥니다. 저장하기 전에는 파일이 바뀌지 않습니다.", Left = 12, Top = 112, Width = 396, Height = 36, ForeColor = Color.DimGray });
            what.SelectedIndex = 0;
        }
        void Setup()
        {
            Act a = (Act)what.SelectedItem; how.Items.Clear();
            if (a.Mode == 0) how.Items.AddRange(new object[] { "이 값으로 맞추기", "이만큼 더하기", "이만큼 빼기", "적어도 이 값으로" });
            else if (a.Mode == 1) { how.Items.Add("이것으로 바꾸기"); U.Fill(list, doc, a.F, 0, false); list.SelectedIndex = 0; }
            else how.Items.AddRange(new object[] { "켜기", "끄기" });
            num.Visible = a.Mode == 0; list.Visible = a.Mode == 1; how.SelectedIndex = 0;
        }
        void Range() { Act a = (Act)what.SelectedItem; if (a.Mode != 0) return; bool d = how.SelectedIndex == 1 || how.SelectedIndex == 2; num.Minimum = 0; num.Maximum = a.F.Max; if (d && num.Value == 0) num.Value = Math.Min(5, a.F.Max); }
        void Apply()
        {
            Act a = (Act)what.SelectedItem;
            foreach (int i in who) Do(doc, i, a.F, a.Mode, how.SelectedIndex, a.Mode == 1 ? ((Item)list.SelectedItem).V : (int)num.Value);
        }
        public static void Do(Doc doc, int i, Field f, int mode, int how, int v)
        {
            int r = i * Doc.Rec;
            if (mode == 1) f.Set(doc.Gen, r, v);
            else if (mode == 2) f.Set(doc.Gen, r, how == 0 ? 1 : 0);
            else if (mode == 3) for (int k = 0; k < 20; k++) Schema.ByKey["특기" + k].Set(doc.Gen, r, how == 0 ? 1 : 0);
            else
            {
                int c = f.Get(doc.Gen, r), n = how == 0 ? v : how == 1 ? Math.Max(c, Math.Min(f.Max, c + v)) : how == 2 ? Math.Max(f.Min, c - v) : Math.Max(c, v);
                f.Set(doc.Gen, r, n);
            }
        }
    }

    public class SaveDialog : Form
    {
        public SaveDialog(List<string> diff, string sum, string path)
        {
            U.Dialog(this, "저장 전 확인", 640, 440);
            Controls.Add(new Label { Text = sum + " 지금 파일은 먼저 백업합니다.\n" + path, Left = 12, Top = 10, Width = 616, Height = 40 });
            TextBox t = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Left = 12, Top = 54, Width = 616, Height = 332, Text = string.Join("\r\n", diff.ToArray()), BackColor = Color.White };
            Button ok = U.Btn("저장", 440, 398, 90, 30), ca = U.Btn("취소", 538, 398, 90, 30); ok.DialogResult = DialogResult.OK; ca.DialogResult = DialogResult.Cancel; AcceptButton = ok; CancelButton = ca;
            Controls.AddRange(new Control[] { ok, ca, t });
        }
    }

    public partial class Shell : Form
    {
        public string NextGame;                  // 게임 폴더를 바꾸면 창을 새 폴더로 다시 연다
        string game, backups; Codec cp; Doc doc, baseData; Faces faces;
        TextBox q = new TextBox(); ComboBox fForce = new ComboBox(), fState = new ComboBox(), fKind = new ComboBox(); CheckBox fChg = new CheckBox();
        DataGridView g = new DataGridView(); Label count = new Label(), role = new Label(), state = new Label(), status = new Label();
        PictureBox pic = new PictureBox(); Panel right = new Panel(); Button save, saveNew, undo, bulk, restore, move;
        List<int> rows = new List<int>(); int sortCol = 0; bool sortDesc; int cur = -1; bool loading;
        Dictionary<string, Control> ed = new Dictionary<string, Control>(); HashSet<string> bad = new HashSet<string>();
        static readonly string[] Cols = { "번호", "이름", "소속", "신분", "통솔", "무력", "지력", "정치", "병과", "전법", "충성" };
        static readonly int[] ColW = { 46, 66, 118, 52, 42, 42, 42, 42, 58, 84, 42 };

        public static string SaveAt;             // 시험용: 진짜 세이브 폴더 대신 쓸 곳
        public static string SaveDir() { return SaveAt != null ? SaveAt : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "TecmoKoei\\San12\\SAVEDATAPK"); }

        public Shell(string gameDir, string dataDir, string backupDir)
        {
            game = string.IsNullOrEmpty(gameDir) ? null : gameDir; backups = backupDir; cp = new Codec(Path.Combine(dataDir, "글자표.tbl"));
            if (game != null)
            {
                string s0 = Path.Combine(game, "PK\\Scenario\\Scenario0.dat");
                try { if (File.Exists(s0)) baseData = Doc.Open(s0, cp, null); } catch (Exception) { }
            }
            faces = new Faces(game);
            Text = "삼국지12 PK 편집기"; Font = U.F; AutoScaleMode = AutoScaleMode.None; ClientSize = new Size(1400, 836); MinimumSize = new Size(1100, 500);
            StartPosition = FormStartPosition.CenterScreen; KeyPreview = true;
            BuildTop(); BuildTabs(); BuildLeft(); BuildRight(); BuildCity(); BuildForce(); BuildScen(); BuildArt(); BuildFind(); BuildMap(); BuildJoin(); BuildTribe(); BuildItem(); BuildPack(); Enable();
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.S) { Save(); e.SuppressKeyPress = true; }
                if (e.Control && e.KeyCode == Keys.O) { OpenAsk(); e.SuppressKeyPress = true; }
                if (e.Control && e.KeyCode == Keys.F) { FindFocus(); e.SuppressKeyPress = true; }
            };
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (NextGame == null && !Leave1()) e.Cancel = true; };
        }

        void BuildTop()
        {
            Button op = U.Btn("파일 열기", 10, 8, 80, 32); save = U.Btn("저장", 94, 8, 60, 32); saveNew = U.Btn("새 파일로 저장…", 158, 8, 112, 32); saveNew.Click += delegate { AskNewFile(); }; restore = U.Btn("백업에서 되돌리기", 274, 8, 126, 32);
            bulk = U.Btn("고른 무장 한꺼번에 고치기", 412, 8, 172, 32); undo = U.Btn("고른 무장 원래대로", 588, 8, 130, 32);
            back = U.Btn("방금 작업 취소", 722, 8, 104, 32); back.Click += delegate { StepBack(); };
            status.SetBounds(912, 8, 478, 32); status.TextAlign = ContentAlignment.MiddleLeft; status.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right; status.AutoEllipsis = true;
            Controls.AddRange(new Control[] { op, save, saveNew, restore, bulk, undo, back, status });
            op.Click += delegate { OpenAsk(); }; save.Click += delegate { Save(); };
            restore.Click += delegate { Restore(); }; bulk.Click += delegate { Bulk(); }; undo.Click += delegate { Undo(); };
        }

        void BuildLeft()
        {
            Control pg = tabs.TabPages[0];
            pg.Controls.Add(U.Lab("이름 찾기", 6, 8, 58)); q.SetBounds(66, 8, 82, 24);
            foreach (ComboBox c in new ComboBox[] { fForce, fKind, fState }) { c.DropDownStyle = ComboBoxStyle.DropDownList; c.DropDownHeight = 400; pg.Controls.Add(c); }
            fForce.SetBounds(154, 8, 126, 24); fKind.SetBounds(284, 8, 92, 24); fState.SetBounds(380, 8, 86, 24); fChg.Text = "바꾼 무장만"; fChg.SetBounds(474, 8, 96, 24);
            count.SetBounds(572, 8, 86, 24); count.TextAlign = ContentAlignment.MiddleRight;
            pg.Controls.Add(q); pg.Controls.Add(fChg); pg.Controls.Add(count);
            g.SetBounds(6, 38, 654, tabs.TabPages[0].ClientSize.Height - 44); g.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom;
            g.VirtualMode = true; g.ReadOnly = true; g.AllowUserToAddRows = false; g.AllowUserToResizeRows = false; g.RowHeadersVisible = false; g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.BackgroundColor = Color.White; g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing; g.ColumnHeadersHeight = 26; g.RowTemplate.Height = 22;
            typeof(DataGridView).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(g, true, null);
            for (int i = 0; i < Cols.Length; i++) g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Cols[i], Width = ColW[i], SortMode = DataGridViewColumnSortMode.Programmatic });
            g.CellValueNeeded += delegate(object s, DataGridViewCellValueEventArgs e) { if (e.RowIndex < rows.Count) e.Value = Cell(rows[e.RowIndex], e.ColumnIndex); };
            g.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e) { if (doc != null && e.RowIndex < rows.Count && doc.Changed(rows[e.RowIndex])) { e.CellStyle.ForeColor = Color.Firebrick; e.CellStyle.SelectionForeColor = Color.Yellow; } };
            g.ColumnHeaderMouseClick += delegate(object s, DataGridViewCellMouseEventArgs e) { if (e.Button != MouseButtons.Left) return; SortBy(e.ColumnIndex); };
            g.CurrentCellChanged += delegate { if (!loading && g.CurrentCell != null && g.CurrentCell.RowIndex < rows.Count) ShowGen(rows[g.CurrentCell.RowIndex]); };
            pg.Controls.Add(g);
            fKind.Items.AddRange(new object[] { "모든 무장", "신무장", "발탁무장" }); fKind.SelectedIndex = 0;
            fKind.SelectedIndexChanged += delegate { if (loading || doc == null) return; Refill(); Say(rows.Count == 0 && fKind.SelectedIndex > 0 && !doc.IsSave ? "시나리오에는 " + fKind.Text + "이 들어 있지 않습니다. 세이브를 열어 주세요." : "", true); };
            q.TextChanged += delegate { Refill(); }; fForce.SelectedIndexChanged += delegate { if (!loading) Refill(); }; fState.SelectedIndexChanged += delegate { if (!loading) Refill(); }; fChg.CheckedChanged += delegate { Refill(); };
        }

        object Cell(int i, int c)
        {
            if (doc == null) return "";
            switch (c)
            {
                case 0: return i;
                case 1: return doc.Name(i);
                case 2: { string s = doc.ForceName(doc.ForceOf(i)); return s; }
                default: Field f = Schema.ByKey[Cols[c]]; return f.Kind == Kind.Num ? (object)f.Get(doc.Gen, i * Doc.Rec) : doc.Show(f, i);
            }
        }

        public void SortBy(int c) { if (sortCol == c) sortDesc = !sortDesc; else { sortCol = c; sortDesc = c >= 4 && c <= 7 || c == 10; } Refill(); }

        public void Refill()
        {
            if (doc == null) return;
            HashSet<int> keep = new HashSet<int>(Selected());
            string s = q.Text.Trim(); Item a = fForce.SelectedItem as Item, b = fState.SelectedItem as Item;
            List<int> l = new List<int>();
            for (int i = 0; i < Doc.Count; i++)
            {
                string n = doc.Name(i); if (n.Trim() == "") continue;
                if (s != "" && !n.Contains(s)) continue;
                if (fKind.SelectedIndex > 0 && Doc.KindOf(i) != fKind.SelectedIndex) continue;
                if (a != null && a.V >= -1 && doc.ForceOf(i) != a.V) continue;
                if (b != null && b.V >= 0 && Schema.ByKey["신분"].Get(doc.Gen, i * Doc.Rec) != b.V) continue;
                if (fChg.Checked && !doc.Changed(i)) continue;
                l.Add(i);
            }
            Dictionary<int, object> key = new Dictionary<int, object>(); foreach (int i in l) key[i] = Cell(i, sortCol);
            l.Sort(delegate(int x, int y)
            {
                int r = key[x] is int ? ((int)key[x]).CompareTo((int)key[y]) : string.Compare((string)key[x], (string)key[y], StringComparison.CurrentCulture);
                return r != 0 ? (sortDesc ? -r : r) : x - y;
            });
            loading = true;
            rows = l; g.RowCount = 0; g.RowCount = rows.Count;
            for (int i = 0; i < Cols.Length; i++) g.Columns[i].HeaderCell.SortGlyphDirection = i != sortCol ? SortOrder.None : sortDesc ? SortOrder.Descending : SortOrder.Ascending;
            int at = rows.IndexOf(cur); if (at < 0 && rows.Count > 0) at = 0;
            if (at >= 0) g.CurrentCell = g.Rows[at].Cells[0];
            if (keep.Count > 1) { g.ClearSelection(); for (int i = 0; i < rows.Count; i++) if (keep.Contains(rows[i])) g.Rows[i].Selected = true; }
            loading = false;
            count.Text = rows.Count + "명"; g.Invalidate();
            if (at >= 0) { if (rows[at] != cur) ShowGen(rows[at]); } else ShowGen(-1);
        }

        public List<int> Selected()
        {
            List<int> r = new List<int>();
            foreach (DataGridViewRow x in g.SelectedRows) if (x.Index < rows.Count) r.Add(rows[x.Index]);
            r.Sort(); return r;
        }

        GroupBox Box(string t, int x, int y, int w, int h) { GroupBox b = new GroupBox { Text = t, Left = x, Top = y, Width = w, Height = h, Font = U.F }; right.Controls.Add(b); return b; }

        // 항목 하나: 이름표 + 고치는 칸
        void Put(Control box, string key, int x, int y, int lw, int w)
        {
            Field f = Schema.ByKey[key];
            Label l = U.Lab(f.Label, x, y, lw); box.Controls.Add(l); Control c;
            if (f.Kind == Kind.Num)
            {
                NumericUpDown n = new NumericUpDown { Minimum = f.Min, Maximum = f.Max }; c = n;
                n.ValueChanged += delegate { Commit(f, (int)n.Value); };
                n.TextChanged += delegate { int v; if (int.TryParse(n.Text, out v) && v >= n.Minimum && v <= n.Maximum) Commit(f, v); };
                n.Enter += delegate { n.Select(0, n.Text.Length); };
            }
            else if (f.Kind == Kind.List)
            {
                ComboBox b = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DropDownHeight = 400 }; c = b;
                b.SelectedIndexChanged += delegate { if (b.SelectedItem != null) Commit(f, ((Item)b.SelectedItem).V); };
                b.MouseWheel += delegate(object s, MouseEventArgs e) { if (!b.DroppedDown) ((HandledMouseEventArgs)e).Handled = true; };
            }
            else if (f.Kind == Kind.Person)
            {
                Button b = U.Btn("", 0, 0, 10, 24); c = b;
                b.Click += delegate
                {
                    if (cur < 0) return;
                    using (PersonDialog d = new PersonDialog(doc, f.Label, f.Get(doc.Gen, cur * Doc.Rec), f.Min < 0))
                        if (d.ShowDialog(this) == DialogResult.OK) { Commit(f, d.Result); ShowGen(cur); }
                };
            }
            else
            {
                TextBox t = new TextBox { MaxLength = f.Width - 1 }; c = t;
                t.TextChanged += delegate { CommitText(f, t); };
            }
            c.SetBounds(x + lw, y, w, 24); box.Controls.Add(c); ed[key] = c;
        }

        void BuildRight()
        {
            right.SetBounds(668, 4, tabs.TabPages[0].ClientSize.Width - 672, tabs.TabPages[0].ClientSize.Height - 8); right.AutoScroll = true; right.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right; tabs.TabPages[0].Controls.Add(right);
            GroupBox b = Box("기본", 0, 0, 684, 160);
            pic.SetBounds(12, 22, 90, 128); pic.BorderStyle = BorderStyle.FixedSingle; pic.SizeMode = PictureBoxSizeMode.Zoom; pic.BackColor = Color.Gainsboro; b.Controls.Add(pic);
            Put(b, "성", 116, 24, 32, 60); Put(b, "명", 220, 24, 36, 60); Put(b, "자", 328, 24, 24, 60); Put(b, "성별", 424, 24, 36, 60); Put(b, "읽기", 532, 24, 50, 90);
            Put(b, "얼굴", 116, 56, 66, 70); Button fb = U.Btn("그림 보고 고르기", 258, 55, 120, 26); b.Controls.Add(fb); Put(b, "관직", 400, 56, 36, 110);
            role.SetBounds(116, 88, 560, 22); state.SetBounds(116, 116, 400, 34); state.TextAlign = ContentAlignment.MiddleLeft; role.Font = U.FB; b.Controls.Add(role); b.Controls.Add(state);
            move = U.Btn("다른 도시로 옮기기…", 526, 118, 146, 30); b.Controls.Add(move);
            fb.Click += delegate { PickFace(); }; move.Click += delegate { MoveSel(); };

            b = Box("능력", 0, 166, 684, 92);
            string[] st = { "통솔", "무력", "지력", "정치" };
            for (int i = 0; i < 4; i++) { Put(b, st[i], 12 + i * 112, 24, 40, 58); Put(b, st[i] + "성장", 12 + i * 112, 56, 40, 58); }
            foreach (Control c in b.Controls) if (c is Label && c.Text.EndsWith("성장")) c.Text = "성장";
            Put(b, "병과", 470, 24, 36, 150); Put(b, "전법", 470, 56, 36, 150);

            b = Box("특기", 0, 264, 684, 112);
            for (int i = 0; i < 20; i++)
            {
                Field f = Schema.ByKey["특기" + i]; CheckBox c = new CheckBox { Left = 14 + (i % 10) * 66, Top = 22 + (i / 10) * 26, Width = 64, Height = 24 };
                c.CheckedChanged += delegate { Commit(f, c.Checked ? 1 : 0); }; b.Controls.Add(c); ed[f.Key] = c;
            }
            Put(b, "용맹", 14, 78, 36, 76); Button on = U.Btn("전부 켜기", 486, 76, 88, 27), off = U.Btn("전부 끄기", 582, 76, 88, 27); b.Controls.Add(on); b.Controls.Add(off);
            on.Click += delegate { Skills(0); }; off.Click += delegate { Skills(1); };

            b = Box("비책", 0, 382, 684, 60);
            for (int i = 0; i < 5; i++) Put(b, "비책" + (i + 1), 12 + i * 133, 24, 42, 86);

            b = Box("충성·성향·수명", 0, 448, 684, 92);
            Put(b, "충성", 12, 24, 40, 58); Put(b, "봉록", 124, 24, 40, 66); Put(b, "의리", 244, 24, 40, 50); Put(b, "상성", 346, 24, 40, 58); Put(b, "등급", 456, 24, 36, 48); Put(b, "음성", 552, 24, 36, 84);
            Put(b, "생년", 12, 56, 40, 58); Put(b, "등장년", 124, 56, 46, 60); Put(b, "몰년", 244, 56, 40, 58); Put(b, "사인", 358, 56, 62, 86);

            b = Box("인물 관계 (단추를 누르면 바꿀 수 있습니다)", 0, 546, 684, 190);
            Put(b, "부친", 12, 24, 40, 88); Put(b, "모친", 148, 24, 40, 88); Put(b, "의형", 284, 24, 48, 88); Put(b, "혈연", 430, 24, 70, 88);
            for (int i = 0; i < 3; i++) Put(b, "배우자" + (i + 1), 12 + i * 156, 56, 56, 88);
            for (int i = 0; i < 5; i++) { Put(b, "친애" + (i + 1), 12 + i * 133, 100, 42, 86); Put(b, "혐오" + (i + 1), 12 + i * 133, 134, 42, 86); }
            Button bond = U.Btn("친애·혐오 한꺼번에…", 520, 55, 150, 28); b.Controls.Add(bond); bond.Click += delegate { AskBonds(); };
        }

        void Enable()
        {
            bool o = doc != null, c = o && cur >= 0; save.Enabled = o && (doc.AnyChange || doc.TechOffs > 0 || warLack); back.Enabled = o && steps.Count > 0; restore.Enabled = saveNew.Enabled = o; bulk.Enabled = undo.Enabled = c && tabs.SelectedIndex == 0; right.Enabled = c;
            Text = "삼국지12 PK 편집기" + (o ? " — " + (doc.IsSave ? "세이브" : "시나리오") + " 「" + doc.Title + "」 " + Path.GetFileName(doc.Path) + (save.Enabled ? "  (저장 안 됨)" : "") : "");
        }

        void Say(string t, bool err) { status.Text = t; status.ForeColor = err ? Color.Firebrick : Color.DarkGreen; }
        void After() { Enable(); g.InvalidateRow(Math.Max(0, Math.Min(g.RowCount - 1, rows.IndexOf(cur)))); Head(); }

        void Commit(Field f, int v)
        {
            if (loading || doc == null || cur < 0) return;
            if (f.Get(doc.Gen, cur * Doc.Rec) == v) return;
            f.Set(doc.Gen, cur * Doc.Rec, v); After();
        }

        void CommitText(Field f, TextBox t)
        {
            if (loading || doc == null || cur < 0) return;
            int r = cur * Doc.Rec;
            try
            {
                if (cp.Read(doc.Gen, r + f.Off, f.Width) != t.Text)
                {
                    byte[] b;
                    if (cp.Read(doc.Orig, r + f.Off, f.Width) == t.Text) { b = new byte[f.Width]; Buffer.BlockCopy(doc.Orig, r + f.Off, b, 0, f.Width); }
                    else b = cp.Write(t.Text, f.Width, f.Label);
                    Buffer.BlockCopy(b, 0, doc.Gen, r + f.Off, f.Width);
                }
                bad.Remove(f.Key); t.BackColor = SystemColors.Window; Say("", false);
            }
            catch (Exception e) { bad.Add(f.Key); t.BackColor = Color.MistyRose; Say(e.Message, true); }
            After();
        }

        void Head()
        {
            if (doc == null || cur < 0) { role.Text = state.Text = ""; pic.Image = null; return; }
            string r = doc.Roles(cur); role.Text = cur + "번  " + doc.Name(cur) + new string[] { "", " (신무장)", " (발탁무장)" }[Doc.KindOf(cur)] + (r == "" ? "" : "  —  " + r);
            string fn = doc.Show(Schema.ByKey["군단"], cur);
            state.Text = "신분: " + doc.Show(Schema.ByKey["신분"], cur) + "     소속: " + fn + "     있는 곳: " + doc.Place(cur);
            int id = Schema.ByKey["얼굴"].Get(doc.Gen, cur * Doc.Rec); pic.Image = faces.Get(3, id);
            move.Enabled = doc.MoveBlock(cur) == null;
        }

        public void ShowGen(int i)
        {
            cur = i; loading = true; bad.Clear();
            try
            {
                if (i >= 0)
                    foreach (KeyValuePair<string, Control> kv in ed)
                    {
                        Field f = Schema.ByKey[kv.Key]; int r = i * Doc.Rec;
                        if (f.Kind == Kind.Text) { kv.Value.Text = cp.Read(doc.Gen, r + f.Off, f.Width); kv.Value.BackColor = SystemColors.Window; continue; }
                        int v = f.Get(doc.Gen, r);
                        NumericUpDown n = kv.Value as NumericUpDown; ComboBox c = kv.Value as ComboBox; CheckBox k = kv.Value as CheckBox;
                        if (n != null) { n.Maximum = Math.Max(f.Max, v); n.Minimum = Math.Min(f.Min, v); n.Value = v; }
                        else if (c != null) U.Pick(c, doc, f, v);
                        else if (k != null) k.Checked = v != 0;
                        else kv.Value.Text = v < 0 ? "없음" : doc.Name(v);
                    }
            }
            finally { loading = false; }
            Head(); Enable();
        }

        void Skills(int how) { if (cur < 0) return; BulkDialog.Do(doc, cur, null, 3, how, 0); ShowGen(cur); After(); }

        void PickFace()
        {
            if (cur < 0) return;
            if (faces.Ids.Count == 0) { MessageBox.Show(this, "게임 폴더의 얼굴 그림을 찾지 못했습니다. 번호로 바꿔 주세요.", Text); return; }
            Field f = Schema.ByKey["얼굴"];
            using (FaceDialog d = new FaceDialog(faces, f.Get(doc.Gen, cur * Doc.Rec))) if (d.ShowDialog(this) == DialogResult.OK) { Commit(f, d.Result); ShowGen(cur); }
        }

        void MoveSel()
        {
            List<int> l = Selected(); if (!l.Contains(cur)) { l.Clear(); l.Add(cur); }
            using (CityDialog d = new CityDialog(doc, l.Count == 1 ? doc.Name(l[0]) : "고른 무장 " + l.Count + "명", l))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                Step("무장 옮기기"); List<string> no = new List<string>(); int ok = 0;
                foreach (int i in l) try { doc.MoveTo(i, d.Result, d.show.Checked); ok++; } catch (Exception e) { no.Add(e.Message); }
                Mark(); WorldFill(); Refill(); ShowGen(cur); After(); g.Invalidate(); Say(ok + "명을 " + doc.Names["도시"][d.Result] + "(으)로 옮겼습니다." + (no.Count > 0 ? " 옮기지 못한 무장 " + no.Count + "명." : ""), no.Count > 0);
                if (no.Count > 0) { if (no.Count > 15) { int m = no.Count - 15; no.RemoveRange(15, m); no.Add("… 외 " + m + "명"); } MessageBox.Show(this, string.Join("\n", no.ToArray()), "옮기지 못한 무장"); }
            }
        }

        void Bulk()
        {
            List<int> l = Selected(); if (l.Count == 0) return; State st = doc.Snap("한꺼번에 고치기");
            using (BulkDialog d = new BulkDialog(doc, l)) if (d.ShowDialog(this) == DialogResult.OK) { steps.Add(st); Mark(); Refill(); ShowGen(cur); g.Invalidate(); Enable(); Say(l.Count + "명에게 적용했습니다. 아직 저장하지 않았습니다.", false); }
        }

        void Undo()
        {
            List<int> l = Selected(); if (l.Count == 0) return; Step("고른 무장 원래대로"); int kept = 0;
            foreach (int i in l) if (doc.RevertGen(i)) kept++;
            Mark();
            WorldFill(); Refill(); if (cur >= 0) ShowGen(cur); g.Invalidate();
            Say(l.Count + "명을 마지막 저장 상태로 되돌렸습니다." + (kept > 0 ? " 도시·세력을 바꾼 뒤라 " + kept + "명의 소속과 위치는 그대로 뒀습니다." : ""), false);
        }

        // 숫자 칸에 치고 있던 값을 확정한다
        void Settle() { foreach (Control c in ed.Values) { NumericUpDown n = c as NumericUpDown; if (n != null) Commit(Schema.ByKey[KeyOf(n)], (int)n.Value); } }
        string KeyOf(Control c) { foreach (KeyValuePair<string, Control> kv in ed) if (kv.Value == c) return kv.Key; return null; }

        bool Leave1()
        {
            if (doc != null && cur >= 0) Settle();
            if (doc == null || (!doc.AnyChange && bad.Count == 0 && !sBad)) return true;
            DialogResult r = MessageBox.Show(this, "저장하지 않은 내용이 있습니다. 저장할까요?", "삼국지12 PK 편집기", MessageBoxButtons.YesNoCancel);
            if (r == DialogResult.No) return true;
            return r == DialogResult.Yes && Save();
        }

        void OpenAsk()
        {
            if (!Leave1()) return;
            using (OpenDialog d = new OpenDialog(game, cp)) if (d.ShowDialog(this) == DialogResult.OK) { if (d.NewGame != null) { NextGame = d.NewGame; Close(); } else OpenPath(d.Result); }
        }

        public bool OpenPath(string p)
        {
            Doc d; try { d = Doc.Open(p, cp, baseData); } catch (Exception e) { MessageBox.Show(this, "열지 못했습니다.\n\n" + e.Message, "삼국지12 PK 편집기"); return false; }
            if (doc == null || !SamePath(doc.Path, p)) FindClear();
            doc = d; cur = -1; steps.Clear(); loading = true;
            foreach (KeyValuePair<string, Control> kv in ed)
            {
                Field f = Schema.ByKey[kv.Key]; ComboBox c = kv.Value as ComboBox; if (c != null) U.Fill(c, doc, f, 0, false);
                if (f.Key.StartsWith("특기")) kv.Value.Text = doc.LabelOf(f);
            }
            fState.Items.Clear(); fState.Items.Add(new Item(-2, "모든 신분")); for (int i = 0; i < 6; i++) fState.Items.Add(new Item(i, doc.Names["신분"][i])); fState.SelectedIndex = 0;
            q.Text = ""; fKind.SelectedIndex = 0; fChg.Checked = false; loading = false;
            FillForceFilter(); Refill(); WorldFill(); WarLook(); Enable(); ArtDoc(); int off = doc.TechOffs; Say("열었습니다: " + p + (off > 0 ? "   게임 속 기술 설명이 옛것인 도시가 " + off + "곳 있습니다. [저장]을 누르면 맞춥니다." : ""), false); if (warLack) Say("이 파일은 두 도시가 같은 전장을 쓰는데 실행 파일에 전장 기능이 없습니다. [저장]을 누르면 넣습니다.", true); return true;
        }

        bool Save()
        {
            if (doc == null) return false;
            if (cur >= 0) Settle();
            if (Blocked()) return false;
            List<string> df = doc.DiffWorld(); int nw = df.Count; List<string> dg = doc.Diff(); df.AddRange(dg); if (!WarReady()) return false; if (df.Count == 0) { Enable(); Say("바뀐 내용이 없습니다.", false); return true; }
            using (SaveDialog d = new SaveDialog(df, "도시·세력·시나리오 " + nw + "건, 무장 " + dg.Count + "명이 바뀝니다.", doc.Path)) if (d.ShowDialog(this) != DialogResult.OK) return false;
            try { doc.Save(backups); } catch (Exception e) { MessageBox.Show(this, "저장하지 못했습니다.\n\n" + e.Message, "삼국지12 PK 편집기"); return false; }
            WorldFill(); Refill(); Enable(); g.Invalidate(); Say("저장했습니다. 백업도 만들었습니다.", false); return true;
        }

        string lastDir;                          // 새 파일로 저장한 마지막 폴더
        void AskNewFile()
        {
            if (doc == null || Blocked()) return;
            using (SaveFileDialog d = new SaveFileDialog { Title = "새 파일로 저장 (원본은 그대로 둡니다)", Filter = doc.IsSave ? "삼국지12 세이브 (*.S12)|*.S12" : "삼국지12 시나리오 (*.dat)|*.dat", FileName = Path.GetFileName(doc.Path), InitialDirectory = lastDir ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), RestoreDirectory = true, OverwritePrompt = true })
                if (d.ShowDialog(this) == DialogResult.OK && WarReady()) SaveNew(d.FileName);
        }
        public bool SaveNew(string p)
        {
            string from = Path.GetFileName(doc.Path); int n = Doc.NumberOf(p), was = Doc.NumberOf(doc.Path);
            try { doc.SaveNew(p, backups); } catch (Exception e) { MessageBox.Show(this, "저장하지 못했습니다.\n\n" + e.Message, "삼국지12 PK 편집기"); return false; }
            lastDir = Path.GetDirectoryName(p); if (!OpenPath(p)) return false;
            Say("새 파일로 저장하고 그 파일을 열었습니다. 원본 " + from + " 은 그대로입니다." + (doc.IsSave || n > 0 ? "" : " 게임에서 쓰려면 이름이 Scenario번호.dat 이어야 합니다."), false); return true;
        }

        void Restore()
        {
            if (doc.AnyChange && MessageBox.Show(this, "저장하지 않은 내용은 사라집니다. 계속할까요?", "삼국지12 PK 편집기", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            BackupDialog d; Cursor = Cursors.WaitCursor; try { d = new BackupDialog(doc, baseData, doc.BackupDir(backups)); } catch (Exception e) { MessageBox.Show(this, "백업을 읽지 못했습니다.\n\n" + e.Message, "삼국지12 PK 편집기"); return; } finally { Cursor = Cursors.Default; }
            using (d)
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { doc.Restore(d.Result, backups); } catch (Exception e) { MessageBox.Show(this, "되돌리지 못했습니다.\n\n" + e.Message, "삼국지12 PK 편집기"); return; }
                if (OpenPath(doc.Path)) Say("백업 상태로 되돌렸습니다. 되돌리기 직전 상태도 백업했습니다.", false);
            }
        }

        public void SelectGen(int i) { int k = rows.IndexOf(i); if (k >= 0) g.CurrentCell = g.Rows[k].Cells[0]; }

        // 화면 점검용: 창을 화면 밖에 띄워 그림으로 저장
        public static void Shot(Form f, string png, Action act)
        {
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-4000, -4000); f.ShowInTaskbar = false; f.Show(); Application.DoEvents();
            if (act != null) act(); Application.DoEvents(); f.Refresh();
            using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(png, ImageFormat.Png); }
        }

        public static void Run(string game, string data, string backups)
        {
            Application.EnableVisualStyles();
            while (true)
            {
                Shell s = new Shell(game, data, backups); s.Shown += delegate { s.OpenAsk(); };
                Application.Run(s); if (s.NextGame == null) return;
                game = s.NextGame; try { File.WriteAllText(Path.Combine(data, "folder.txt"), game + "\r\n", System.Text.Encoding.UTF8); } catch (Exception) { }   // 못 적으면 이번에만 쓴다
            }
        }
    }
}
