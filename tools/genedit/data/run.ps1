param([string]$Game = "")
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$mark = "PK\Scenario\Scenario0.dat"
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

function Show-Msg([string]$text) { [void][System.Windows.Forms.MessageBox]::Show($text, "삼국지12 PK 편집기") }

function Find-Game {
    if ($Game -ne "") { return $Game }
    $saved = Join-Path $here "folder.txt"
    if (Test-Path -LiteralPath $saved) {
        $p = Get-Content -LiteralPath $saved -Encoding UTF8 | Select-Object -First 1
        if ($p -and (Test-Path -LiteralPath (Join-Path $p $mark))) { return $p }
    }
    $d = $here
    for ($i = 0; $i -lt 4; $i++) {
        $d = Split-Path -Parent $d
        if (-not $d) { break }
        if (Test-Path -LiteralPath (Join-Path $d $mark)) { return $d }
    }
    foreach ($p in @("C:\Program Files (x86)\Steam\steamapps\common\San12WPK", "D:\SteamLibrary\steamapps\common\San12WPK", "E:\SteamLibrary\steamapps\common\San12WPK")) {
        if (Test-Path -LiteralPath (Join-Path $p $mark)) { return $p }
    }
    while ($true) {
        $dlg = New-Object System.Windows.Forms.FolderBrowserDialog
        $dlg.Description = "삼국지12 PK 게임 폴더를 골라 주세요. (취소하면 얼굴 그림과 시나리오 목록 없이 엽니다)"
        $dlg.ShowNewFolderButton = $false
        if ($dlg.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) { return $null }
        if (Test-Path -LiteralPath (Join-Path $dlg.SelectedPath $mark)) {
            try { Set-Content -LiteralPath $saved -Value $dlg.SelectedPath -Encoding UTF8 -ErrorAction Stop } catch {}
            return $dlg.SelectedPath
        }
        Show-Msg "그 폴더에는 PK 시나리오가 없습니다. 게임이 설치된 폴더를 골라 주세요."
    }
}

try {
    $refs = "System.Windows.Forms", "System.Drawing", "System.Core"
    Add-Type -Path (Join-Path $here "core.cs"), (Join-Path $here "core2.cs"), (Join-Path $here "core3.cs"), (Join-Path $here "core4.cs"), (Join-Path $here "core5.cs"), (Join-Path $here "core6.cs"), (Join-Path $here "core7.cs"), (Join-Path $here "core8.cs"), (Join-Path $here "ui.cs"), (Join-Path $here "ui2.cs"), (Join-Path $here "ui3.cs"), (Join-Path $here "ui4.cs"), (Join-Path $here "ui5.cs"), (Join-Path $here "ui6.cs"), (Join-Path $here "ui7.cs"), (Join-Path $here "ui8.cs"), (Join-Path $here "ui9.cs"), (Join-Path $here "ui10.cs"), (Join-Path $here "ui11.cs") -ReferencedAssemblies $refs -WarningAction SilentlyContinue
    $dir = Find-Game
    if ($dir) { $g = [string]$dir } else { $g = [NullString]::Value }
    [GenEdit.Shell]::Run($g, $here, (Join-Path (Split-Path -Parent $here) "백업"))
} catch {
    Show-Msg ("프로그램을 시작하지 못했습니다.`n`n" + $_.Exception.Message)
    exit 1
}
