// 삼국지12 PK 발탁무장 얼굴 편집기
// 고치는 파일: resfiles_addkao20_pk.bin 의 얼굴 번호 1900~1935 (36칸) 뿐. 파일 크기는 바뀌지 않는다.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FaceTool
{
    public class Arc
    {
        public const string FileName = "resfiles_addkao20_pk.bin";
        public const string BackupExt = ".facebak";
        public const int FirstId = 1900;
        public const int Count = 36;
        // 묶음 순서: 0 얼굴 중간, 1 얼굴 작은 것, 2 전신 큰 그림, 3 전신 작은 그림
        public static readonly int[] Canvas = { 64, 32, 512, 128 };
        public static readonly int[] VisW = { 48, 32, 360, 90 };
        public static readonly int[] VisH = { 60, 32, 512, 128 };

        public string Path;
        public long[][] PixOff = new long[4][];   // [묶음][발탁 칸 0~35] = 픽셀 시작 위치

        static uint U32(byte[] b, int o) { return BitConverter.ToUInt32(b, o); }

        static byte[] ReadAt(FileStream f, long off, int n)
        {
            byte[] b = new byte[n];
            f.Seek(off, SeekOrigin.Begin);
            int got = 0;
            while (got < n)
            {
                int r = f.Read(b, got, n - got);
                if (r <= 0) throw new Exception("파일이 중간에 끝났습니다.");
                got += r;
            }
            return b;
        }

        public static Arc Open(string path)
        {
            Arc a = new Arc();
            a.Path = path;
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] h = ReadAt(f, 0, 16 + 8 * 5);
                if (h[0] != 'L' || h[1] != 'I' || h[2] != 'N' || h[3] != 'K' || U32(h, 4) != 5)
                    throw new Exception("얼굴 묶음 파일 형식이 아닙니다: " + path);
                long[] so = new long[5]; int[] ss = new int[5];
                for (int k = 0; k < 5; k++) { so[k] = U32(h, 16 + 8 * k); ss[k] = (int)U32(h, 20 + 8 * k); }

                byte[] idb = ReadAt(f, so[4], ss[4]);
                int n = (int)U32(idb, 0);
                if (4 + 4 * n > idb.Length) throw new Exception("얼굴 번호표가 이상합니다.");
                int[] posOf = new int[Count];
                for (int i = 0; i < Count; i++) posOf[i] = -1;
                for (int i = 0; i < n; i++)
                {
                    int id = (int)U32(idb, 4 + 4 * i);
                    if (id >= FirstId && id < FirstId + Count) posOf[id - FirstId] = i;
                }
                for (int i = 0; i < Count; i++)
                    if (posOf[i] < 0) throw new Exception("이 파일에는 얼굴 번호 " + (FirstId + i) + " 이 없습니다.");

                for (int k = 0; k < 4; k++)
                {
                    byte[] sh = ReadAt(f, so[k], 0x20);
                    if (sh[0] != 'L' || sh[1] != 'I' || sh[2] != 'N' || sh[3] != 'K' || U32(sh, 4) != (uint)n)
                        throw new Exception("얼굴 묶음 " + k + " 의 머리가 이상합니다.");
                    byte[] tb = ReadAt(f, so[k] + 0x20, 8 * n);
                    int want = Canvas[k] * Canvas[k] * 4 + 0x2c;
                    a.PixOff[k] = new long[Count];
                    for (int i = 0; i < Count; i++)
                    {
                        long io = U32(tb, 8 * posOf[i]); int isz = (int)U32(tb, 8 * posOf[i] + 4);
                        if (isz != want) throw new Exception("얼굴 " + (FirstId + i) + " 의 그림 크기가 예상과 다릅니다.");
                        byte[] g = ReadAt(f, so[k] + io, 4);
                        if (g[0] != 'G' || g[1] != 'T' || g[2] != '1' || g[3] != 'G')
                            throw new Exception("얼굴 " + (FirstId + i) + " 의 그림 형식이 예상과 다릅니다.");
                        a.PixOff[k][i] = so[k] + io + 0x2c;
                    }
                }
            }
            return a;
        }

        public byte[] ReadRaw(int k, int slot)
        {
            using (FileStream f = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                return ReadAt(f, PixOff[k][slot], Canvas[k] * Canvas[k] * 4);
        }

        public static Bitmap FromRaw(byte[] raw, int k)
        {
            int c = Canvas[k];
            Bitmap bmp = new Bitmap(c, c, PixelFormat.Format32bppArgb);
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, c, c), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(raw, 0, d.Scan0, c * c * 4);
            bmp.UnlockBits(d);
            return bmp;
        }

        public static byte[] ToRaw(Bitmap bmp, int k)
        {
            int c = Canvas[k];
            byte[] raw = new byte[c * c * 4];
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, c, c), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, raw, 0, raw.Length);
            bmp.UnlockBits(d);
            return raw;
        }

        // 보이는 부분만 잘라낸 그림
        public Bitmap Get(int k, int slot)
        {
            using (Bitmap full = FromRaw(ReadRaw(k, slot), k))
                return full.Clone(new Rectangle(0, 0, VisW[k], VisH[k]), PixelFormat.Format32bppArgb);
        }

        public string BackupPath { get { return Path + BackupExt; } }

        public void EnsureBackup()
        {
            if (!File.Exists(BackupPath)) File.Copy(Path, BackupPath, false);
        }

        public void Put(int slot, byte[][] raws)
        {
            EnsureBackup();
            using (FileStream f = new FileStream(Path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                for (int k = 0; k < 4; k++)
                {
                    if (raws[k].Length != Canvas[k] * Canvas[k] * 4) throw new Exception("그림 크기 오류");
                    f.Seek(PixOff[k][slot], SeekOrigin.Begin);
                    f.Write(raws[k], 0, raws[k].Length);
                }
                f.Flush();
            }
        }

        public bool HasBackup { get { return File.Exists(BackupPath); } }

        public void Restore(int[] slots)
        {
            if (!HasBackup) throw new Exception("백업이 없습니다(아직 고친 적이 없습니다).");
            Arc b = Open(BackupPath);
            foreach (int s in slots)
            {
                byte[][] raws = new byte[4][];
                for (int k = 0; k < 4; k++) raws[k] = b.ReadRaw(k, s);
                Put(s, raws);
            }
        }

        public bool SameAsBackup(int slot)
        {
            if (!HasBackup) return true;
            Arc b = Open(BackupPath);
            for (int k = 0; k < 4; k++)
            {
                byte[] x = ReadRaw(k, slot), y = b.ReadRaw(k, slot);
                for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
            }
            return true;
        }

        // ---- 칸 설명 ----
        public static bool IsFemale(int slot) { return slot % 18 >= 11; }
        public static string Group(int slot) { return slot < 18 ? "앞 묶음" : "뒤 묶음"; }
        public static string Age(int slot)
        {
            int j = slot % 18;
            if (j >= 8 && j <= 10) return "30~34세";
            if (j >= 15) return "23~27세";
            return "18~22세";
        }
        public static string Label(int slot) { return (IsFemale(slot) ? "여 " : "남 ") + Age(slot); }

        // ---- 그림 만들기 ----
        static readonly Color Back = Color.FromArgb(255, 40, 40, 48);

        public static RectangleF DefaultBody(Size src)
        {
            float ar = 360f / 512f;
            float w = src.Width, h = w / ar;
            if (h > src.Height) { h = src.Height; w = h * ar; }
            return new RectangleF((src.Width - w) / 2f, 0, w, h);
        }

        public static RectangleF DefaultFace(Size src)
        {
            RectangleF b = DefaultBody(src);
            float w = b.Width * 0.45f, h = w * 1.25f;
            if (h > src.Height) { h = src.Height; w = h / 1.25f; }
            return new RectangleF(b.X + (b.Width - w) / 2f, b.Y + b.Height * 0.03f, w, h);
        }

        static void Draw(Graphics g, Image src, Rectangle dst, RectangleF from)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.SmoothingMode = SmoothingMode.HighQuality;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.SetClip(dst);
                g.DrawImage(src, dst, from.X, from.Y, from.Width, from.Height, GraphicsUnit.Pixel, ia);
                g.ResetClip();
            }
        }

        // 원본 그림과 두 범위(전신, 얼굴)로 4종 크기를 만든다. 돌려주는 그림은 저장 크기 그대로.
        public static Bitmap[] Compose(Image src, RectangleF body, RectangleF face, bool fade)
        {
            Bitmap[] r = new Bitmap[4];
            // 전신 큰 그림: 투명도 유지
            r[2] = new Bitmap(512, 512, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(r[2]))
            {
                g.Clear(Color.Transparent);
                Draw(g, src, new Rectangle(0, 0, 360, 512), body);
            }
            if (fade) FadeBottom(r[2]);
            // 전신 작은 그림
            r[3] = new Bitmap(128, 128, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(r[3]))
            {
                g.Clear(Color.Transparent);
                using (SolidBrush b = new SolidBrush(Back)) g.FillRectangle(b, 0, 0, 90, 128);
                Draw(g, src, new Rectangle(0, 0, 90, 128), body);
            }
            // 얼굴 중간
            r[0] = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(r[0]))
            {
                g.Clear(Color.Transparent);
                using (SolidBrush b = new SolidBrush(Back)) g.FillRectangle(b, 0, 0, 48, 60);
                Draw(g, src, new Rectangle(0, 0, 48, 60), face);
            }
            // 얼굴 작은 것: 얼굴 범위 안의 정사각형
            float side = face.Width * 0.82f;
            RectangleF sq = new RectangleF(face.X + (face.Width - side) / 2f, face.Y + face.Height * 0.06f, side, side);
            r[1] = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(r[1]))
            {
                g.Clear(Back);
                Draw(g, src, new Rectangle(0, 0, 32, 32), sq);
            }
            return r;
        }

        static void FadeBottom(Bitmap big)
        {
            byte[] raw = ToRaw(big, 2);
            const int rows = 40;
            for (int y = 512 - rows; y < 512; y++)
            {
                int f = (511 - y) * 255 / rows;
                for (int x = 0; x < 360; x++)
                {
                    int o = (y * 512 + x) * 4 + 3;
                    raw[o] = (byte)(raw[o] * f / 255);
                }
            }
            BitmapData d = big.LockBits(new Rectangle(0, 0, 512, 512), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(raw, 0, d.Scan0, raw.Length);
            big.UnlockBits(d);
        }

        public void PutBitmaps(int slot, Bitmap[] four)
        {
            byte[][] raws = new byte[4][];
            for (int k = 0; k < 4; k++) raws[k] = ToRaw(four[k], k);
            Put(slot, raws);
        }

        public static Image LoadImage(string file)
        {
            // 파일을 잡고 있지 않도록 메모리로 읽는다
            byte[] b = File.ReadAllBytes(file);
            using (MemoryStream ms = new MemoryStream(b))
            using (Image im = Image.FromStream(ms))
            {
                Bitmap copy = new Bitmap(im.Width, im.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(copy)) g.DrawImage(im, 0, 0, im.Width, im.Height);
                return copy;
            }
        }

        // 기본 범위로 바로 넣기(시험용)
        public void ImportDefault(int slot, string file, bool fade)
        {
            using (Image im = LoadImage(file))
            {
                Bitmap[] four = Compose(im, DefaultBody(im.Size), DefaultFace(im.Size), fade);
                PutBitmaps(slot, four);
                foreach (Bitmap b in four) b.Dispose();
            }
        }

        public void Export(int slot, string file)
        {
            using (Bitmap b = Get(2, slot)) b.Save(file, ImageFormat.Png);
        }
    }

    class BufPanel : Panel
    {
        public BufPanel() { DoubleBuffered = true; ResizeRedraw = true; }
    }

    // ---- 범위 고르는 창 ----
    public class CropForm : Form
    {
        Image src;
        public RectangleF Body, Face;
        public bool Fade;
        BufPanel view, prev;
        RadioButton rbBody, rbFace;
        CheckBox cbFade;
        TrackBar size;
        bool dragging; PointF dragStart; RectangleF dragRect;
        bool settingBar;
        Bitmap[] four;

        public CropForm(Image image, string title)
        {
            src = image;
            Body = Arc.DefaultBody(src.Size);
            Face = Arc.DefaultFace(src.Size);
            Text = title;
            Font = new Font("맑은 고딕", 9f);
            ClientSize = new Size(1010, 700);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            view = new BufPanel();
            view.SetBounds(10, 10, 600, 680);
            view.BackColor = Color.FromArgb(30, 30, 30);
            view.Paint += ViewPaint;
            view.MouseDown += ViewDown; view.MouseMove += ViewMove; view.MouseUp += ViewUp;
            view.MouseWheel += ViewWheel;
            view.MouseEnter += delegate { view.Focus(); };
            Controls.Add(view);

            Label help = new Label();
            help.SetBounds(622, 10, 380, 60);
            help.Text = "노란 틀 = 전신 그림에 쓸 범위\n하늘색 틀 = 얼굴 그림에 쓸 범위\n틀을 고른 뒤 끌어서 옮기고, 휠·막대로 크기를 바꿉니다.";
            Controls.Add(help);

            rbBody = new RadioButton(); rbBody.Text = "전신 틀 (노랑)"; rbBody.SetBounds(622, 76, 140, 24);
            rbFace = new RadioButton(); rbFace.Text = "얼굴 틀 (하늘색)"; rbFace.SetBounds(770, 76, 150, 24); rbFace.Checked = true;
            rbBody.CheckedChanged += delegate { SyncBar(); view.Invalidate(); };
            Controls.Add(rbBody); Controls.Add(rbFace);

            Label sl = new Label(); sl.Text = "틀 크기"; sl.SetBounds(622, 108, 60, 22); Controls.Add(sl);
            size = new TrackBar();
            size.SetBounds(680, 102, 320, 40);
            size.Minimum = 5; size.Maximum = 100; size.TickFrequency = 5;
            size.ValueChanged += delegate { if (!settingBar) { SetSize(size.Value / 100f); } };
            Controls.Add(size);

            cbFade = new CheckBox(); cbFade.Text = "전신 그림 아래쪽을 흐리게 (원본 얼굴처럼)"; cbFade.SetBounds(622, 146, 360, 24);
            cbFade.CheckedChanged += delegate { Fade = cbFade.Checked; Rebuild(); };
            Controls.Add(cbFade);

            Label pl = new Label(); pl.Text = "게임에 들어갈 모습"; pl.SetBounds(622, 178, 200, 20); Controls.Add(pl);
            prev = new BufPanel();
            prev.SetBounds(622, 200, 380, 440);
            prev.BackColor = Color.FromArgb(60, 60, 70);
            prev.Paint += PrevPaint;
            Controls.Add(prev);

            Button ok = new Button(); ok.Text = "이대로 넣기"; ok.SetBounds(722, 652, 130, 36); ok.DialogResult = DialogResult.OK;
            Button cancel = new Button(); cancel.Text = "취소"; cancel.SetBounds(862, 652, 130, 36); cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;

            SyncBar();
            Rebuild();
        }

        public Bitmap[] Result { get { return four; } }

        bool BodyActive { get { return rbBody.Checked; } }
        float Aspect { get { return BodyActive ? 360f / 512f : 0.8f; } }
        RectangleF Active { get { return BodyActive ? Body : Face; } set { if (BodyActive) Body = value; else Face = value; } }

        float MaxW
        {
            get
            {
                float w = src.Width, h = w / Aspect;
                if (h > src.Height) { h = src.Height; w = h * Aspect; }
                return w;
            }
        }

        void SyncBar()
        {
            settingBar = true;
            int v = (int)Math.Round(Active.Width / MaxW * 100f);
            size.Value = Math.Max(size.Minimum, Math.Min(size.Maximum, v));
            settingBar = false;
        }

        RectangleF Clamp(RectangleF r)
        {
            if (r.Width > src.Width) { r.Width = src.Width; r.Height = r.Width / Aspect; }
            if (r.Height > src.Height) { r.Height = src.Height; r.Width = r.Height * Aspect; }
            if (r.X < 0) r.X = 0;
            if (r.Y < 0) r.Y = 0;
            if (r.Right > src.Width) r.X = src.Width - r.Width;
            if (r.Bottom > src.Height) r.Y = src.Height - r.Height;
            return r;
        }

        void SetSize(float frac)
        {
            RectangleF r = Active;
            float w = Math.Max(8f, MaxW * frac), h = w / Aspect;
            float cx = r.X + r.Width / 2f, top = r.Y;
            RectangleF n = BodyActive
                ? new RectangleF(cx - w / 2f, r.Y + r.Height / 2f - h / 2f, w, h)
                : new RectangleF(cx - w / 2f, top, w, h);
            Active = Clamp(n);
            Rebuild();
        }

        // 화면 ↔ 그림 좌표
        float ViewScale { get { return Math.Min(view.Width / (float)src.Width, view.Height / (float)src.Height); } }
        PointF Origin { get { float s = ViewScale; return new PointF((view.Width - src.Width * s) / 2f, (view.Height - src.Height * s) / 2f); } }
        RectangleF ToView(RectangleF r) { float s = ViewScale; PointF o = Origin; return new RectangleF(o.X + r.X * s, o.Y + r.Y * s, r.Width * s, r.Height * s); }

        void ViewPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(src, ToView(new RectangleF(0, 0, src.Width, src.Height)));
            RectangleF b = ToView(Body), f = ToView(Face);
            using (Pen p = new Pen(Color.Yellow, BodyActive ? 3f : 1.5f)) g.DrawRectangle(p, b.X, b.Y, b.Width, b.Height);
            using (Pen p = new Pen(Color.Cyan, BodyActive ? 1.5f : 3f)) g.DrawRectangle(p, f.X, f.Y, f.Width, f.Height);
        }

        void ViewDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            dragging = true; dragStart = e.Location; dragRect = Active;
        }

        void ViewMove(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            float s = ViewScale;
            RectangleF r = dragRect;
            r.X += (e.X - dragStart.X) / s; r.Y += (e.Y - dragStart.Y) / s;
            Active = Clamp(r);
            view.Invalidate();
        }

        void ViewUp(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            dragging = false;
            Rebuild();
        }

        void ViewWheel(object sender, MouseEventArgs e)
        {
            int v = size.Value + (e.Delta > 0 ? 2 : -2);
            size.Value = Math.Max(size.Minimum, Math.Min(size.Maximum, v));
        }

        void Rebuild()
        {
            if (four != null) foreach (Bitmap b in four) b.Dispose();
            four = Arc.Compose(src, Body, Face, Fade);
            SyncBar();
            view.Invalidate();
            if (prev != null) prev.Invalidate();
        }

        void PrevPaint(object sender, PaintEventArgs e)
        {
            if (four == null) return;
            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(four[2], new Rectangle(10, 10, 295, 420), new Rectangle(0, 0, 360, 512), GraphicsUnit.Pixel);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(four[0], new Rectangle(315, 10, 48, 60), new Rectangle(0, 0, 48, 60), GraphicsUnit.Pixel);
            g.DrawImage(four[1], new Rectangle(315, 80, 32, 32), new Rectangle(0, 0, 32, 32), GraphicsUnit.Pixel);
            g.DrawImage(four[3], new Rectangle(315, 122, 45, 64), new Rectangle(0, 0, 90, 128), GraphicsUnit.Pixel);
        }
    }

    // ---- 메인 창 ----
    public class MainForm : Form
    {
        Arc arc;
        Bitmap[] thumbs = new Bitmap[Arc.Count];
        bool[] changed = new bool[Arc.Count];
        int sel = 0;
        BufPanel grid, detail;
        Label info, status;
        Button bPut, bGet, bUndo, bUndoAll;

        const int CellW = 98, CellH = 166, Cols = 9, HeadH = 26;

        public MainForm(string file)
        {
            arc = Arc.Open(file);
            Text = "삼국지12 PK 발탁무장 얼굴 편집기";
            Font = new Font("맑은 고딕", 9f);
            ClientSize = new Size(10 + Cols * CellW + 10 + 300 + 10, 10 + 2 * (HeadH + 2 * CellH) + 34);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            grid = new BufPanel();
            grid.SetBounds(10, 10, Cols * CellW, 2 * (HeadH + 2 * CellH));
            grid.BackColor = Color.FromArgb(34, 34, 40);
            grid.Paint += GridPaint;
            grid.MouseDown += GridDown;
            grid.MouseDoubleClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) DoPut(); };
            Controls.Add(grid);

            int rx = 10 + Cols * CellW + 10;
            detail = new BufPanel();
            detail.SetBounds(rx, 10, 300, 412);
            detail.BackColor = Color.FromArgb(60, 60, 70);
            detail.Paint += DetailPaint;
            Controls.Add(detail);

            info = new Label();
            info.SetBounds(rx, 428, 300, 64);
            Controls.Add(info);

            bPut = MakeButton("그림 넣기…", rx, 496, DoPut);
            bGet = MakeButton("PNG로 꺼내기…", rx, 538, DoGet);
            bUndo = MakeButton("이 칸 되돌리기", rx, 580, DoUndo);
            bUndoAll = MakeButton("36칸 전부 되돌리기", rx, 622, DoUndoAll);

            status = new Label();
            status.SetBounds(10, grid.Bottom + 8, ClientSize.Width - 20, 20);
            status.AutoEllipsis = true;
            Controls.Add(status);

            AllowDrop = true;
            DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] fs = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (fs != null && fs.Length > 0) PutFile(fs[0]);
            };

            LoadAll();
        }

        Button MakeButton(string text, int x, int y, Action act)
        {
            Button b = new Button();
            b.Text = text; b.SetBounds(x, y, 300, 36);
            b.Click += delegate { act(); };
            Controls.Add(b);
            return b;
        }

        void LoadAll()
        {
            for (int i = 0; i < Arc.Count; i++) LoadOne(i);
            UpdateInfo();
        }

        void LoadOne(int i)
        {
            if (thumbs[i] != null) thumbs[i].Dispose();
            thumbs[i] = arc.Get(3, i);
            changed[i] = !arc.SameAsBackup(i);
        }

        Rectangle CellRect(int i)
        {
            int g = i / 18, j = i % 18;
            return new Rectangle((j % Cols) * CellW, g * (HeadH + 2 * CellH) + HeadH + (j / Cols) * CellH, CellW, CellH);
        }

        void GridPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (Font bold = new Font(Font, FontStyle.Bold))
            using (Font small = new Font("맑은 고딕", 8f))
            {
                for (int grp = 0; grp < 2; grp++)
                {
                    int y = grp * (HeadH + 2 * CellH);
                    using (SolidBrush hb = new SolidBrush(Color.FromArgb(70, 70, 90))) g.FillRectangle(hb, 0, y, grid.Width, HeadH - 2);
                    string t = grp == 0
                        ? "앞 묶음  1900~1917   (발탁 종류 첫째·둘째, 그리고 다섯째)"
                        : "뒤 묶음  1918~1935   (발탁 종류 셋째·넷째, 그리고 다섯째)";
                    g.DrawString(t, bold, Brushes.White, 6, y + 4);
                }
                for (int i = 0; i < Arc.Count; i++)
                {
                    Rectangle c = CellRect(i);
                    if (i == sel) using (SolidBrush sb = new SolidBrush(Color.FromArgb(200, 150, 40))) g.FillRectangle(sb, c);
                    if (thumbs[i] != null) g.DrawImage(thumbs[i], c.X + 4, c.Y + 4, 90, 128);
                    Brush tb = Arc.IsFemale(i) ? Brushes.LightPink : Brushes.LightSkyBlue;
                    g.DrawString((Arc.FirstId + i).ToString() + (changed[i] ? " *" : ""), bold, Brushes.White, c.X + 3, c.Y + 132);
                    g.DrawString(Arc.Label(i), small, tb, c.X + 3, c.Y + 148);
                }
            }
        }

        void GridDown(object sender, MouseEventArgs e)
        {
            for (int i = 0; i < Arc.Count; i++)
                if (CellRect(i).Contains(e.Location)) { sel = i; UpdateInfo(); return; }
        }

        void UpdateInfo()
        {
            info.Text = "얼굴 번호 " + (Arc.FirstId + sel) + "   " + Arc.Group(sel) + "\n"
                + "성별 " + (Arc.IsFemale(sel) ? "여" : "남") + " · 나이 " + Arc.Age(sel) + "\n"
                + (changed[sel] ? "처음 상태에서 바뀐 칸입니다 (*)" : "처음 상태 그대로입니다");
            status.Text = arc.Path + (arc.HasBackup ? "   (백업 있음)" : "   (아직 고친 적 없음)");
            bUndo.Enabled = changed[sel];
            bool any = false; foreach (bool c in changed) any |= c;
            bUndoAll.Enabled = any;
            grid.Invalidate(); detail.Invalidate();
        }

        void DetailPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            try
            {
                using (Bitmap big = arc.Get(2, sel))
                using (Bitmap fm = arc.Get(0, sel))
                using (Bitmap fs = arc.Get(1, sel))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(big, new Rectangle(6, 6, 232, 330));
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.DrawImage(fm, new Rectangle(246, 6, 48, 60));
                    g.DrawImage(fs, new Rectangle(246, 74, 32, 32));
                }
            }
            catch (Exception ex) { g.DrawString(ex.Message, Font, Brushes.White, 6, 6); }
            g.DrawString("그림을 이 창에 끌어다 놓아도 됩니다.", Font, Brushes.Gainsboro, 6, 344);
            g.DrawString("칸을 두 번 누르면 그림 넣기가 열립니다.", Font, Brushes.Gainsboro, 6, 364);
            g.DrawString("남자 칸에 여자 그림을 넣어도 성별은 남자입니다.", Font, Brushes.Gainsboro, 6, 384);
        }

        bool Guard(Action act)
        {
            try { act(); return true; }
            catch (IOException ex)
            {
                MessageBox.Show(this, "파일을 쓸 수 없습니다. 게임이 켜져 있으면 끄고 다시 해 주세요.\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(this, "파일을 쓸 권한이 없습니다. 게임 폴더가 읽기 전용인지 확인해 주세요.\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return false;
        }

        void DoPut()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "얼굴 " + (Arc.FirstId + sel) + " 에 넣을 그림";
                d.Filter = "그림 파일|*.png;*.jpg;*.jpeg;*.bmp;*.gif|모든 파일|*.*";
                if (d.ShowDialog(this) == DialogResult.OK) PutFile(d.FileName);
            }
        }

        void PutFile(string file)
        {
            Image im = null;
            if (!Guard(delegate { im = Arc.LoadImage(file); })) return;
            using (im)
            using (CropForm c = new CropForm(im, "얼굴 " + (Arc.FirstId + sel) + " (" + Arc.Group(sel) + " · " + Arc.Label(sel) + ") 에 넣기"))
            {
                if (c.ShowDialog(this) != DialogResult.OK) return;
                bool first = !arc.HasBackup;
                if (first) status.Text = "처음이라 원래 파일을 백업하는 중입니다 (약 200MB)…";
                Application.DoEvents();
                if (Guard(delegate { arc.PutBitmaps(sel, c.Result); }))
                {
                    LoadOne(sel);
                    UpdateInfo();
                }
            }
        }

        void DoGet()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = "얼굴 " + (Arc.FirstId + sel) + " 을 PNG로 저장";
                d.Filter = "PNG 그림|*.png";
                d.FileName = "발탁얼굴_" + (Arc.FirstId + sel) + ".png";
                if (d.ShowDialog(this) == DialogResult.OK) Guard(delegate { arc.Export(sel, d.FileName); });
            }
        }

        void DoUndo()
        {
            if (MessageBox.Show(this, "얼굴 " + (Arc.FirstId + sel) + " 을 처음 고치기 전 그림으로 되돌릴까요?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (Guard(delegate { arc.Restore(new int[] { sel }); })) { LoadOne(sel); UpdateInfo(); }
        }

        void DoUndoAll()
        {
            if (MessageBox.Show(this, "발탁 얼굴 36칸을 모두 처음 고치기 전 그림으로 되돌릴까요?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            int[] all = new int[Arc.Count];
            for (int i = 0; i < all.Length; i++) all[i] = i;
            if (Guard(delegate { arc.Restore(all); })) LoadAll();
        }

        // 화면 찍기(시험용)
        public static void Shot(string file, string outPng, string cropSrc)
        {
            Application.EnableVisualStyles();
            using (MainForm f = new MainForm(file))
            {
                f.Show(); Application.DoEvents();
                using (Bitmap b = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
                    b.Save(outPng, ImageFormat.Png);
                }
                if (!string.IsNullOrEmpty(cropSrc))
                {
                    using (Image im = Arc.LoadImage(cropSrc))
                    using (CropForm c = new CropForm(im, "시험"))
                    {
                        c.StartPosition = FormStartPosition.Manual; c.Location = new Point(0, 0);
                        c.Show(); Application.DoEvents();
                        using (Bitmap b = new Bitmap(c.Width, c.Height))
                        {
                            c.DrawToBitmap(b, new Rectangle(0, 0, c.Width, c.Height));
                            b.Save(outPng + ".crop.png", ImageFormat.Png);
                        }
                    }
                }
            }
        }

        public static void Run(string file)
        {
            Application.EnableVisualStyles();
            MainForm f;
            try { f = new MainForm(file); }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "발탁무장 얼굴 편집기", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Application.Run(f);
        }
    }
}
