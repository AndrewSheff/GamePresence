[CmdletBinding()]
param([string]$Exe)
$ErrorActionPreference = 'Stop'
if (!$Exe) { $Exe = Join-Path $PSScriptRoot '..\bin\Release\GamePresence.exe' }
$target = (Resolve-Path -LiteralPath $Exe).Path
foreach ($test in 'Performance','Localization','AutoDetection','DotaOptions','DotaCard','Fortnite','SiegeReplay','Cyberpunk','Stardew','DiscordSession','Preview') {
    $arguments = @('-NoProfile','-STA','-NonInteractive','-File',"$PSScriptRoot\..\tests\$test.ps1",$target)
    & powershell.exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$test failed" }
    if ($test -eq 'Preview') {
        & powershell.exe @arguments -Language en
        if ($LASTEXITCODE -ne 0) { throw 'English preview failed' }
    }
}
