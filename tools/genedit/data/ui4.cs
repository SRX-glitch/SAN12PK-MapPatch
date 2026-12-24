// 삼국지12 PK 편집기 — 도시 그림 화면
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GenEdit
{
    // 시설 칸 수를 맞춰야 하는 파일 하나
    public class FitFile { public Doc D; public string Head, Text, Block; public bool Over; public override string ToString() { return Text; } }

    // 바꾸기 전 확인
    public class ArtDialog : Form
    {
        CheckedListBox lb = new CheckedListBox(); public List<FitFile> Files = new List<FitFile>(), Skipped = new List<FitFile>();
        public ArtDialog(string exe, List<string> lines, List<FitFile> fits, string warn) : this(exe, lines, fits, warn, null, null) { }
        public ArtDialog(string exe, List<string> lines, List<FitFile> fits, string warn, string head, string sub)
        {
            U.Dialog(this, "바꾸기 전 확인", 760, 600);
            Controls.Add(new Label { Text = head != null ? head : lines.Count == 0 ? "실행 파일은 그대로 두고 시설 칸 수만 맞춥니다." : "실행 파일 " + exe + " 에서 바뀌는 그림", Left = 12, Top = 12, Width = 736, Height = 22 });
            TextBox t = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Left = 12, Top = 36, Width = 736, Height = 130, BackColor = Color.White, Text = string.Join("\r\n", lines.ToArray()), TabStop = false }; Controls.Add(t);
            Controls.Add(new Label { Text = sub != null ? sub : fits.Count == 0 ? "시설 칸 수를 맞출 파일은 없습니다." : "시설 칸 수도 함께 맞출 파일입니다. 체크한 것만 고칩니다. 체크를 빼면 그 시나리오나 세이브에서는 시설이 겹치거나 빈터가 남을 수 있습니다.", Left = 12, Top = 176, Width = 736, Height = 36 });
            lb.SetBounds(12, 214, 736, 270); lb.IntegralHeight = false; lb.CheckOnClick = true; lb.HorizontalScrollbar = true; Controls.Add(lb);
            if (sub != null) { lb.Visible = false; t.Height = 400; Controls[2].Top = 446; }
            foreach (FitFile f in fits) lb.Items.Add(f, f.Block == null);
            lb.ItemCheck += delegate(object s, ItemCheckEventArgs e) { if (((FitFile)lb.Items[e.Index]).Block != null) e.NewValue = CheckState.Unchecked; };
            Controls.Add(new Label { Text = warn, Left = 12, Top = 492, Width = 736, Height = 58, ForeColor = Color.Firebrick });
            Button ok = U.Btn("바꾸기", 560, 558, 90, 32), ca = U.Btn("취소", 658, 558, 90, 32); ca.DialogResult = DialogResult.Cancel; CancelButton = ca; Controls.Add(ok); Controls.Add(ca);
            ok.Click += delegate
            {
                for (int i = 0; i < lb.Items.Count; i++) (lb.GetItemChecked(i) ? Files : Skipped).Add((FitFile)lb.Items[i]);
                if (lines.Count == 0 && Files.Count == 0) { MessageBox.Show(this, "고칠 파일을 체크해 주세요.", Text); Skipped.Clear(); return; }
                DialogResult = DialogResult.OK;
            };
        }
    }

    public partial class Shell
    {
        ComboBox aExe = new ComboBox(), aScope = new ComboBox(); DataGridView ga = new DataGridView(); Panel pa = new Panel(); Panel pArt = new Panel(); Label aNote = new Label(); Button aGo, aOne, aAll, aFit;
        List<CityArt> arts; int[] plan = new int[40]; bool aload, anyArt; Button[] aPic = new Button[CityArt.Pics]; string[] aName;

        CityArt Art { get { return aExe.SelectedIndex >= 0 && arts != null ? arts[aExe.SelectedIndex] : null; } }
        // 지금 연 파일에서만 바꾸는 중인지. plan 은 그림 번호이고, 이때 -1 은 «공통 그림을 따른다»
        bool Mine { get { return aScope.SelectedIndex == 0; } }
        int NowPic(int c) { return Mine && doc != null ? doc.PicOf(c, Art.Now) : Art.Now[c]; }
        int PlanPic(int c) { return plan[c] >= 0 ? plan[c] : Art.Now[c]; }
        bool Diff1(int c) { return Mine ? doc != null && plan[c] != doc.ArtOf(c) : plan[c] != Art.Now[c]; }
        bool NeedHook { get { return Mine && doc != null && doc.HasArt && Art != null && Art.CanHook && !Art.Hooked; } }
        void PlanReset() { if (Art == null) return; for (int c = 0; c < 40; c++) plan[c] = Mine ? (doc == null ? -1 : doc.ArtOf(c)) : Art.Now[c]; }
        void PlanSet(int c, int n) { plan[c] = Mine && n == Art.Now[c] ? -1 : n; }
        string PicName(int n)
        {
            List<string> l = new List<string>(); for (int c = 0; c < 40; c++) if (CityArt.Orig[c] == n) l.Add(aName[c]);
            return n + "번 (" + string.Join("·", l.ToArray()) + ")";
        }

        void BuildArt()
        {
            TabPage tp = tabs.TabPages[TCity]; Panel t = pArt; t.SetBounds(566, 40, tp.ClientSize.Width - 572, tp.ClientSize.Height - 46); t.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right; t.Visible = false; tp.Controls.Add(t); int h = t.Height;
            t.Controls.Add(U.Lab("실행 파일", 0, 2, 62)); aExe.SetBounds(64, 2, 220, 24); aExe.DropDownStyle = ComboBoxStyle.DropDownList; t.Controls.Add(aExe);
            t.Controls.Add(U.Lab("바꿀 범위", 300, 2, 62)); aScope.SetBounds(364, 2, 430, 24); aScope.DropDownStyle = ComboBoxStyle.DropDownList; t.Controls.Add(aScope);
            aGo = U.Btn("그림 바꾸기 적용…", 0, 34, 170, 30); aOne = U.Btn("이 도시만 원래 그림", 180, 34, 150, 30); aAll = U.Btn("모든 도시 원래 그림", 336, 34, 150, 30); aFit = U.Btn("시설 칸 수만 점검…", 644, 34, 150, 30); t.Controls.AddRange(new Control[] { aGo, aOne, aAll, aFit });
            Style(ga, new string[] { "번호", "도시", "지금 그림", "칸", "바꿀 그림", "칸" }, new int[] { 42, 58, 178, 36, 178, 36 });
            foreach (DataGridViewColumn c in ga.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            ga.SetBounds(6, 74, 548, tp.ClientSize.Height - 80); ga.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom; ga.Visible = false; tp.Controls.Add(ga);
            aNote.SetBounds(0, 70, t.Width - 4, 52); aNote.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right; t.Controls.Add(aNote);
            pa.SetBounds(0, 124, t.Width, h - 124); pa.AutoScroll = true; pa.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right; t.Controls.Add(pa);
            for (int n = 0; n < CityArt.Pics; n++)
            {
                int nn = n; Button b = new Button { Left = 2 + (n % 5) * 158, Top = 2 + n / 5 * 146, Width = 156, Height = 144, FlatStyle = FlatStyle.Flat, BackColor = Color.White, Font = new Font("맑은 고딕", 8.25f), ImageAlign = ContentAlignment.TopCenter, TextAlign = ContentAlignment.BottomCenter };
                b.Click += delegate { if (curC < 0 || Art == null || (Mine && doc == null)) return; PlanSet(curC, nn); ArtRow(curC); ArtShow(); }; pa.Controls.Add(b); aPic[n] = b;
            }
            ga.CurrentCellChanged += delegate { if (!aload && ga.CurrentCell != null) PickCity(ga.CurrentCell.RowIndex); };
            aExe.SelectedIndexChanged += delegate { if (aload || Art == null) return; PlanReset(); ArtFill(); };
            aScope.SelectedIndexChanged += delegate { if (aload || Art == null) return; PlanReset(); ArtFill(); };
            aOne.Click += delegate { if (curC < 0 || Art == null) return; plan[curC] = Mine ? -1 : CityArt.Orig[curC]; ArtRow(curC); ArtShow(); };
            aAll.Click += delegate { if (Art == null) return; for (int c = 0; c < 40; c++) plan[c] = Mine ? -1 : CityArt.Orig[c]; ArtFill(); };
            aGo.Click += delegate { ArtApply(true); }; aFit.Click += delegate { ArtApply(false); };
        }

        // 처음 이 화면을 열 때 실행 파일과 그림을 읽는다
        public void ArtOpen()
        {
            if (arts != null) { ArtDoc(); return; } Cursor = Cursors.WaitCursor;
            try
            {
                aName = baseData != null ? baseData.Names["도시"] : doc != null ? doc.Names["도시"] : null; if (aName == null || aName.Length < 40) aName = "양평 북평 계 남피 업 진양 평원 북해 하비 소패 복양 진류 허창 여남 낙양 장안 천수 서량 수춘 여강 건업 오 회계 시상 완 신야 양양 강하 상용 강릉 장사 무릉 계양 영릉 영안 한중 자동 강주 성도 운남".Split(' ');
                arts = CityArt.Find(game); int[][] th = null; try { if (game != null) th = CityArt.Thumbs(game, 15); } catch (IOException) { }
                for (int n = 0; n < CityArt.Pics; n++)
                {
                    if (th != null && th[n] != null) { Bitmap b = new Bitmap(128, 96, PixelFormat.Format32bppArgb); BitmapData d = b.LockBits(new Rectangle(0, 0, 128, 96), ImageLockMode.WriteOnly, b.PixelFormat); Marshal.Copy(th[n], 0, d.Scan0, th[n].Length); b.UnlockBits(d); aPic[n].Image = b; }
                }
                aload = true; foreach (CityArt a in arts) aExe.Items.Add(a.FileName + (a.Steam ? "  (스팀판, 확인 안 됨)" : "")); if (arts.Count > 0) aExe.SelectedIndex = 0; aload = false;
                ArtDoc();
            }
            finally { Cursor = Cursors.Default; aload = false; }
        }

        // 열어 둔 파일이 바뀌면 범위 이름과 표를 새로 쓴다
        Doc artDoc;
        void ArtDoc()
        {
            if (arts == null) return; bool first = aScope.Items.Count == 0, same = !first && ReferenceEquals(artDoc, doc); int k = aScope.SelectedIndex; aload = true;
            string mine = doc == null ? "지금 연 파일만 (열어 둔 파일이 없습니다)" : "이 " + (doc.IsSave ? "세이브" : "시나리오") + "만: " + Path.GetFileName(doc.Path) + " 「" + doc.Title + "」";
            if (first) { aScope.Items.Add(mine); aScope.Items.Add("모든 시나리오와 세이브 (공통 그림)"); k = doc != null && Art != null && Art.CanHook ? 0 : 1; } else if (!same) aScope.Items[0] = mine;
            aScope.SelectedIndex = k; aload = false; artDoc = doc;
            if (first || (!same && Mine)) PlanReset(); ArtFill();
        }

        void ArtFill()
        {
            aload = true;
            try
            {
                if (ga.RowCount != 40) { ga.RowCount = 0; ga.Rows.Add(40); }
                for (int c = 0; c < 40; c++) ArtRow(c);
                if (curC < 0) curC = 0;
            }
            finally { aload = false; }
            CityFind(cNone ? -1 : curC);
        }
        void ArtRow(int c)
        {
            CityArt a = Art; int now = a == null ? CityArt.Orig[c] : NowPic(c), to = a == null ? now : PlanPic(c); bool d = a != null && Diff1(c), own = a != null && Mine && doc != null && doc.ArtOf(c) >= 0;
            object[] v = { c, aName[c], PicName(now), CityArt.Slots[now], d ? PicName(to) : "", d ? (object)CityArt.Slots[to] : "" };
            for (int k = 0; k < v.Length; k++) ga.Rows[c].Cells[k].Value = v[k];
            Color f = d ? Color.Firebrick : own || (!(a != null && Mine) && now != CityArt.Orig[c]) ? Color.RoyalBlue : Color.Black; ga.Rows[c].DefaultCellStyle.ForeColor = f;
        }
        int ArtChanges() { int n = 0; if (Art != null) for (int c = 0; c < 40; c++) if (Diff1(c)) n++; return n; }

        void ArtShow()
        {
            CityArt a = Art; int n = ArtChanges(); tArt.Text = n > 0 ? "도시 그림 (적용 전 " + n + ")" : "도시 그림"; bool can = a != null && (!Mine || (doc != null && a.CanHook));
            aGo.Enabled = can && (n > 0 || NeedHook); aAll.Enabled = can; aOne.Enabled = pa.Enabled = can && !cNone; aFit.Enabled = a != null && !Mine;
            aGo.Text = n == 0 && NeedHook ? "그림 기능 다시 넣기…" : "그림 바꾸기 적용" + (n > 0 ? " (" + n + ")" : "") + "…";
            aOne.Text = Mine ? "이 도시만 공통 그림" : "이 도시만 원래 그림"; aAll.Text = Mine ? "모든 도시 공통 그림" : "모든 도시 원래 그림";
            if (!can)
            {
                for (int k = 0; k < CityArt.Pics; k++) { aPic[k].Text = PicName(k) + "\n시설 " + CityArt.Slots[k] + "칸"; aPic[k].BackColor = Color.White; aPic[k].FlatAppearance.BorderSize = 1; }
                aNote.ForeColor = Color.Firebrick;
                aNote.Text = a == null ? "게임 폴더에서 그림을 바꿀 수 있는 PK 실행 파일을 찾지 못했습니다." : doc == null ? "먼저 위쪽 [열기]로 시나리오나 세이브를 열어 주세요. 그 파일에서만 그림이 바뀝니다."
                    : a.FileName + " 에는 시나리오별 그림 기능을 넣을 수 없습니다." + (a.Steam ? " 스팀판은 코드가 잠겨 있습니다." : "") + "\n와룡패치판이나 일본판(San12PK.exe)을 고르거나, 바꿀 범위를 «모든 시나리오와 세이브»로 바꿔 주세요.";
                return;
            }
            int cc = curC, want = Mine ? doc.SlotsOf(cc) : CityArt.Slots[CityArt.Orig[cc]], sel = PlanPic(cc);
            for (int k = 0; k < CityArt.Pics; k++)
            {
                bool on = sel == k; Button b = aPic[k]; b.Text = PicName(k) + "\n시설 " + CityArt.Slots[k] + "칸"; b.FlatAppearance.BorderSize = on ? 3 : 1; b.FlatAppearance.BorderColor = on ? Color.Firebrick : Color.Silver;
                b.ForeColor = CityArt.Slots[k] == want ? Color.Black : Color.DarkOrange; b.BackColor = on ? Color.MistyRose : Color.White;
            }
            aNote.ForeColor = a.Steam || NeedHook ? Color.Firebrick : Color.Black;
            aNote.Text = Mine
                ? aName[cc] + "에 쓸 그림을 누르세요. 이 " + (doc.IsSave ? "세이브" : "시나리오") + "에서만 바뀌고 다른 시나리오와 세이브는 그대로입니다.\n주황 글씨는 지금 시설 칸 수(" + want + "칸)와 달라서 이 파일의 칸 수도 함께 고칩니다. [그림 바꾸기 적용]을 눌러야 파일에 써집니다."
                    + (NeedHook ? "\n이 파일에 정해 둔 그림이 있지만 " + a.FileName + " 에 그림 기능이 없습니다. 그대로 켜면 시설이 겹칠 수 있으니 적용 단추를 눌러 주세요." : "")
                : aName[cc] + "에 쓸 그림을 누르세요. 따로 그림을 정하지 않은 모든 시나리오와 세이브에 적용됩니다. 검은 글씨는 이 도시와 시설 칸 수(" + want + "칸)가 같은 그림이라 그림만 바뀝니다.\n주황 글씨는 칸 수가 달라서 시나리오와 세이브의 시설 칸 수도 함께 고칩니다. [그림 바꾸기 적용]을 눌러야 파일에 써집니다."
                    + (a.Steam ? "\n스팀판은 고친 뒤 실행되는지 모릅니다. 다른 실행 파일이 있으면 그쪽을 쓰세요." : "");
        }

        // 지금 연 파일에서만 바꾼다: 실행 파일에는 그림 기능만 넣고(처음 한 번), 그림 번호와 칸 수는 그 파일에 쓴다
        void ArtMine()
        {
            CityArt a = Art; if (a == null || doc == null || !a.CanHook) return; int[] want = (int[])plan.Clone();
            if (!Leave1()) return; if (doc.AnyChange && !OpenPath(doc.Path)) return;
            List<string> lines = new List<string>(), fit; Doc d;
            try
            {
                d = Doc.Open(doc.Path, cp, baseData);
                for (int c = 0; c < 40; c++)
                {
                    if (want[c] == d.ArtOf(c)) continue; int p = d.PicOf(c, a.Now); d.SetArt(c, want[c]);
                    lines.Add(aName[c] + ":  " + PicName(p) + "  →  " + PicName(d.PicOf(c, a.Now)) + (want[c] < 0 ? "  (공통 그림)" : ""));
                }
                fit = d.FitSlots(a.Now);
            }
            catch (Exception e) { MessageBox.Show(this, "이 파일에서는 바꿀 수 없습니다.\n\n" + e.Message, "도시 그림"); return; }
            bool hook = a.Hooked || d.HasArt; int pics = lines.Count; if (pics == 0 && fit.Count == 0 && hook == a.Hooked) return;
            if (fit.Count > 0) { lines.Add(""); foreach (string s in fit) lines.Add("시설 칸  " + s); }
            if (hook && !a.Hooked) { lines.Add(""); lines.Add("실행 파일  " + a.FileName + " 에 시나리오별 그림 기능을 넣습니다. (처음 한 번)"); }
            string warn = "이 파일은 앞으로 " + a.FileName + " 로만 여세요. 다른 실행 파일로 열면 원래 그림이 나와 시설이 겹칠 수 있습니다.\n" + (fit.Exists(delegate(string s) { return s.Contains("없어짐"); }) ? "없어지는 시설은 그림을 되돌려도 돌아오지 않습니다. 필요하면 백업에서 되돌리세요.\n" : "") + "고치기 전 파일은 모두 «백업» 폴더에 남깁니다.";
            string name = (d.IsSave ? "세이브 " : "시나리오 ") + Path.GetFileName(d.Path) + " 「" + d.Title + "」";
            using (ArtDialog w = new ArtDialog(a.FileName, lines, new List<FitFile>(), warn, name + " 에서만 바뀌는 내용", "다른 시나리오와 세이브는 바뀌지 않습니다." + (d.IsSave ? "" : " 이 시나리오로 새로 시작한 게임에 적용됩니다."))) if (w.ShowDialog(this) != DialogResult.OK) { plan = want; ArtFill(); return; }
            List<Doc> l = new List<Doc>(); if (pics + fit.Count > 0) l.Add(d);
            Cursor = Cursors.WaitCursor; string err = null; try { a.Apply(a.Now, l, backups, hook); } catch (Exception e) { err = e.Message; } finally { Cursor = Cursors.Default; }
            if (err != null) { MessageBox.Show(this, "바꾸지 못했습니다.\n\n" + err, "삼국지12 PK 편집기"); return; }
            OpenPath(doc.Path); Say(name + " 의 도시 그림을 맞췄습니다. " + a.FileName + " 로 확인하세요.", false);
        }

        // 칸 수를 맞춰야 하는 시나리오와 세이브
        public List<FitFile> FitList(int[] table)
        {
            List<string> ps = new List<string>(); string sd = game == null ? "" : Path.Combine(game, "PK\\Scenario");
            if (Directory.Exists(sd)) foreach (string p in Directory.GetFiles(sd, "Scenario*.dat")) if (!Path.GetFileName(p).Equals("Scenario0.dat", StringComparison.OrdinalIgnoreCase)) ps.Add(p);
            if (Directory.Exists(SaveDir())) ps.AddRange(Directory.GetFiles(SaveDir(), "*.S12"));
            if (doc != null && !ps.Exists(delegate(string x) { return SamePath(x, doc.Path); })) ps.Add(doc.Path);
            List<FitFile> r = new List<FitFile>(); anyArt = false;
            foreach (string p in ps)
            {
                try { if (Doc.ReadTitle(p, cp) == null) continue; } catch (Exception) { continue; }
                FitFile f = new FitFile(); List<string> l;
                try { f.D = Doc.Open(p, cp, baseData); } catch (Exception) { continue; }
                if (f.D.HasArt) anyArt = true;
                f.Head = (f.D.IsSave ? "세이브 " : "시나리오 ") + Path.GetFileName(p) + " 「" + f.D.Title + "」"; f.Over = f.D.TooMany(table);
                try { l = f.D.FitSlots(table); if (l.Count == 0) continue; f.Text = f.Head + "  " + string.Join(", ", l.ToArray()); } catch (Exception e) { f.Block = e.Message; f.Text = "[맞출 수 없음] " + f.Head + "  " + e.Message; }
                r.Add(f);
            }
            return r;
        }
        static bool SamePath(string a, string b) { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }

        // 새 그림의 자리보다 시설 칸이 많은 채로 남는 파일이 있을 때 묻는 말
        public static string OverText(List<FitFile> l)
        {
            string s = "새 그림은 시설 자리가 더 적은데, 아래 파일 " + l.Count + "개는 시설 칸 수를 고치지 않고 그대로 둡니다.\n\n"; int n = Math.Min(8, l.Count);
            for (int i = 0; i < n; i++) s += "  " + l[i].Head + (l[i].Block != null ? "  (무장이 시설에서 일하는 중)" : "  (체크를 뺌)") + "\n"; if (l.Count > n) s += "  … 그 밖에 " + (l.Count - n) + "개\n";
            return s + "\n이 파일로 게임을 하면 시설이 겹치거나 엉뚱한 곳에 보일 수 있습니다. 파일이 망가지지는 않고, 그림을 되돌리면 다시 맞습니다.\n시나리오 하나만 바꾸려면 [아니요]를 누르고 «바꿀 범위»를 «이 시나리오만»으로 고르세요.\n\n그래도 모든 시나리오와 세이브에 적용할까요?";
        }

        void ArtApply(bool pics)
        {
            CityArt a = Art; if (a == null) return;
            if (Mine) { if (pics) ArtMine(); return; }
            if (!pics && ArtChanges() > 0) { MessageBox.Show(this, "아직 적용하지 않은 그림이 있습니다. 먼저 적용하거나 원래대로 돌려 주세요.", "시설 칸 수 점검"); return; }
            if (!Leave1()) return;                          // 열어 둔 파일도 고칠 수 있으므로 먼저 정리한다
            if (doc != null && doc.AnyChange && !OpenPath(doc.Path)) return;
            int[] table = pics ? (int[])plan.Clone() : (int[])a.Now.Clone(); List<string> lines = new List<string>();
            for (int c = 0; c < 40; c++) if (table[c] != a.Now[c]) lines.Add(aName[c] + ":  " + PicName(a.Now[c]) + " " + CityArt.Slots[a.Now[c]] + "칸  →  " + PicName(table[c]) + " " + CityArt.Slots[table[c]] + "칸");
            List<FitFile> fits; Cursor = Cursors.WaitCursor; try { fits = FitList(table); } finally { Cursor = Cursors.Default; }
            bool hook = a.Hooked || (anyArt && a.CanHook); if (hook && !a.Hooked) lines.Add("시나리오별 그림을 쓰는 파일이 있어 그 기능을 함께 넣습니다.");
            if (!pics && fits.Count == 0 && hook == a.Hooked) { MessageBox.Show(this, "모든 시나리오와 세이브의 시설 칸 수가 지금 그림과 맞습니다.", "시설 칸 수 점검"); return; }
            string warn = "";
            if (fits.Count > 0 && arts.Count > 1) warn += "시나리오와 세이브는 다른 실행 파일과 함께 씁니다. 이 뒤로는 " + a.FileName + " 로 게임을 켜세요.\n";
            if (fits.Exists(delegate(FitFile f) { return f.Text.Contains("없어짐"); })) warn += "없어지는 시설은 그림을 원래대로 해도 돌아오지 않습니다. 필요하면 백업에서 되돌리세요.\n";
            warn += "고치기 전 파일은 모두 «백업» 폴더에 남깁니다." + (a.Steam ? " 스팀판은 고친 뒤 실행되는지 확인하지 못했습니다." : "");
            using (ArtDialog d = new ArtDialog(a.FileName, lines, fits, warn))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                List<FitFile> ov = d.Skipped.FindAll(delegate(FitFile f) { return f.Over; }); if (ov.Count > 0 && MessageBox.Show(this, OverText(ov), "바꾸기 전 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                List<Doc> docs = new List<Doc>(); foreach (FitFile f in d.Files) docs.Add(f.D);
                Cursor = Cursors.WaitCursor; string err = null; try { a.Apply(table, docs, backups, hook); } catch (Exception e) { err = e.Message; } finally { Cursor = Cursors.Default; }
                if (err != null) { MessageBox.Show(this, "바꾸지 못했습니다.\n\n" + err, "삼국지12 PK 편집기"); return; }
                PlanReset(); if (doc != null && docs.Exists(delegate(Doc x) { return SamePath(x.Path, doc.Path); })) OpenPath(doc.Path);
                ArtFill(); Say((lines.Count > 0 ? "도시 그림 " + lines.Count + "곳을 바꿨습니다. " : "") + (docs.Count > 0 ? "파일 " + docs.Count + "개의 시설 칸 수를 맞췄습니다. " : "") + a.FileName + " 로 확인하세요.", false);
            }
        }
    }
}
