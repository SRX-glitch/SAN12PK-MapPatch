// 삼국지12 PK 편집기 — 도시 찾기, 도시 화면의 지도/목록과 정보/그림 바꾸기
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GenEdit
{
    public partial class Shell
    {
        TextBox cq = new TextBox(); ComboBox cqIn = new ComboBox(); Label cqN = new Label(); CheckBox aqMod = new CheckBox(); Button cqX; bool cNone; bool[] cHit = new bool[40];
        RadioButton tMap, tList, tInfo, tArt;

        static string[] Words(string t) { return t.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); }
        static bool Has(List<string> l, string[] w) { foreach (string x in w) if (!l.Exists(delegate(string s) { return s != null && s.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0; })) return false; return true; }
        // 순서를 바꾼 목록에서도 도시 번호로 줄을 찾는다
        int CityLine(int c) { for (int r = 0; r < gc.RowCount; r++) if ((int)gc.Rows[r].Tag == c) return r; return -1; }

        void FindKeys(TextBox t, DataGridView v)
        {
            t.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { t.Text = ""; e.SuppressKeyPress = true; }
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Down) { if (v.CurrentCell != null) v.Focus(); e.SuppressKeyPress = true; }
            };
        }

        void BuildFind()
        {
            TabPage t = tabs.TabPages[TCity]; t.Controls.Add(U.Lab("찾기", 6, 8, 36)); cq.SetBounds(44, 8, 170, 24); t.Controls.Add(cq);
            cqIn.SetBounds(220, 8, 140, 24); cqIn.DropDownStyle = ComboBoxStyle.DropDownList; cqIn.Items.AddRange(new object[] { "이름·주인·태수", "도시 종류", "도시 기술", "시설", "있는 무장" }); cqIn.SelectedIndex = 0; t.Controls.Add(cqIn);
            cqN.SetBounds(368, 8, 100, 23); cqN.TextAlign = ContentAlignment.MiddleLeft; t.Controls.Add(cqN); cqX = U.Btn("모두 보기", 470, 5, 84, 28); t.Controls.Add(cqX);
            cq.TextChanged += delegate { if (!wload) CityFind(-1); }; cqIn.SelectedIndexChanged += delegate { if (!wload && cq.Text.Trim() != "") CityFind(-1); }; cqX.Click += delegate { bool a = wload; wload = true; cq.Text = ""; aqMod.Checked = false; mForce = -2; wload = a; CityFind(-1); cq.Focus(); }; FindKeys(cq, gc);
            Panel l = new Panel { Left = 6, Top = 38, Width = 172, Height = 32 }, r = new Panel { Left = 566, Top = 4, Width = 380, Height = 32 }; t.Controls.Add(l); t.Controls.Add(r);
            tMap = Side(l, "지도", 0, 84); tList = Side(l, "목록", 86, 84); tInfo = Side(r, "도시 정보", 0, 120); tArt = Side(r, "도시 그림", 122, 180); tMap.Checked = tInfo.Checked = true;
            tMap.CheckedChanged += delegate { SideShow(); }; tArt.CheckedChanged += delegate { SideShow(); };
            aqMod.Text = "그림을 바꾼 도시만"; aqMod.SetBounds(190, 42, 138, 23); aqMod.Visible = false; t.Controls.Add(aqMod); aqMod.CheckedChanged += delegate { if (!wload) CityFind(-1); }; FindKeys(cq, ga);
        }
        static RadioButton Side(Control p, string t, int x, int w) { RadioButton b = new RadioButton { Appearance = Appearance.Button, Text = t, Left = x, Top = 1, Width = w, Height = 29, TextAlign = ContentAlignment.MiddleCenter, UseVisualStyleBackColor = true }; b.CheckedChanged += delegate { b.Font = b.Checked ? U.FB : U.F; }; p.Controls.Add(b); return b; }

        // 왼쪽(지도/목록)과 오른쪽(정보/그림)에 무엇을 보일지
        void SideShow()
        {
            bool map = tMap.Checked, art = tArt.Checked; SuspendLayout();
            mb.Visible = mTip.Visible = mF.Visible = map; gc.Visible = !map && !art; ga.Visible = !map && art; aqMod.Visible = art; pc.Visible = !art; pArt.Visible = art; ResumeLayout();
            if (tabs.SelectedIndex != TCity) return; if (art) ArtOpen(); CityFind(cNone ? -1 : curC);
        }

        // 어느 쪽에서 골랐든 목록·지도·오른쪽 내용을 같은 도시로 맞춘다
        void PickCity(int c)
        {
            bool a = wload, b = aload; wload = aload = true; curC = c; cNone = false;
            try
            {
                if (gc.RowCount == 40) { DataGridViewRow r = gc.Rows[CityLine(c)]; if (r.Visible && gc.CurrentRow != r) gc.CurrentCell = r.Cells[0]; }
                if (ga.RowCount == 40 && ga.Rows[c].Visible && ga.CurrentRow != ga.Rows[c]) ga.CurrentCell = ga.Rows[c].Cells[0];
            }
            finally { wload = a; aload = b; }
            pc.Enabled = true; mb.Cur = c; mb.Invalidate(); if (doc != null) ShowCity(); if (arts != null) ArtShow();
        }

        // 다른 파일을 열면 찾던 말을 지운다
        void FindClear() { bool a = wload, b = aload; wload = aload = true; cq.Text = ""; cqIn.SelectedIndex = 0; aqMod.Checked = false; cNone = false; mForce = -2; wload = a; aload = b; }

        void FindFocus() { if (tabs.SelectedIndex == TCity) { cq.Focus(); cq.SelectAll(); } else if (tabs.SelectedIndex == TItem) { iq.Focus(); iq.SelectAll(); } else { tabs.SelectedIndex = 0; q.Focus(); q.SelectAll(); } }

        List<string> CityText(int c, int what)
        {
            List<string> l = new List<string>(); int f = doc.CityForce(c);
            switch (what)
            {
                case 0: l.Add(doc.Names["도시"][c]); l.Add(f < 0 ? "주인 없음" : doc.ForceName(f)); if (doc.CityGov[c] >= 0) l.Add(doc.Name(doc.CityGov[c])); break;
                case 1: l.Add(doc.Names["도시종류"][Doc.CityKind.Get(doc.P(0x82), c * Doc.YR)]); break;
                case 2: foreach (int k in doc.Techs(c)) l.Add(doc.TechName(k)); break;
                case 3: for (int k = 0; k < Doc.MaxFac.Get(doc.P(0x82), c * Doc.YR) && k < 12; k++) { int v = doc.Facility(c, k); l.Add(v < 0 ? "빈칸" : doc.FacName(v)); } break;
                default: foreach (int i in doc.InCity(c)) l.Add(doc.Name(i)); break;
            }
            return l;
        }

        // keep = 맞지 않아도 남겨 둘 도시(고치는 중인 도시가 목록에서 갑자기 사라지지 않게). -1 이면 찾던 말에 맞는 것만
        void CityFind(int keep)
        {
            string[] nm = doc != null ? doc.Names["도시"] : aName; if (nm == null) return; bool l = wload, al = aload; wload = aload = true; int to = -1, n = 0;
            try
            {
                string[] w = Words(cq.Text); bool mod = tArt.Checked && aqMod.Checked && arts != null; int first = -1, exact = -1; bool[] hit = new bool[40];
                for (int c = 0; c < 40; c++)
                {
                    List<string> x = doc != null ? CityText(c, cqIn.SelectedIndex) : new List<string>(new string[] { nm[c] }); hit[c] = (w.Length == 0 || Has(x, w)) && (!mod || ArtMod(c)); cHit[c] = hit[c] || c == keep; if (!hit[c]) continue;
                    n++; if (first < 0) first = c; if (w.Length > 0 && cqIn.SelectedIndex == 0 && nm[c] == cq.Text.Trim()) exact = c;
                }
                bool list = doc != null && gc.RowCount == 40, pics = ga.RowCount == 40;
                if (list) { first = -1; gc.CurrentCell = null; foreach (DataGridViewRow r in gc.Rows) { int c = (int)r.Tag; r.Visible = cHit[c]; if (hit[c] && first < 0) first = c; } }
                if (pics) { ga.CurrentCell = null; for (int c = 0; c < 40; c++) ga.Rows[c].Visible = cHit[c]; }
                to = keep >= 0 ? keep : exact >= 0 ? exact : curC >= 0 && hit[curC] ? curC : first; cNone = to < 0; pc.Enabled = !cNone;
                if (to >= 0) { curC = to; if (list) gc.CurrentCell = gc.Rows[CityLine(to)].Cells[0]; if (pics) ga.CurrentCell = ga.Rows[to].Cells[0]; }
                bool on = w.Length > 0 || mod; cqN.Text = !on ? "" : n == 0 ? "없음" : n + "곳"; cqN.ForeColor = n == 0 ? Color.Firebrick : Color.Black; cqX.Enabled = on || mForce != -2;
            }
            finally { wload = l; aload = al; }
            if (to >= 0 && doc != null) ShowCity(); if (arts != null) ArtShow(); MapFill();
        }

        bool ArtMod(int c) { if (Art == null) return false; return Diff1(c) || (Mine ? doc != null && doc.ArtOf(c) >= 0 : Art.Now[c] != CityArt.Orig[c]); }
    }
}
