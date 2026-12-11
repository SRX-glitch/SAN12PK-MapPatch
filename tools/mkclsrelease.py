"""규칙 스크립트(.cls) 대응 묶음을 만든다 — 파이썬·와룡패치 원본 없이 2014년판 San12PK CostMOD.exe 에 적용하는 꾸러미.
   python mkclsrelease.py ../release/cls-port-v1
cls_port.py 의 plan() 을 원본 CostMOD 에 돌려 «바꿀 구간(오프셋, 원래 바이트, 새 바이트)» 을 data/cls.dat 에 적고,
SystemCLS.dll 과 포로보물몰수 스크립트를 같이 넣는다. 적용기(patch.ps1)는 구간마다 지금 바이트가 원래 것/새 것인지 확인하고 쓴다
(맵 패치가 적용된 실행 파일이어도 된다). ANALYSIS 67·68절."""
import os, sys, shutil, hashlib
import cls_port as C

HERE = os.path.dirname(os.path.abspath(__file__))
STEAM = os.environ.get('SAN12_WPK', 'D:/SteamLibrary/steamapps/common/San12WPK')
CLS = '1. 와룡특기_포로보물몰수.cls'

PS1 = r'''param([string]$Mode = "apply", [string]$Game = "")
# 삼국지12 PK 코스트 모드(2014년판 San12PK CostMOD.exe) 규칙 스크립트(.cls) 대응 패치
#   apply  : 실행 파일에 규칙 엔진(SystemCLS.dll) 연결을 넣고, 엔진과 스크립트를 게임 폴더에 넣는다
#   revert : 실행 파일의 해당 구간만 원래 바이트로 되돌린다
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$data = Join-Path $here "data"
$exeName = "San12PK CostMOD.exe"
$exeSize = __SIZE__
function Stop-Msg($m) { Write-Host ""; Write-Host "중단: $m" -ForegroundColor Red; exit 1 }
function HexToBytes($s) { $b = New-Object byte[] ($s.Length / 2); for ($i = 0; $i -lt $b.Length; $i++) { $b[$i] = [Convert]::ToByte($s.Substring($i * 2, 2), 16) }; return ,$b }
function Same($buf, $off, $b) { for ($i = 0; $i -lt $b.Length; $i++) { if ($buf[$off + $i] -ne $b[$i]) { return $false } }; return $true }

if ($Game -eq "") {
    $up = Split-Path -Parent $here
    $up2 = ""
    if ($up) { $up2 = Split-Path -Parent $up }
    # 이 폴더는 맵 패치 묶음 안에 들어 있으므로 두 단계 위(게임 폴더 안에 묶음을 푼 경우)까지 본다
    $cands = @($up, $up2, $here, (Get-Location).Path, "C:\Program Files (x86)\Steam\steamapps\common\San12WPK",
               "D:\SteamLibrary\steamapps\common\San12WPK", "E:\SteamLibrary\steamapps\common\San12WPK",
               "C:\Program Files (x86)\TecmoKoei\San12PK", "C:\Program Files (x86)\TecmoKoei\San12", "C:\Program Files\TecmoKoei\San12")
    foreach ($c in $cands) {
        if ($c -and (Test-Path -LiteralPath (Join-Path $c $exeName))) { $Game = $c; break }
    }
}
if (($Game -eq "") -and ($Mode -eq "status")) { Write-Output "off"; exit 0 }
if ($Game -eq "") { $Game = Read-Host "게임 폴더 경로를 입력하세요 ($exeName 가 있는 폴더)" }
if (-not $Game) { Stop-Msg "게임 폴더를 찾지 못했습니다. 이 폴더를 게임 폴더 안에 넣고 다시 실행하거나, 경로를 입력해 주세요." }
$Game = $Game.Trim('"')
$exe = Join-Path $Game $exeName
if ($Mode -eq "status") {
    # 다른 적용기가 묻는 용도: 연결이 들어 있으면 on, 아니면 off 한 줄만 낸다
    $on = $false
    if (Test-Path -LiteralPath $exe) {
        $sb = [IO.File]::ReadAllBytes($exe)
        $p = ([IO.File]::ReadAllLines((Join-Path $data "cls.dat")) | Where-Object { $_.Trim() -ne "" })[0].Split(" ")
        $so = [Convert]::ToInt32($p[0], 16)
        if ($sb.Length -ge $exeSize) { $on = Same $sb $so (HexToBytes $p[2]) }
    }
    if ($on) { Write-Output "on" } else { Write-Output "off" }
    exit 0
}
if (-not (Test-Path -LiteralPath $exe)) { Stop-Msg "게임 폴더에서 $exeName 를 찾지 못했습니다: $Game" }
Write-Host "게임 폴더: $Game"

$buf = [IO.File]::ReadAllBytes($exe)
if ($buf.Length -lt $exeSize) { Stop-Msg "$exeName 의 크기가 대상 판(2014년판)과 다릅니다. 이 패치는 그 판 전용입니다." }

$runs = @()
foreach ($line in [IO.File]::ReadAllLines((Join-Path $data "cls.dat"))) {
    if ($line.Trim() -eq "") { continue }
    $p = $line.Split(" ")
    $runs += ,@([Convert]::ToInt32($p[0], 16), (HexToBytes $p[1]), (HexToBytes $p[2]))
}

# 구간마다 지금 상태를 본다: 원래 바이트 / 새 바이트 / 그 밖(다른 판이거나 다른 패치가 건드린 자리)
$nOld = 0; $nNew = 0
foreach ($r in $runs) {
    if (Same $buf $r[0] $r[1]) { $nOld++ }
    elseif (Same $buf $r[0] $r[2]) { $nNew++ }
    else { Stop-Msg ("실행 파일의 0x{0:x} 자리가 예상과 다릅니다. 대상 판이 아니거나 다른 패치가 같은 자리를 쓰고 있습니다. 아무것도 바꾸지 않았습니다." -f $r[0]) }
}

function Write-Exe($bytes) {
    try { [IO.File]::WriteAllBytes($exe, $bytes) }
    catch { Stop-Msg "실행 파일에 쓰지 못했습니다. 게임이 켜져 있으면 끄고 다시 실행하세요." }
}

if ($Mode -eq "apply") {
    if ($nOld -eq 0) { Write-Host "실행 파일: 이미 적용되어 있습니다." }
    else {
        $bak = $exe + ".precls"
        if (-not (Test-Path -LiteralPath $bak)) { Copy-Item -LiteralPath $exe -Destination $bak }
        foreach ($r in $runs) { [Array]::Copy($r[2], 0, $buf, $r[0], $r[2].Length) }
        Write-Exe $buf
        Write-Host "실행 파일: 적용했습니다. (적용 전 사본: $exeName.precls)"
    }
    $dll = Join-Path $Game "SystemCLS.dll"
    if (Test-Path -LiteralPath $dll) { Write-Host "SystemCLS.dll: 이미 있어서 그대로 둡니다." }
    else { Copy-Item -LiteralPath (Join-Path $data "SystemCLS.dll") -Destination $dll; Write-Host "SystemCLS.dll: 넣었습니다." }
    $dir = Join-Path $Game "rules\CLS\Scenario0"
    if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $have = @(Get-ChildItem -LiteralPath $dir -Filter "*.cls")
    if ($have.Count -gt 0) { Write-Host ("스크립트: 이미 {0}개 있어서 그대로 둡니다. ({1})" -f $have.Count, (($have | % { $_.Name }) -join ", ")) }
    else { Copy-Item -LiteralPath (Join-Path $data "__CLS__") -Destination (Join-Path $dir "__CLS__"); Write-Host "스크립트: 포로보물몰수를 넣었습니다." }
    Write-Host ""
    Write-Host "끝났습니다." -ForegroundColor Green
}
elseif ($Mode -eq "revert") {
    if ($nNew -eq 0) { Write-Host "실행 파일: 적용되어 있지 않습니다. 바꿀 것이 없습니다." }
    else {
        foreach ($r in $runs) { [Array]::Copy($r[1], 0, $buf, $r[0], $r[1].Length) }
        Write-Exe $buf
        Write-Host "실행 파일: 되돌렸습니다."
    }
    Write-Host "SystemCLS.dll 과 rules\CLS 의 스크립트는 그대로 둡니다(연결이 없으면 게임이 읽지 않습니다)."
    Write-Host ""
    Write-Host "끝났습니다." -ForegroundColor Green
}
else { Stop-Msg "알 수 없는 동작: $Mode (apply 또는 revert)" }
'''

README = '''삼국지12 PK 코스트 모드 — 규칙 스크립트(.cls) 대응 패치 (시험판)
====================================================================

무엇인가
  2014년판 「San12PK CostMOD.exe」는 rules\\CLS 폴더의 스크립트(.cls)를 읽지 못합니다.
  스크립트를 돌리는 규칙 엔진(SystemCLS.dll)을 불러오는 부분이 그 판에는 없기 때문입니다.
  이 패치는 그 연결을 실행 파일에 넣어, 「포로보물몰수」 같은 스크립트가 돌아가게 합니다.

  같이 들어 있는 스크립트 「포로보물몰수」가 하는 일:
    매달 초에, 포로 신분인 무장이 가진 보물을 그 포로를 가둔 세력의 군주에게 넘깁니다.
    (잡은 직후가 아니라 다음 달 초에 넘어갑니다.)

대상
  San12PK CostMOD.exe (2014년판) 한 가지. 맵 변경 패치가 적용된 상태여도 됩니다.
  다른 판이면 적용기가 알아서 멈추고 아무것도 바꾸지 않습니다.

적용
  맵 변경 패치(v0.41 이상)의 「적용.bat」이 이 패치도 같이 넣습니다. 보통은 따로 할 일이 없습니다.
  이 패치만 넣으려면:
  1. 게임을 끕니다.
  2. 이 폴더의 「적용.bat」을 실행합니다. 게임 폴더를 못 찾으면 경로를 물어봅니다.
     (묶음을 게임 폴더 안에 풀어 두면 자동으로 찾습니다.)
  끝에 「실행 파일: 적용했습니다」(또는 「이미 적용되어 있습니다」)가 나와야 들어간 것입니다.
  하는 일:
    - 실행 파일에 연결을 넣습니다. 적용 전 실행 파일을 「San12PK CostMOD.exe.precls」로 남깁니다.
    - 게임 폴더에 SystemCLS.dll 이 없으면 넣습니다.
    - rules\\CLS\\Scenario0 에 스크립트가 하나도 없으면 포로보물몰수를 넣습니다.

되돌리기
  「되돌리기.bat」을 실행합니다. 실행 파일에서 이 패치가 바꾼 자리만 원래대로 돌립니다.
  SystemCLS.dll 과 스크립트 파일은 남겨 둡니다(연결이 없으면 게임이 읽지 않습니다).

맵 변경 패치와 같이 쓸 때
  맵 변경 패치(v0.41 이상)의 「적용.bat」은 2014년판 실행 파일이 있으면 이 패치를 같이 넣습니다.
  맵 변경 패치의 「되돌리기.bat」은 이 패치가 들어 있었으면 그대로 남겨 둡니다.
  이 패치를 빼고 맵 변경만 쓰려면: 이 「스크립트대응」 폴더를 지운 뒤 맵 변경 패치를 다시 적용하세요.
  둘 다 빼려면: 이 패치의 「되돌리기.bat」 → 맵 변경 패치의 「되돌리기.bat」 순서로.

잘 안 될 때
  - 보물은 포로로 잡은 직후가 아니라 «다음 달 초»에 넘어갑니다.
  - 게임을 「San12PK CostMOD.exe」로 실행해야 합니다. 다른 실행 파일(San12PK.exe 등)에는 들어가지 않습니다.
  - 게임 폴더에 SystemCLS.dll 과 rules\\CLS\\Scenario0\\*.cls 가 있는지 확인하세요.
  - 「적용.bat」을 다시 실행해 나오는 글을 그대로 알려 주세요.

게임 안에서 확인한 것
  - 게임이 켜지고 규칙 엔진이 올라옴
  - 포로가 가진 보물이 다음 달 초에 넘어옴
  - 저장·불러오기
  - 전투 한 판
  한 번의 플레이에서 본 것입니다. 오래 진행했을 때의 안정성은 아직 확인하지 못했습니다.

안 되는 것
  스크립트를 거는 시점 가운데 아래는 이 판에서 동작하지 않습니다(연결을 옮기지 않았습니다).
    - 평시
    - 보통공격·특수공격·전법의 피해 계산 전/후
  전투 중 피해량을 바꾸는 종류의 스크립트는 넣어도 먹지 않습니다.
  되는 시점: 전장진입·전장탈출, 전법발동시, 전법효과 전/후, 배치로딩후, 세력회합, 월초.

문제가 생기면
  「되돌리기.bat」으로 돌린 뒤, 어느 화면에서 무엇을 하다가 그랬는지 알려 주세요.

들어 있는 것
  적용.bat / 되돌리기.bat / patch.ps1
  data\\cls.dat        실행 파일에서 바꿀 자리 (__NRUN__곳, __NBYTE__바이트)
  data\\SystemCLS.dll  규칙 엔진 (와룡패치에 들어 있는 것)
  data\\__CLS__
'''

def build(out):
    out = os.path.abspath(out); data = os.path.join(out, 'data')
    os.makedirs(data, exist_ok=True)
    z = open(C.ZP, 'rb').read(); m = open(C.MP, 'rb').read()
    ops = sorted((o, b) for o, b, _ in C.plan(z, m, bytearray(m)))
    runs = []                                            # 이어진 바이트는 한 구간으로
    for o, b in ops:
        if runs and runs[-1][0] + len(runs[-1][1]) == o: runs[-1][1] += b
        else: runs.append([o, bytearray(b)])
    with open(os.path.join(data, 'cls.dat'), 'w', newline='\r\n') as f:
        for o, b in runs:
            assert z[o:o + len(b)] == b and m[o:o + len(b)] != b
            f.write('%x %s %s\n' % (o, m[o:o + len(b)].hex(), bytes(b).hex()))
    nb = sum(len(b) for _, b in runs)
    shutil.copyfile(os.path.join(STEAM, 'SystemCLS.dll'), os.path.join(data, 'SystemCLS.dll'))
    shutil.copyfile(os.path.join(STEAM, 'rules/CLS/Scenario0', CLS), os.path.join(data, CLS))
    ps = PS1.replace('__SIZE__', str(len(m))).replace('__CLS__', CLS)
    open(os.path.join(out, 'patch.ps1'), 'w', encoding='utf-8-sig', newline='\r\n').write(ps)
    for name, mode in (('적용.bat', 'apply'), ('되돌리기.bat', 'revert')):
        open(os.path.join(out, name), 'w', encoding='ascii', newline='\r\n').write(
            '@echo off\npowershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0patch.ps1" ' + mode + '\necho.\npause\n')
    rd = README.replace('__NRUN__', str(len(runs))).replace('__NBYTE__', str(nb)).replace('__CLS__', CLS)
    open(os.path.join(out, '읽어주세요.txt'), 'w', encoding='utf-8-sig', newline='\r\n').write(rd)
    print('구간 %d개, %d바이트 →' % (len(runs), nb), out)
    for n in sorted(os.listdir(data)):
        p = os.path.join(data, n); print('  data/%s %d %s' % (n, os.path.getsize(p), hashlib.sha1(open(p, 'rb').read()).hexdigest()[:12]))

if __name__ == '__main__':
    build(sys.argv[1])
