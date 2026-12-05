param([string]$Mode = "apply", [string]$Game = "", [string]$Out = "")
# 삼국지12 PK 맵 변경 패치(실험판) 적용기
#   apply  : 실행 파일을 패치하고, 게임의 원본 맵 파일에서 resfiles_newmap.bin 을 조립한다
#   revert : 실행 파일을 원본으로 되돌리고 resfiles_newmap.bin 을 지운다
#   -Out   : (시험용) 게임 폴더 대신 이 폴더에 결과를 쓴다
# 대상 실행 파일은 data\manifest.txt 의 T 줄에 적힌 판들(와룡패치판, 일본판 PK). 게임 폴더에 있는 것을 모두 처리한다.
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$data = Join-Path $here "data"
$arcName = "resfiles_newmap.bin"

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

public static class S12Patch
{
    public static string Sha(byte[] b)
    {
        using (SHA1 s = SHA1.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLower();
    }

    static byte[] ReadEntry(string path, int idx)
    {
        using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            byte[] h = new byte[8];
            f.Seek(4, SeekOrigin.Begin);
            f.Read(h, 0, 4);
            if (idx >= BitConverter.ToUInt32(h, 0)) throw new Exception("게임 파일의 구성이 기준과 다릅니다: " + Path.GetFileName(path));
            f.Seek(16 + 8L * idx, SeekOrigin.Begin);
            f.Read(h, 0, 8);
            uint off = BitConverter.ToUInt32(h, 0), size = BitConverter.ToUInt32(h, 4);
            if ((long)off + size > f.Length) throw new Exception("게임 파일의 구성이 기준과 다릅니다: " + Path.GetFileName(path));
            byte[] b = new byte[size];
            f.Seek(off, SeekOrigin.Begin);
            int got = 0;
            while (got < b.Length) { int n = f.Read(b, got, b.Length - got); if (n <= 0) throw new Exception("읽기 실패: " + path); got += n; }
            return b;
        }
    }

    static void ApplyRuns(byte[] b, byte[] r)
    {
        int i = 0;
        while (i < r.Length)
        {
            int off = (int)BitConverter.ToUInt32(r, i), len = (int)BitConverter.ToUInt32(r, i + 4);
            Buffer.BlockCopy(r, i + 8, b, off, len);
            i += 8 + len;
        }
    }

    static byte[] LzpAppend(byte[] b, byte[] tail)
    {
        int i = 16;
        while (true)
        {
            byte c = b[i];
            if (c == 0) break;
            i += (c & 0x80) != 0 ? 2 : (c & 0x40) != 0 ? 3 : 1 + c;
        }
        MemoryStream m = new MemoryStream();
        m.Write(b, 0, i);
        for (int k = 0; k < tail.Length; k += 63)
        {
            int n = Math.Min(63, tail.Length - k);
            m.WriteByte((byte)n);
            m.Write(tail, k, n);
        }
        m.WriteByte(0);
        byte[] o = m.ToArray();
        uint usize = BitConverter.ToUInt32(b, 8) + (uint)tail.Length;
        Buffer.BlockCopy(BitConverter.GetBytes(usize), 0, o, 8, 4);
        Buffer.BlockCopy(BitConverter.GetBytes((uint)(o.Length - 16)), 0, o, 12, 4);
        return o;
    }

    static string Head(byte[] b)
    {
        int n = Math.Min(8, b.Length);
        return BitConverter.ToString(b, 0, n).Replace("-", "").ToLower();
    }

    // 조립. 문제가 있으면 예외. 진행 상황은 log 로.
    // 그대로 복사하는 항목은 내용이 기준과 달라도(다른 판의 같은 맵) 크기와 머리가 같으면 그 게임의 것을 그대로 쓴다.
    // 고쳐 쓰는 항목(건업)은 원본이 기준과 정확히 같아야 한다.
    public static void Build(string game, string data, string outArc, Action<string> log)
    {
        int npad = 256, loose = 0;
        List<string[]> ents = new List<string[]>();
        foreach (string line in File.ReadAllLines(Path.Combine(data, "manifest.txt")))
        {
            string[] f = line.Split('\t');
            if (f[0] == "NPAD") npad = int.Parse(f[1]);
            if (f[0] == "E") ents.Add(f);
        }
        long hdr = 16 + 8L * npad, pos = (hdr + 15) & ~15L;
        string tmp = outArc + ".tmp";
        using (FileStream w = new FileStream(tmp, FileMode.Create, FileAccess.ReadWrite))
        {
            byte[] table = new byte[8 * npad];
            w.SetLength(pos);
            w.Seek(pos, SeekOrigin.Begin);
            for (int k = 0; k < npad; k++)
            {
                byte[] b = new byte[0];
                if (k < ents.Count)
                {
                    string[] e = ents[k];
                    string op = e[1];
                    bool exact = true;
                    if (op == "file") b = File.ReadAllBytes(Path.Combine(data, e[6]));
                    else
                    {
                        string src = Path.Combine(game, e[2]);
                        if (!File.Exists(src)) throw new Exception("게임 파일이 없습니다: " + e[2] + " (파워업키트가 설치되어 있어야 합니다)");
                        b = ReadEntry(src, int.Parse(e[3]));
                        if (Sha(b) != e[4])
                        {
                            if (op == "copy" && b.Length == int.Parse(e[7]) && Head(b) == e[8]) { exact = false; loose++; }
                            else throw new Exception("게임의 원본 맵 파일이 기준과 다릅니다: " + e[2] + " #" + e[3] + " (다른 판이거나 다른 패치로 바뀐 파일일 수 있습니다)");
                        }
                        if (op == "runs") ApplyRuns(b, File.ReadAllBytes(Path.Combine(data, e[6])));
                        else if (op == "lzpapp") b = LzpAppend(b, File.ReadAllBytes(Path.Combine(data, e[6])));
                    }
                    if (exact && Sha(b) != e[5]) throw new Exception("조립 결과가 기준과 다릅니다: 항목 " + k);
                    if ((k + 1) % 14 == 0) log("  " + (k + 1) + " / " + ents.Count);
                }
                Buffer.BlockCopy(BitConverter.GetBytes((uint)pos), 0, table, 8 * k, 4);
                Buffer.BlockCopy(BitConverter.GetBytes((uint)b.Length), 0, table, 8 * k + 4, 4);
                w.Write(b, 0, b.Length);
                int pad = (16 - b.Length % 16) % 16;
                w.Write(new byte[pad], 0, pad);
                pos += b.Length + pad;
            }
            w.Seek(0, SeekOrigin.Begin);
            w.Write(new byte[] { (byte)'L', (byte)'I', (byte)'N', (byte)'K' }, 0, 4);
            w.Write(BitConverter.GetBytes((uint)npad), 0, 4);
            w.Write(BitConverter.GetBytes((uint)1), 0, 4);
            w.Write(BitConverter.GetBytes((uint)0), 0, 4);
            w.Write(table, 0, table.Length);
        }
        if (File.Exists(outArc)) File.Delete(outArc);
        File.Move(tmp, outArc);
        if (loose > 0) log("  참고: 맵 파일 " + loose + "개는 내용이 기준판과 달라 이 게임의 것을 그대로 썼습니다.");
    }

    // exe 패치(reverse 면 되돌리기). 첫 줄 «L 원본길이 결과길이», 나머지 «위치 원래바이트 새바이트»(긴 쪽 길이 기준).
    public static byte[] PatchExe(byte[] d, string patchFile, bool reverse)
    {
        int a = reverse ? 2 : 1, b = reverse ? 1 : 2;
        byte[] w = null;
        int to = d.Length;
        foreach (string line in File.ReadAllLines(patchFile))
        {
            string[] f = line.Trim().Split(' ');
            if (f.Length < 3) continue;
            if (f[0] == "L")
            {
                int from = int.Parse(f[a]);
                to = int.Parse(f[b]);
                if (d.Length != from) throw new Exception("실행 파일의 크기가 기준과 다릅니다");
                w = new byte[Math.Max(from, to)];
                Buffer.BlockCopy(d, 0, w, 0, d.Length);
                continue;
            }
            if (w == null) { w = d; }
            int off = Convert.ToInt32(f[0], 16);
            for (int i = 0; i < f[1].Length / 2; i++)
            {
                if (w[off + i] != Convert.ToByte(f[a].Substring(2 * i, 2), 16)) throw new Exception("실행 파일의 바이트가 기준과 다릅니다");
                w[off + i] = Convert.ToByte(f[b].Substring(2 * i, 2), 16);
            }
        }
        if (w.Length == to) return w;
        byte[] o = new byte[to];
        Buffer.BlockCopy(w, 0, o, 0, to);
        return o;
    }
}
"@

function Get-Sha([string]$p) { (Get-FileHash -Algorithm SHA1 -LiteralPath $p).Hash.ToLower() }
function Stop-Msg([string]$m) { Write-Host ""; Write-Host $m -ForegroundColor Red; exit 1 }
function Err-Text($e) { if ($e.Exception.InnerException) { $e.Exception.InnerException.Message } else { $e.Exception.Message } }

# 대상 실행 파일 목록: 이름, 원본 SHA1, 패치 후 SHA1, 패치 기록 파일
$targets = @()
foreach ($l in Get-Content -LiteralPath (Join-Path $data "manifest.txt") -Encoding UTF8) {
    $f = $l.Split("`t")
    if ($f[0] -eq "T") { $targets += ,@($f[1], $f[2], $f[3], $f[4]) }
}

function Test-Game([string]$dir) {
    foreach ($t in $targets) { if (Test-Path -LiteralPath (Join-Path $dir $t[0])) { return $true } }
    return $false
}

if ($Game -eq "") {
    $cands = @($here, (Split-Path -Parent $here), "C:\Program Files (x86)\Steam\steamapps\common\San12WPK",
               "D:\SteamLibrary\steamapps\common\San12WPK", "E:\SteamLibrary\steamapps\common\San12WPK",
               "C:\Program Files (x86)\TecmoKoei\San12PK", "C:\Program Files (x86)\TecmoKoei\San12", "C:\Program Files\TecmoKoei\San12")
    foreach ($c in $cands) { if ($c -and (Test-Path -LiteralPath $c) -and (Test-Game $c)) { $Game = $c; break } }
}
if ($Game -eq "") { $Game = Read-Host "게임 폴더 경로를 입력하세요 (San12PK.exe 가 있는 폴더)" }
$Game = $Game.Trim('"')
if (-not ((Test-Path -LiteralPath $Game) -and (Test-Game $Game))) { Stop-Msg "게임 폴더에서 실행 파일을 찾지 못했습니다: $Game" }
$dst = $Game
if ($Out -ne "") { $dst = $Out; New-Item -ItemType Directory -Force -Path $Out | Out-Null }
$arc = Join-Path $dst $arcName
Write-Host "게임 폴더: $Game"
if (($Out -eq "") -and (Get-Process | Where-Object { $_.ProcessName -like "San12*" })) { Stop-Msg "게임이 실행 중입니다. 게임을 끄고 다시 실행하세요." }

if ($Mode -eq "revert") {
    $bad = 0
    foreach ($t in $targets) {
        $exe = Join-Path $Game $t[0]
        if (-not (Test-Path -LiteralPath $exe)) { continue }
        $bak = "$exe.orig"
        $cur = Get-Sha $exe
        if ($cur -eq $t[1]) {
            Write-Host "$($t[0]): 이미 원본입니다."
            if ((Test-Path -LiteralPath $bak) -and ((Get-Sha $bak) -eq $t[1])) { Remove-Item -LiteralPath $bak -Force }
        } elseif ((Test-Path -LiteralPath $bak) -and ((Get-Sha $bak) -eq $t[1])) {
            Copy-Item -LiteralPath $bak -Destination $exe -Force
            Remove-Item -LiteralPath $bak -Force
            Write-Host "$($t[0]): 원본으로 되돌렸습니다."
        } elseif ($cur -eq $t[2]) {
            # 보관본이 없어도 패치 기록의 원래 바이트로 되돌린다
            $d = [S12Patch]::PatchExe([System.IO.File]::ReadAllBytes($exe), (Join-Path $data $t[3]), $true)
            if ([S12Patch]::Sha($d) -ne $t[1]) { Write-Host "$($t[0]): 되돌린 결과가 원본과 달라 그대로 두었습니다." -ForegroundColor Yellow; $bad++; continue }
            [System.IO.File]::WriteAllBytes($exe, $d)
            Write-Host "$($t[0]): 원본으로 되돌렸습니다."
        } else {
            Write-Host "$($t[0]): 이 패치로 만든 파일이 아니라 그대로 두었습니다." -ForegroundColor Yellow
        }
    }
    if (Test-Path -LiteralPath $arc) { Remove-Item -LiteralPath $arc -Force; Write-Host "$arcName 를 지웠습니다." }
    if ($bad -gt 0) { Stop-Msg "일부 실행 파일을 되돌리지 못했습니다." }
    Write-Host "되돌리기 완료." -ForegroundColor Green
    exit 0
}

# 1. 실행 파일: 판을 알아보고 패치본을 메모리에 만들어 둔다(쓰기는 맵 조립이 끝난 뒤)
$jobs = @()
$known = 0
foreach ($t in $targets) {
    $exe = Join-Path $Game $t[0]
    if (-not (Test-Path -LiteralPath $exe)) { continue }
    $bak = "$exe.orig"
    $cur = Get-Sha $exe
    if ($cur -eq $t[2]) { Write-Host "$($t[0]): 이미 패치되어 있습니다."; $known++; continue }
    $src = $null
    if ($cur -eq $t[1]) { $src = $exe }
    elseif ((Test-Path -LiteralPath $bak) -and ((Get-Sha $bak) -eq $t[1])) { $src = $bak }
    if ($src -eq $null) { Write-Host "$($t[0]): 이 패치가 아는 판이 아니라 건너뜁니다." -ForegroundColor Yellow; continue }
    try { $p = [S12Patch]::PatchExe([System.IO.File]::ReadAllBytes($src), (Join-Path $data $t[3]), $false) }
    catch { Stop-Msg ("$($t[0]): " + (Err-Text $_) + " 아무것도 바꾸지 않았습니다.") }
    if ([S12Patch]::Sha($p) -ne $t[2]) { Stop-Msg "$($t[0]): 패치 결과가 예상과 다릅니다. 아무것도 바꾸지 않았습니다." }
    $jobs += ,@($t[0], $p)
    $known++
}
if ($known -eq 0) { Stop-Msg "이 패치가 지원하는 실행 파일이 없습니다(와룡패치의 San12PK CostModZ.exe 또는 일본판 PK 1.0.0.7 의 San12PK.exe). 아무것도 바꾸지 않았습니다." }

# 2. 맵 아카이브 조립(게임의 원본 맵 파일은 읽기만 한다)
Write-Host "맵 파일을 조립합니다..."
try { [S12Patch]::Build($Game, $data, $arc, [Action[string]] { param($m) Write-Host $m }) }
catch {
    if (Test-Path -LiteralPath "$arc.tmp") { Remove-Item -LiteralPath "$arc.tmp" -Force }
    Stop-Msg ((Err-Text $_) + " 실행 파일은 바꾸지 않았습니다.")
}
Write-Host "$arcName 조립 완료."

# 3. 실행 파일 쓰기(원본은 .orig 로 보관)
foreach ($j in $jobs) {
    $exe = Join-Path $Game $j[0]
    $bak = "$exe.orig"
    if (($Out -eq "") -and (-not (Test-Path -LiteralPath $bak))) { Copy-Item -LiteralPath $exe -Destination $bak }
    [System.IO.File]::WriteAllBytes((Join-Path $dst $j[0]), $j[1])
    Write-Host "$($j[0]): 패치 완료. 원본은 $($j[0]).orig 로 보관했습니다."
}
Write-Host "적용 완료. 평소 쓰던 실행 파일로 게임을 실행하세요." -ForegroundColor Green
