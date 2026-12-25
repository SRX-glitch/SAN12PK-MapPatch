// 삼국지12 PK 편집기 — 백업마다 무엇이 바뀌었는지 (ANALYSIS.md 89절)
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GenEdit
{
    public partial class Doc
    {
        bool plainTech;                      // 비교만 할 때는 기술 설명 표가 어긋난 것을 알리지 않는다
        const string LogName = "저장기록.txt";
        public static string Hash(byte[] d) { using (SHA1 s = SHA1.Create()) return BitConverter.ToString(s.ComputeHash(d)).Replace("-", "").ToLowerInvariant(); }
        // 편집기가 쓴 내용을 적어 둔다. 나중에 게임이나 다른 프로그램이 바꾼 상태와 가려내는 데만 쓰므로, 못 적어도 저장은 그대로 끝낸다
        public void Note(string root, byte[] data)
        {
            try { File.AppendAllText(System.IO.Path.Combine(BackupDir(root), LogName), DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + "\t" + Hash(data) + "\r\n", Encoding.UTF8); } catch (Exception) { }
        }

        // from 에서 to 로 가면서 달라진 것
        public static List<string> Between(byte[] from, byte[] to, string path, Codec cp, Doc baseData)
        {
            Doc a = Open(path, from, cp, baseData), b = Open(path, to, cp, baseData); if (a.IsSave != b.IsSave) throw new Exception("종류가 다른 파일입니다.");
            foreach (KeyValuePair<int, Section> kv in b.Sec) if (a.Sec.ContainsKey(kv.Key) && a.Sec[kv.Key].Size == kv.Value.Size) kv.Value.Orig = a.Sec[kv.Key].Plain;
            b.Orig = a.Gen; b.plainTech = true; List<string> r = new List<string>();
            if (b.IsSave && (a.Year != b.Year || a.Month != b.Month)) r.Add("게임 날짜: " + a.Year + "년 " + a.Month + "월 → " + b.Year + "년 " + b.Month + "월");
            r.AddRange(b.DiffWorld()); r.AddRange(b.Diff());
            if (r.Count == 0 && !Same(from, to)) r.Add("편집기 화면에 나오지 않는 값만 바뀜"); return r;
        }
    }

    // 파일이 거쳐 온 상태 하나. 백업은 «저장하기 직전 상태»라서, 상태가 만들어진 때는 그 앞 백업의 시각이다
    public class Past
    {
        public string Bak, Made, Id; public byte[] Data; public bool First, Now, Outside; public Past SameAs; public List<string> Changes = new List<string>(), Back = new List<string>();
        public string When { get { return Made == null ? "" : Made.Substring(0, 10) + " " + Made.Substring(11, 2) + ":" + Made.Substring(13, 2); } }
        public string Head
        {
            get
            {
                if (First) return "원본 — 이 편집기로 처음 고치기 전"; if (SameAs != null) return (SameAs.First ? "원본으로" : SameAs.When + " 상태로") + " 되돌림";
                string t = Outside ? "[게임이나 다른 프로그램이 바꿈] " : ""; if (Changes.Count == 0) return t + "내용을 비교하지 못했습니다"; t += Changes[0]; if (t.Length > 70) t = t.Substring(0, 69) + "…"; return t + (Changes.Count > 1 ? "  외 " + (Changes.Count - 1) + "건" : "");
            }
        }

        // 오래된 것부터. 맨 뒤가 지금 파일이다. 내용이 같은 백업이 이어지면 하나로 본다
        public static List<Past> Load(string dir, Doc now, Doc baseData)
        {
            List<string> fs = new List<string>(Directory.Exists(dir) ? Directory.GetFiles(dir, "*.bak") : new string[0]); fs.Sort(delegate(string a, string b) { return string.CompareOrdinal(System.IO.Path.GetFileName(a), System.IO.Path.GetFileName(b)); });
            HashSet<string> mine = new HashSet<string>(); string since = null, log = System.IO.Path.Combine(dir, "저장기록.txt");
            if (File.Exists(log)) foreach (string x in File.ReadAllLines(log, Encoding.UTF8)) { string[] w = x.Split('\t'); if (w.Length < 2) continue; if (since == null) since = w[0]; mine.Add(w[1]); }
            List<Past> r = new List<Past>(); string made = null;
            for (int i = 0; i <= fs.Count; i++)
            {
                byte[] d = i < fs.Count ? File.ReadAllBytes(fs[i]) : now.Disk; string id = Doc.Hash(d); Past p = r.Count > 0 ? r[r.Count - 1] : null;
                if (p == null || p.Id != id)
                {
                    Past o = p; p = new Past { Bak = i < fs.Count ? fs[i] : null, Made = o == null ? null : made, Id = id, Data = d, First = o == null }; p.SameAs = r.Find(delegate(Past x) { return x.Id == id; });
                    p.Outside = o != null && since != null && string.CompareOrdinal(made, since) >= 0 && !mine.Contains(id);
                    if (o != null) try { p.Changes = Doc.Between(o.Data, d, now.Path, now.Cp, baseData); } catch (Exception) { }
                    r.Add(p);
                }
                if (i < fs.Count) { string n = System.IO.Path.GetFileNameWithoutExtension(fs[i]); DateTime t; made = n.Length >= 17 && DateTime.TryParseExact(n.Substring(0, 17), "yyyy-MM-dd_HHmmss", null, System.Globalization.DateTimeStyles.None, out t) ? n.Substring(0, 17) : File.GetLastWriteTime(fs[i]).ToString("yyyy-MM-dd_HHmmss"); }
                else p.Now = true;
            }
            return r;
        }
    }
}
