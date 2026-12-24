// 삼국지12 PK 편집기 — 지도 화면 (보기만 한다. 게임 파일을 고치지 않는다)
// 근거: ANALYSIS.md 81절. 지도 그림은 게임의 resfiles_00.bin 310번을 그때그때 읽는다
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GenEdit
{
    public class CityMap
    {
        public const int N = 512, W = 312, H = 352;           // 그림은 512x512, 실제 지도는 왼쪽 위 312x352
        // 도시 점의 자리. 게임의 작은 지도 자리표와 순서까지 맞는 것을 확인했다
        public static readonly Point[] Dot = { new Point(282, 25), new Point(240, 49), new Point(201, 52), new Point(210, 78), new Point(195, 110), new Point(161, 94), new Point(226, 100), new Point(257, 100), new Point(276, 153), new Point(252, 151), new Point(231, 124), new Point(190, 137), new Point(190, 163), new Point(199, 183), new Point(153, 136), new Point(115, 139), new Point(78, 126), new Point(50, 92), new Point(231, 180), new Point(221, 209), new Point(254, 196), new Point(284, 195), new Point(288, 226), new Point(206, 234), new Point(152, 165), new Point(167, 192), new Point(141, 206), new Point(181, 215), new Point(119, 175), new Point(148, 233), new Point(177, 243), new Point(123, 256), new Point(183, 274), new Point(149, 269), new Point(113, 209), new Point(85, 160), new Point(65, 177), new Point(79, 219), new Point(57, 203), new Point(72, 264) };
        // 세력 색 번호별 땅 색(게임 표)
        public static readonly int[] Colors = { 0x9393f3, 0x90ae77, 0xe67f93, 0xc5b294, 0x8f7fb7, 0xababab, 0x8feeef, 0xf3e286, 0xfacdd8, 0xc7e9c3, 0x8e8e8e, 0xf8ae85, 0xd0c2d5, 0xad8aa2, 0xc77f8b, 0xc4e398, 0xe1a1bc, 0xc2c8dc, 0xe2ffc0, 0x7fccbc, 0xa29c7f, 0xa09cbf, 0xcdcdcd, 0xb9b1a0, 0x7fadce, 0xd495a7, 0xf8a8a8, 0xf2dd8a, 0xf2c58c, 0xe0cfa9, 0xc995bb, 0xbb7fc9, 0xc2a28e, 0x7fb8a7, 0xfaccb1, 0x88a4ad, 0xc2b5db, 0x7fc6e1, 0x7fd29d, 0xf799a7, 0xffe6bf, 0xecff7f, 0xb7dabb, 0x7faca3, 0xbfd2e5, 0x7fb7d3, 0xd8be8e, 0xb5dad1, 0x7eff7e, 0xf992f9, 0xc4c086, 0x92f995, 0xdec5d6, 0xfbcdc3, 0xf2ddba, 0xdeffaa, 0xc0fffd, 0xffad9f, 0xffb6a8, 0xddcdff, 0xf2ddba, 0xfbcdc3, 0xdec5d6, 0xd3efba, 0x92f995, 0xc4c086 };
        public int[] Tex; public sbyte[] Lab;

        public static CityMap Load(string game)
        {
            if (game == null) return null; string p = Path.Combine(game, "resfiles_00.bin"); if (!File.Exists(p)) return null;
            byte[] b;
            using (BinaryReader r = new BinaryReader(new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
            {
                byte[] h = r.ReadBytes(16); if (h.Length < 16 || Encoding.ASCII.GetString(h, 0, 4) != "LINK" || BitConverter.ToInt32(h, 4) <= 310) return null;
                r.BaseStream.Position = 16 + 8 * 310; long off = r.ReadUInt32(); if (r.ReadUInt32() != N * N * 4 + 44) return null; r.BaseStream.Position = off; b = r.ReadBytes(N * N * 4 + 44);
            }
            if (b.Length != N * N * 4 + 44 || Encoding.ASCII.GetString(b, 0, 4) != "GT1G") return null;
            CityMap m = new CityMap { Tex = new int[N * N], Lab = new sbyte[N * N] }; Buffer.BlockCopy(b, 44, m.Tex, 0, N * N * 4); return m.Split() ? m : null;
        }

        static int Lum(int v) { return Math.Max(v >> 16 & 255, Math.Max(v >> 8 & 255, v & 255)); }
        static bool Land(int v) { return (v >> 24 & 255) > 200; }
        // 도시 점에서 경계선까지 번져 땅을 나누고, 경계선 화소는 가까운 땅에 붙인다
        bool Split()
        {
            for (int i = 0; i < Lab.Length; i++) Lab[i] = -1; int[] go = { 1, -1, N, -N }; Queue<int> q = new Queue<int>();
            for (int c = 0; c < Dot.Length; c++)
            {
                int at = -1, best = 99;
                for (int y = -6; y <= 6; y++) for (int x = -6; x <= 6; x++) { int i = (Dot[c].Y + y) * N + Dot[c].X + x, e = Math.Abs(x) + Math.Abs(y); if (i >= 0 && i < Lab.Length && e < best && Land(Tex[i]) && Lum(Tex[i]) > 140) { best = e; at = i; } }
                if (at < 0 || Lab[at] >= 0) return false; int size = 0; Lab[at] = (sbyte)c; q.Enqueue(at);
                while (q.Count > 0) { int i = q.Dequeue(); size++; foreach (int g in go) { int k = i + g; if (k < 0 || k >= Lab.Length || Lab[k] >= 0 || !Land(Tex[k]) || Lum(Tex[k]) <= 140) continue; Lab[k] = (sbyte)c; q.Enqueue(k); } }
                if (size < 300 || size > 6000) return false;
            }
            for (int t = 0; t < 8; t++)
            {
                sbyte[] n = (sbyte[])Lab.Clone();
                for (int i = N; i < Lab.Length - N; i++) if (Lab[i] < 0 && Land(Tex[i])) foreach (int g in go) if (Lab[i + g] >= 0) { n[i] = Lab[i + g]; break; }
                Lab = n;
            }
            return true;
        }

        // color[c] = 도시 땅의 색(-1 이면 칠하지 않음), dim[c] = 흐리게
        public Bitmap Paint(int[] color, bool[] dim, int hot)
        {
            int[] o = new int[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                int v = Tex[y * N + x], c = Lab[y * N + x], a = v >> 24 & 255, r = v & 255, g = v >> 8 & 255, b = v >> 16 & 255;
                if (Swap) { int s = r; r = b; b = s; }
                if (c >= 0)
                {
                    int k = color[c]; if (k >= 0) { r = r * (k >> 16 & 255) / 200; g = g * (k >> 8 & 255) / 200; b = b * (k & 255) / 200; }
                    if (dim[c]) { int m = (r + g + b) / 3; r = (r + m * 3) / 4 / 2 + 105; g = (g + m * 3) / 4 / 2 + 105; b = (b + m * 3) / 4 / 2 + 105; }
                    if (c == hot) { r += 38; g += 38; b += 38; }
                    r = Math.Min(r, 255); g = Math.Min(g, 255); b = Math.Min(b, 255);
                }
                o[y * W + x] = a << 24 | r << 16 | g << 8 | b;
            }
            Bitmap t = new Bitmap(W, H, PixelFormat.Format32bppArgb); BitmapData d = t.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, t.PixelFormat); Marshal.Copy(o, 0, d.Scan0, o.Length); t.UnlockBits(d); return t;
        }
        const bool Swap = true;                                // 그림은 파랑·초록·빨강 순서로 들어 있다
        public int Hit(float x, float y)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y), n = -1; if (i >= 0 && j >= 0 && i < W && j < H && Lab[j * N + i] >= 0) return Lab[j * N + i];
            double best = 7; for (int c = 0; c < Dot.Length; c++) { double e = Math.Sqrt((Dot[c].X - x) * (Dot[c].X - x) + (Dot[c].Y - y) * (Dot[c].Y - y)); if (e < best) { best = e; n = c; } } return n;
        }
    }

    public class MapBox : Control
    {
        public CityMap Map; public string[] Names; public int[] Color1 = new int[40]; public bool[] Dim = new bool[40]; public int Cur = -1, Hot = -1; public Action<int> Hover, Pick; Bitmap img;
        public MapBox() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Color.FromArgb(58, 66, 74); }
        public float Zoom { get { return Math.Min((Width - 16f) / CityMap.W, (Height - 16f) / CityMap.H); } }
        public PointF Org { get { float z = Zoom; return new PointF((Width - CityMap.W * z) / 2, (Height - CityMap.H * z) / 2); } }
        public PointF Spot(int c) { float z = Zoom; PointF o = Org; return new PointF(o.X + (CityMap.Dot[c].X + .5f) * z, o.Y + (CityMap.Dot[c].Y + .5f) * z); }
        public void Redo() { if (img != null) img.Dispose(); img = null; Invalidate(); }
        public int At(Point p) { float z = Zoom; if (z <= 0 || Names == null) return -1; PointF o = Org; if (Map != null) return Map.Hit((p.X - o.X) / z, (p.Y - o.Y) / z); for (int c = 0; c < 40; c++) { PointF s = Spot(c); if (Math.Abs(s.X - p.X) < 16 && Math.Abs(s.Y - p.Y) < 16) return c; } return -1; }
        void SetHot(int c) { if (c == Hot) return; Hot = c; Cursor = c >= 0 ? Cursors.Hand : Cursors.Default; Redo(); if (Hover != null) Hover(c); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); SetHot(At(e.Location)); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SetHot(-1); }
        protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); int c = At(e.Location); if (e.Button == MouseButtons.Left && c >= 0 && Pick != null) Pick(c); }
        protected override void Dispose(bool d) { if (d && img != null) img.Dispose(); base.Dispose(d); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; float z = Zoom; if (Names == null || z <= 0) return; PointF o = Org; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (Map != null) { if (img == null) img = Map.Paint(Color1, Dim, Hot); g.DrawImage(img, o.X, o.Y, CityMap.W * z, CityMap.H * z); }
            using (Font f = new Font("맑은 고딕", Math.Max(8f, Math.Min(11f, z * 4.6f)), FontStyle.Bold))
            using (Pen edge = new Pen(Color.FromArgb(225, 20, 20, 20), 3.4f)) using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
            {
                edge.LineJoin = LineJoin.Round;
                for (int c = 0; c < 40; c++)
                {
                    PointF s = Spot(c); bool dim = Dim[c]; int k = Color1[c] < 0 ? 0xd0d0d0 : Color1[c];
                    if (c == Cur) { using (Pen w = new Pen(Color.White, 3)) using (Pen w2 = new Pen(Color.FromArgb(200, 180, 30, 30), 2)) { g.DrawEllipse(w, s.X - 11, s.Y - 11, 22, 22); g.DrawEllipse(w2, s.X - 13.5f, s.Y - 13.5f, 27, 27); } }
                    using (SolidBrush b = new SolidBrush(dim ? Color.Gray : Color.FromArgb(255, Color.FromArgb(k)))) g.FillRectangle(b, s.X - 4, s.Y - 4, 8, 8); using (Pen b = new Pen(Color.FromArgb(dim ? 130 : 255, 0, 0, 0), 1.6f)) g.DrawRectangle(b, s.X - 4, s.Y - 4, 8, 8);
                    using (GraphicsPath t = new GraphicsPath()) { t.AddString(Names[c], f.FontFamily, (int)f.Style, f.SizeInPoints * g.DpiY / 72, new PointF(s.X, s.Y + (c == Cur ? 13 : 5)), sf); if (!dim) g.DrawPath(edge, t); using (SolidBrush b = new SolidBrush(dim ? Color.FromArgb(150, 60, 60, 60) : c == Hot ? Color.Yellow : Color.White)) g.FillPath(b, t); }
                }
            }
        }
    }

    public partial class Shell
    {
        MapBox mb = new MapBox(); Label mTip = new Label(); ComboBox mF = new ComboBox(); bool mload, mread; int mForce = -2;

        void BuildMap()
        {
            TabPage t = tabs.TabPages[TCity]; int h = t.ClientSize.Height;
            mb.SetBounds(6, 74, 548, h - 104); mb.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom; t.Controls.Add(mb);
            mTip.SetBounds(6, h - 27, 548, 22); mTip.Anchor = AnchorStyles.Left | AnchorStyles.Bottom; mTip.TextAlign = ContentAlignment.MiddleLeft; mTip.AutoEllipsis = true; t.Controls.Add(mTip);
            mF.SetBounds(374, 42, 180, 24); mF.DropDownStyle = ComboBoxStyle.DropDownList; mF.DrawMode = DrawMode.OwnerDrawFixed; mF.ItemHeight = 17; mF.DropDownHeight = 420; t.Controls.Add(mF);
            mF.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                e.DrawBackground(); if (e.Index < 0) return; Item x = (Item)mF.Items[e.Index]; int left = e.Bounds.Left + 3;
                if (x.V != -2) { using (SolidBrush b = new SolidBrush(x.V < 0 || doc == null ? Color.Gainsboro : ForceColor(doc.ColorOf(x.V)))) e.Graphics.FillRectangle(b, left, e.Bounds.Top + 2, 20, e.Bounds.Height - 5); e.Graphics.DrawRectangle(Pens.Gray, left, e.Bounds.Top + 2, 20, e.Bounds.Height - 5); left += 26; }
                TextRenderer.DrawText(e.Graphics, x.ToString(), U.F, new Point(left, e.Bounds.Top + 1), e.ForeColor);
            };
            mF.SelectedIndexChanged += delegate { if (mload || mF.SelectedItem == null) return; mForce = ((Item)mF.SelectedItem).V; cqX.Enabled = cqX.Enabled || mForce != -2; MapFill(); };
            mb.Hover = delegate(int c) { MapTip(c); };
            mb.Pick = delegate(int c) { if (doc == null && aName == null) return; GoCity(c); };
            SideShow();
        }

        // 찾던 말에 안 맞는 도시를 눌렀으면 찾기를 풀고 고른다
        void GoCity(int c) { if (cHit[c]) { PickCity(c); return; } bool l = wload; wload = true; cq.Text = ""; aqMod.Checked = false; wload = l; CityFind(c); }

        public static Color ForceColor(int n) { return n >= 0 && n < CityMap.Colors.Length ? Color.FromArgb(255, Color.FromArgb(CityMap.Colors[n])) : Color.Silver; }

        // 지금 자료로 지도를 다시 칠한다
        void MapFill()
        {
            if (!tMap.Checked || tabs.SelectedIndex != TCity) return;
            if (!mread) { mread = true; try { mb.Map = CityMap.Load(game); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            if (doc != null && mForce >= 0 && !doc.ForceUsed(mForce)) mForce = -2;
            for (int c = 0; c < 40; c++) { int f = doc == null ? -1 : doc.CityForce(c); mb.Color1[c] = f < 0 ? -1 : ForceColor(doc.ColorOf(f)).ToArgb() & 0xffffff; mb.Dim[c] = !cHit[c] || (mForce != -2 && f != mForce); }
            mb.Names = doc != null ? doc.Names["도시"] : aName; mb.Cur = cNone ? -1 : curC; mb.Redo(); MapTip(mb.Hot);
            mload = true;
            try
            {
                mF.Items.Clear(); mF.Items.Add(new Item(-2, "모든 세력")); mF.Enabled = doc != null; int at = 0;
                if (doc != null)
                {
                    List<int> fs = new List<int>(); for (int f = 0; f < Doc.NF; f++) if (doc.ForceUsed(f)) fs.Add(f);
                    fs.Sort(delegate(int a, int b) { int r = doc.Cities(b).Count - doc.Cities(a).Count; return r != 0 ? r : a - b; }); if (doc.Cities(-1).Count > 0) fs.Add(-1); else if (mForce == -1) mForce = -2;
                    foreach (int f in fs) { int r = mF.Items.Add(new Item(f, (f < 0 ? "주인 없음" : doc.ForceName(f)) + "  " + doc.Cities(f).Count + "곳")); if (f == mForce) at = r; }
                }
                mF.SelectedIndex = at;
            }
            finally { mload = false; }
        }

        void MapTip(int c)
        {
            if (doc == null) { mTip.Text = "먼저 위쪽 [파일 열기]로 시나리오나 세이브를 열어 주세요."; return; }
            if (c < 0) { mTip.Text = mb.Map == null ? "게임 폴더에서 지도 그림을 읽지 못해 도시 자리만 보여 줍니다." : "도시를 누르면 오른쪽에 내용이 나옵니다."; return; }
            int f = doc.CityForce(c), o = c * Doc.YR;
            mTip.Text = doc.Names["도시"][c] + " (" + doc.Names["도시종류"][Doc.CityKind.Get(doc.P(0x82), o)] + ")   " + (f < 0 ? "주인 없음" : doc.ForceName(f)) + (doc.CityGov[c] >= 0 ? "   태수 " + doc.Name(doc.CityGov[c]) : "") + "   병력 " + Doc.Troops.Get(doc.P(0x82), o).ToString("N0") + "   무장 " + doc.InCity(c).Count + "명";
        }
    }
}
