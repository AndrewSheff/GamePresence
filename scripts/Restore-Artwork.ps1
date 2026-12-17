# Windows PowerShell 5.1. Only public image files from the checked-in manifest.
[CmdletBinding()]
param([switch]$Offline)
$ErrorActionPreference = 'Stop'
$assets = (Resolve-Path -LiteralPath "$PSScriptRoot\..\assets").Path
$logos = @{
    'cyberpunk.jpg' = '6897c3848f3e0350d512f59d5bae174a1e3739f9'
    'dota2.jpg' = '48eb825bb93787945065b460bdc109e395384ebf'
    'cs2.jpg' = '8dbc71957312bbd3baea65848b545be9eae2a355'
    'siege.jpg' = '624745d333ac54aedb1ee911013e2edb7722550e'
}
function Get-ArtworkUrl([string]$file) {
    if ($file -cmatch '^stardew/(?:farm-[0-3][0-3]|day-[0-58])\.png$') {
        return 'https://raw.githubusercontent.com/AndrewSheff/GamePresence/532bbb0badd30c330da944728be2dd45a73b052b/assets/' + $file
    }
    if ($logos.ContainsKey($file)) {
        return 'https://avatars.akamai.steamstatic.com/' + $logos[$file] + '_full.jpg'
    }
    if ($file -cmatch '^cyberpunk/(?:event-[a-z]+|build-(?:v|[0-4]{1,2}))\.png$') {
        return 'https://raw.githubusercontent.com/AndrewSheff/GamePresence/e1a09b036d76e37e0ed28eee980ad4ba70e3f15d/assets/' + $file
    }
    if ($file -cmatch '^heroes/([a-z0-9_]+\.png)$') {
        return 'https://cdn.steamstatic.com/apps/dota2/images/dota_react/heroes/icons/' + $Matches[1]
    }
    if ($file -cmatch '^maps/(map_icon_[a-z0-9_]+\.png)$') {
        return 'https://raw.githubusercontent.com/vgalisson/csgo-map-icons/62aea83e8533a7d22328ca69/256x256/' + $Matches[1]
    }
    if ($file -cmatch '^maps/([a-z0-9_]+\.png)$') {
        return 'https://raw.githubusercontent.com/MurkyYT/cs2-map-icons/4c79f4a9e1502c138102cedf30cbe40430764d7d/images/' + $Matches[1]
    }
    throw "Unknown artwork path $file"
}

$missing = @()
$known = @{}
foreach ($line in Get-Content -LiteralPath "$assets\artwork.sha256") {
    if ($line -cnotmatch '^([0-9a-f]{64})  (\S+)$') { throw 'Malformed artwork checksum' }
    $hash = $Matches[1]
    $file = $Matches[2]
    $url = Get-ArtworkUrl $file
    $path = Join-Path $assets $file
    $known.Add($path, $true)
    if (Test-Path -LiteralPath $path -PathType Leaf) {
        if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $hash) {
            throw "Local artwork has changed. Check $file before replacing it."
        }
    } else {
        $missing += [pscustomobject]@{ File = $file; Path = $path; Hash = $hash; Url = $url }
    }
}
foreach ($group in 'heroes','maps','cyberpunk','stardew') {
    $dir = Join-Path $assets $group
    if (!(Test-Path -LiteralPath $dir)) { continue }
    foreach ($extra in Get-ChildItem -LiteralPath $dir -Filter '*.png' -File) {
        if (!$known.ContainsKey($extra.FullName)) { throw "Unlisted artwork $($extra.Name)" }
    }
}
if (!$missing.Count) { Write-Host "Verified $($known.Count) local images."; return }
if ($Offline) { throw "Missing $($missing.Count) images. Run scripts\Restore-Artwork.ps1 online once." }

Add-Type -AssemblyName System.Net.Http
$client = [Net.Http.HttpClient]::new()
$client.Timeout = [TimeSpan]::FromSeconds(30)
$client.MaxResponseContentBufferSize = 1MB
$sha = [Security.Cryptography.SHA256]::Create()
try {
    Write-Host "Restoring $($missing.Count) images from Steam and GitHub..."
    for ($i = 0; $i -lt $missing.Count; $i += 6) {
        $batch = $missing[$i..([Math]::Min($i+5, $missing.Count-1))]
        $jobs = foreach ($item in $batch) {
            [pscustomobject]@{ Item = $item; Task = $client.GetByteArrayAsync($item.Url) }
        }
        foreach ($job in $jobs) {
            $item = $job.Item
            for ($attempt = 1; ; ++$attempt) {
                try { $bytes = $job.Task.GetAwaiter().GetResult(); break }
                catch {
                    if ($attempt -ge 3) { throw "Could not restore $($item.File). $($_.Exception.Message)" }
                    Start-Sleep -Seconds $attempt
                    $job.Task = $client.GetByteArrayAsync($item.Url)
                }
            }
            $actual = [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-', '')
            if ($actual -ne $item.Hash) { throw "Unexpected SHA-256 for $($item.File). Review the source." }
            $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($item.Path))
            $stream = [IO.File]::Open($item.Path, 'CreateNew', 'Write', 'None')
            try { $stream.Write($bytes, 0, $bytes.Length) } finally { $stream.Dispose() }
        }
    }
    Write-Host "Verified $($known.Count) images."
} finally { $client.Dispose(); $sha.Dispose() }
