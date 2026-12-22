param([string]$Game = "", [string]$Shot = "", [string]$CropSrc = "")
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$name = "resfiles_addkao20_pk.bin"
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

function Show-Msg([string]$text) {
    [void][System.Windows.Forms.MessageBox]::Show($text, "발탁무장 얼굴 편집기")
}

function Find-Game {
    if ($Game -ne "") { return $Game }
    $saved = Join-Path $here "folder.txt"
    if (Test-Path -LiteralPath $saved) {
        $p = (Get-Content -LiteralPath $saved -Encoding UTF8 | Select-Object -First 1)
        if ($p -and (Test-Path -LiteralPath (Join-Path $p $name))) { return $p }
    }
    $d = $here
    for ($i = 0; $i -lt 4; $i++) {
        $d = Split-Path -Parent $d
        if (-not $d) { break }
        if (Test-Path -LiteralPath (Join-Path $d $name)) { return $d }
    }
    foreach ($p in @("C:\Program Files (x86)\Steam\steamapps\common\San12WPK", "D:\SteamLibrary\steamapps\common\San12WPK", "E:\SteamLibrary\steamapps\common\San12WPK")) {
        if (Test-Path -LiteralPath (Join-Path $p $name)) { return $p }
    }
    while ($true) {
        $dlg = New-Object System.Windows.Forms.FolderBrowserDialog
        $dlg.Description = "삼국지12 PK 게임 폴더를 골라 주세요 ($name 이 있는 폴더)"
        $dlg.ShowNewFolderButton = $false
        if ($dlg.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) { return $null }
        if (Test-Path -LiteralPath (Join-Path $dlg.SelectedPath $name)) {
            Set-Content -LiteralPath $saved -Value $dlg.SelectedPath -Encoding UTF8
            return $dlg.SelectedPath
        }
        Show-Msg "그 폴더에는 $name 이 없습니다. 게임이 설치된 폴더를 골라 주세요."
    }
}

try {
    $src = Get-Content -LiteralPath (Join-Path $here "facetool.cs") -Raw -Encoding UTF8
    Add-Type -TypeDefinition $src -ReferencedAssemblies System.Windows.Forms, System.Drawing -WarningAction SilentlyContinue
} catch {
    Show-Msg ("프로그램을 준비하지 못했습니다.`n`n" + $_.Exception.Message)
    exit 1
}

$dir = Find-Game
if (-not $dir) { exit 0 }
$file = Join-Path $dir $name
if ($Shot -ne "") {
    if ($CropSrc -eq "") { $c = $null } else { $c = $CropSrc }
    [FaceTool.MainForm]::Shot($file, $Shot, $c)
} else {
    [FaceTool.MainForm]::Run($file)
}
