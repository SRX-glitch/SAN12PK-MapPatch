param([string]$Mode = "apply", [string]$Game = "", [string]$Out = "")
# 삼국지12 PK 와룡패치 맵 변경 패치(실험판) 적용기
#   apply  : 실행 파일을 패치하고, 게임의 원본 맵 파일에서 resfiles_newmap.bin 을 조립한다
#   revert : 실행 파일을 원본으로 되돌리고 resfiles_newmap.bin 을 지운다
#   -Out   : (시험용) 게임 폴더 대신 이 폴더에 결과를 쓴다
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$data = Join-Path $here "data"
$exeName = "San12PK CostModZ.exe"
$arcName = "resfiles_newmap.bin"

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

public static class S12Patch
{
    static string Sha(byte[] b)
    {
        using (SHA1 s = SHA1.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLower();
    }

    static byte[] ReadEntry(string path, int idx)
    {
        using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            byte[] h = new byte[8];
            f.Seek(16 + 8L * idx, SeekOrigin.Begin);
            f.Read(h, 0, 8);
            uint off = BitConverter.ToUInt32(h, 0), size = BitConverter.ToUInt32(h, 4);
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

    // 조립. 문제가 있으면 예외. 진행 상황은 log 로.
    public static void Build(string game, string data, string outArc, Action<string> log)
    {
        int npad = 256;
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
                    if (op == "file") b = File.ReadAllBytes(Path.Combine(data, e[6]));
                    else
                    {
                        string src = Path.Combine(game, e[2]);
                        if (!File.Exists(src)) throw new Exception("게임 파일이 없습니다: " + e[2]);
                        b = ReadEntry(src, int.Parse(e[3]));
                        if (Sha(b) != e[4]) throw new Exception("게임의 원본 맵 파일이 기준과 다릅니다: " + e[2] + " #" + e[3] + " (다른 패치로 바뀐 파일일 수 있습니다)");
                        if (op == "runs") ApplyRuns(b, File.ReadAllBytes(Path.Combine(data, e[6])));
                        else if (op == "lzpapp") b = LzpAppend(b, File.ReadAllBytes(Path.Combine(data, e[6])));
                    }
                    if (Sha(b) != e[5]) throw new Exception("조립 결과가 기준과 다릅니다: 항목 " + k);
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
    }

    // exe 패치. 원본 바이트가 다르면 예외.
    public static byte[] PatchExe(byte[] d, string patchFile, bool reverse)
    {
        int a = reverse ? 2 : 1, b = reverse ? 1 : 2;
        foreach (string line in File.ReadAllLines(patchFile))
        {
            string[] f = line.Trim().Split(' ');
            if (f.Length < 3) continue;
            int off = Convert.ToInt32(f[0], 16);
            for (int i = 0; i < f[1].Length / 2; i++)
            {
                if (d[off + i] != Convert.ToByte(f[a].Substring(2 * i, 2), 16)) throw new Exception("실행 파일의 바이트가 기준과 다릅니다");
                d[off + i] = Convert.ToByte(f[b].Substring(2 * i, 2), 16);
            }
        }
        return d;
    }
}
"@

function Get-Sha([string]$p) { (Get-FileHash -Algorithm SHA1 -LiteralPath $p).Hash.ToLower() }
function Stop-Msg([string]$m) { Write-Host ""; Write-Host $m -ForegroundColor Red; exit 1 }

$sha0 = ""; $sha1 = ""
foreach ($l in Get-Content -LiteralPath (Join-Path $data "manifest.txt") -Encoding UTF8) {
    $f = $l.Split("`t")
    if ($f[0] -eq "EXE0") { $sha0 = $f[1] }
    if ($f[0] -eq "EXE1") { $sha1 = $f[1] }
}

if ($Game -eq "") {
    $cands = @($here, (Split-Path -Parent $here), "C:\Program Files (x86)\Steam\steamapps\common\San12WPK",
               "D:\SteamLibrary\steamapps\common\San12WPK", "E:\SteamLibrary\steamapps\common\San12WPK")
    foreach ($c in $cands) { if ($c -and (Test-Path -LiteralPath (Join-Path $c $exeName))) { $Game = $c; break } }
}
if ($Game -eq "") { $Game = Read-Host "게임 폴더 경로를 입력하세요 ($exeName 가 있는 폴더)" }
$exe = Join-Path $Game $exeName
if (-not (Test-Path -LiteralPath $exe)) { Stop-Msg "게임 폴더에서 $exeName 를 찾지 못했습니다: $Game" }
$dst = $Game
if ($Out -ne "") { $dst = $Out; New-Item -ItemType Directory -Force -Path $Out | Out-Null }
$exeOut = Join-Path $dst $exeName
$bak = "$exe.orig"
$arc = Join-Path $dst $arcName
Write-Host "게임 폴더: $Game"
if (($Out -eq "") -and (Get-Process | Where-Object { $_.ProcessName -like "San12*" })) { Stop-Msg "게임이 실행 중입니다. 게임을 끄고 다시 실행하세요." }

if ($Mode -eq "revert") {
    if (Test-Path -LiteralPath $bak) {
        Copy-Item -LiteralPath $bak -Destination $exe -Force
        Remove-Item -LiteralPath $bak -Force
        Write-Host "실행 파일을 원본으로 되돌렸습니다."
    } elseif ((Get-Sha $exe) -eq $sha0) {
        Write-Host "실행 파일은 이미 원본입니다."
    } elseif ((Get-Sha $exe) -eq $sha1) {
        # 보관본이 없어도 패치 기록의 원래 바이트로 되돌린다
        $d = [S12Patch]::PatchExe([System.IO.File]::ReadAllBytes($exe), (Join-Path $data "exe_patch.txt"), $true)
        $tmp = "$exe.tmp"
        [System.IO.File]::WriteAllBytes($tmp, $d)
        if ((Get-Sha $tmp) -ne $sha0) { Remove-Item -LiteralPath $tmp -Force; Stop-Msg "되돌린 결과가 원본과 다릅니다. 실행 파일은 바꾸지 않았습니다." }
        Move-Item -LiteralPath $tmp -Destination $exe -Force
        Write-Host "실행 파일을 원본으로 되돌렸습니다."
    } else { Stop-Msg "실행 파일이 이 패치로 만든 것이 아니고 보관본($exeName.orig)도 없어 되돌릴 수 없습니다. 아무것도 바꾸지 않았습니다." }
    if (Test-Path -LiteralPath $arc) { Remove-Item -LiteralPath $arc -Force; Write-Host "$arcName 를 지웠습니다." }
    Write-Host "되돌리기 완료." -ForegroundColor Green
    exit 0
}

# 1. 실행 파일: 원본(또는 보관해 둔 원본)을 찾아 패치본을 만들어 둔다(쓰기는 맵 조립이 끝난 뒤)
$cur = Get-Sha $exe
$patched = $null
if ($cur -ne $sha1) {
    $src = $exe
    if ($cur -ne $sha0) {
        if ((Test-Path -LiteralPath $bak) -and ((Get-Sha $bak) -eq $sha0)) { $src = $bak }
        else { Stop-Msg "실행 파일이 이 패치가 기준으로 삼는 판과 다릅니다(와룡패치의 $exeName 원본이어야 합니다). 아무것도 바꾸지 않았습니다." }
    }
    try { $patched = [S12Patch]::PatchExe([System.IO.File]::ReadAllBytes($src), (Join-Path $data "exe_patch.txt"), $false) }
    catch { Stop-Msg ($_.Exception.InnerException.Message + " 아무것도 바꾸지 않았습니다.") }
}

# 2. 맵 아카이브 조립(게임의 원본 맵 파일을 읽기만 한다)
Write-Host "맵 파일을 조립합니다..."
try { [S12Patch]::Build($Game, $data, $arc, [Action[string]] { param($m) Write-Host $m }) }
catch {
    if (Test-Path -LiteralPath "$arc.tmp") { Remove-Item -LiteralPath "$arc.tmp" -Force }
    $m = $_.Exception.Message
    if ($_.Exception.InnerException) { $m = $_.Exception.InnerException.Message }
    Stop-Msg ($m + " 실행 파일은 바꾸지 않았습니다.")
}
Write-Host "$arcName 조립 완료."

# 3. 실행 파일 쓰기
if ($patched -ne $null) {
    if (($Out -eq "") -and (-not (Test-Path -LiteralPath $bak))) { Copy-Item -LiteralPath $exe -Destination $bak }
    [System.IO.File]::WriteAllBytes($exeOut, $patched)
    if ((Get-Sha $exeOut) -ne $sha1) { Stop-Msg "실행 파일 패치 결과가 예상과 다릅니다. 「되돌리기.bat」으로 원본을 복구하세요." }
    Write-Host "실행 파일 패치 완료. 원본은 $exeName.orig 로 보관했습니다."
} else {
    Write-Host "실행 파일은 이미 패치되어 있습니다."
}
Write-Host "적용 완료. $exeName 로 게임을 실행하세요." -ForegroundColor Green
