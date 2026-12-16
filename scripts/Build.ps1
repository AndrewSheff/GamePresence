[CmdletBinding()]
param([switch]$Offline)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath "$PSScriptRoot\..").Path
& "$PSScriptRoot\Restore-Artwork.ps1" -Offline:$Offline
$msbuild = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe'
if (!(Test-Path -LiteralPath $msbuild)) {
    $msbuild = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\MSBuild.exe'
}
& $msbuild "$root\GamePresence.csproj" /nologo /v:minimal /t:Rebuild /p:Configuration=Release /p:TreatWarningsAsErrors=true
if ($LASTEXITCODE -ne 0) { throw 'Build failed. Check the .NET Framework 4.7.2 targeting pack and close any running copy in bin\Release.' }
Get-FileHash -LiteralPath "$root\bin\Release\GamePresence.exe" -Algorithm SHA256
