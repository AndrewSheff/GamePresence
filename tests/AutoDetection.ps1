# Windows PowerShell 5.1. Run against a build with automatic game detection.
param([string]$Exe = "$PSScriptRoot\..\bin\Release\GamePresence.exe")
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe).Path)
$monitorType = $assembly.GetType('GamePresence.GameMonitor', $true)
$activityType = $assembly.GetType('GamePresence.GameActivity', $true)
$reportType = $assembly.GetType('GamePresence.GameReport', $true)
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$static = [Reflection.BindingFlags]'Static,NonPublic'
$consider = $monitorType.GetMethod('Consider', $static)
$games = 'cs2', 'dota2', 'csgo'
foreach ($game in $games) {
    $existing = $null
    if ([Threading.Mutex]::TryOpenExisting("Local\GamePresence.GSI.$game", [ref]$existing)) {
        $existing.Dispose()
        throw "GamePresence already owns $game. Test skipped to leave the running session alone."
    }
}

function Assert-Condition($condition, $message) {
    if (!$condition) { throw $message }
}

function Read-Field($item, $name) {
    return ,$item.GetType().GetField($name, $instance).GetValue($item)
}

# The monitor runs on a worker without a PowerShell runspace. Hold the first
# report while posting synthetic data so another poll cannot clear it.
if (!('SyntheticGameProbe`2' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Threading;
public sealed class SyntheticGameProbe<TGame, TReport> : IProgress<TReport>, IDisposable
{
    public readonly Dictionary<string, string> Roots = new Dictionary<string, string>();
    public TGame Siege;
    public Func<TGame> ReadSiege { get { return () => Siege; } }
    public Func<string, string, string> FindRoot
    {
        get { return (game, manual) => string.IsNullOrEmpty(manual) ? Roots[game] : null; }
    }
    public readonly ManualResetEventSlim Ready = new ManualResetEventSlim();
    public readonly ManualResetEventSlim Release = new ManualResetEventSlim();
    public TReport First;
    public void Report(TReport report)
    {
        First = report;
        Ready.Set();
        if (!Release.Wait(30000)) throw new TimeoutException("Test stalled while reading the report.");
    }
    public void Dispose() { Ready.Dispose(); Release.Dispose(); }
}
'@
}
$openProbe = [type]'SyntheticGameProbe`2'
$probeType = $openProbe.MakeGenericType($activityType, $reportType)

function Invoke-TestMonitor([scriptblock]$check, $manualDota = $null) {
    $probe = [Activator]::CreateInstance($probeType)
    $probe.Siege = [Activator]::CreateInstance($activityType, $true)
    $probe.Siege.GameId = 'r6siege'
    $probe.Siege.State = 'Synthetic round'
    foreach ($game in $games) { $probe.Roots.Add($game, $roots[$game]) }
    $monitor = $monitorType.GetConstructors($instance)[0].Invoke(@(
        $null, $null, $manualDota, $probe.ReadSiege, $probe.FindRoot, $null, $null,
        [Activator]::CreateInstance($assembly.GetType('GamePresence.DotaCardOptions'))
    ))
    $monitorType.GetMethod('Start', $instance).Invoke($monitor, @(,$probe))
    try {
        Assert-Condition ($probe.Ready.Wait(5000)) 'No initial game report'
        & $check $probe.First (Read-Field $monitor sources)
    } finally {
        $probe.Release.Set()
        $stopped = $monitorType.GetMethod('StopAsync', $instance).Invoke($monitor, @())
        Assert-Condition ($stopped.Wait(5000)) 'Monitor failed to stop'
        $probe.Dispose()
    }
    $serverType = $assembly.GetType('GamePresence.LoopbackGsiServer')
    Assert-Condition ($null -eq $serverType.GetField('shared', $static).GetValue($null)) 'Listener remained registered'
}

function Read-Endpoint($game, $source) {
    $config = [IO.File]::ReadAllText($files[$game])
    $uri = [regex]::Match($config, '"uri" "(http://127\.0\.0\.1:\d+/gsi/[a-z0-9]+)"').Groups[1].Value
    $token = [regex]::Match($config, '"token" "([0-9a-f]{32})"').Groups[1].Value
    $listener = Read-Field (Read-Field $source server) listener
    $port = $listener.LocalEndpoint.Port
    Assert-Condition ($listener.LocalEndpoint.Address.Equals([Net.IPAddress]::Loopback)) 'Listener is not loopback-only'
    $route = if ($game -eq 'dota2') { 'dota' } else { $game }
    Assert-Condition ($token -and $uri -ceq "http://127.0.0.1:$port/gsi/$route") "Bad endpoint for $game"
    return @{ Uri = $uri; Token = $token; Port = $port }
}

function Send-GameState($endpoint, $fixture, $token, $expected = 200, $age = 0, $extraKills = 0) {
    $payload = Get-Content -Raw -LiteralPath "$PSScriptRoot\fixtures\$fixture.json" | ConvertFrom-Json
    if ($extraKills) {
        $payload.map.clock_time += 5
        $payload.player.kills += $extraKills
        $payload.map.radiant_score += $extraKills
    }
    Add-Member -InputObject $payload -NotePropertyName auth -NotePropertyValue @{ token = $token }
    Add-Member -InputObject $payload.provider -NotePropertyName timestamp -NotePropertyValue ([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() - $age)
    $bytes = [Text.Encoding]::UTF8.GetBytes(($payload | ConvertTo-Json -Depth 10 -Compress))
    $request = [Net.HttpWebRequest]::CreateHttp($endpoint.Uri)
    $request.Proxy = $null
    $request.AllowAutoRedirect = $false
    $request.Method = 'POST'
    $request.Timeout = $request.ReadWriteTimeout = 3000
    $request.ContentType = 'application/json'
    $request.ContentLength = $bytes.Length
    $stream = $request.GetRequestStream()
    try { $stream.Write($bytes, 0, $bytes.Length) } finally { $stream.Dispose() }
    try { $response = $request.GetResponse() }
    catch [Net.WebException] {
        if (!$_.Exception.Response) { throw }
        $response = $_.Exception.Response
    }
    try { Assert-Condition ([int]$response.StatusCode -eq $expected) "$fixture returned HTTP $([int]$response.StatusCode)" }
    finally { $response.Dispose() }
}

$project = (Resolve-Path -LiteralPath "$PSScriptRoot\..").Path
$parent = $project
foreach ($folder in 'obj', 'auto-test') {
    $parent = [IO.Directory]::CreateDirectory((Join-Path $parent $folder)).FullName
    if ((Get-Item -LiteralPath $parent).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'Refusing a redirected test directory'
    }
}
$run = Join-Path $parent ([guid]::NewGuid().ToString('N'))
$roots = @{ cs2 = "$run\Counter Strike"; csgo = "$run\Counter Strike"; dota2 = "$run\Dota 2" }
$paths = @{ cs2 = 'game\csgo\cfg'; csgo = 'csgo\cfg'; dota2 = 'game\dota\cfg' }
$files = @{}
$endpoints = @{}
try {
    foreach ($game in $games) {
        $cfg = [IO.Directory]::CreateDirectory((Join-Path $roots[$game] $paths[$game])).FullName
        if ($game -eq 'dota2') { $cfg = Join-Path $cfg 'gamestate_integration' }
        $files[$game] = Join-Path $cfg 'gamestate_integration_gamepresence.cfg'
    }
    Invoke-TestMonitor {
        param($report, $sources)
        $ready = Read-Field $report Ready
        Assert-Condition ($ready.SetEquals([string[]]$games)) 'Not all installed sources were prepared'
        Assert-Condition (!(Read-Field $report Activity).IsInMatch) 'Detected a match before telemetry'
        Assert-Condition ((Read-Field $report DotaRoot) -eq $roots.dota2) 'Unexpected Dota installation'
        foreach ($game in $games) { $endpoints[$game] = Read-Endpoint $game $sources[$game] }
        Assert-Condition (@($endpoints.Values.Port | Sort-Object -Unique).Count -eq 1) 'GSI ports differ'
        Assert-Condition (($endpoints.Values.Token | Sort-Object -Unique).Count -eq 3) 'GSI secrets shared between games'
        Send-GameState $endpoints.dota2 dota-in-match $endpoints.cs2.Token 403
        Send-GameState $endpoints.dota2 cs2-local-player $endpoints.dota2.Token 400
        Send-GameState $endpoints.dota2 dota-in-match $endpoints.dota2.Token -age 120
        Assert-Condition ($null -eq (Read-Field $sources['dota2'] snapshot)) 'Accepted stale or mismatched telemetry'
        Send-GameState $endpoints.dota2 dota-in-match $endpoints.dota2.Token
        Send-GameState $endpoints.cs2 cs2-local-player $endpoints.cs2.Token
        Send-GameState $endpoints.csgo cs2-spectating-other $endpoints.csgo.Token
        $dota = Read-Field $sources['dota2'] snapshot
        $cs = Read-Field $sources['cs2'] snapshot
        $legacy = Read-Field $sources['csgo'] snapshot
        Assert-Condition ($dota.IsInMatch -and $dota.Details -match 'Puck.*16' -and $dota.State -match '7/2/9.*24:38') 'Wrong Dota activity'
        $score = 'CT 8' + [char]0x2013 + '6 T'
        Assert-Condition ($cs.IsInMatch -and $cs.Details -match 'Mirage' -and $cs.State -like "14/9/3*$score") 'Wrong CS2 activity'
        Assert-Condition ($legacy.GameId -eq 'csgo' -and $legacy.State -eq $score) 'Published another player stats'

        Send-GameState $endpoints.cs2 cs2-spectating-other $endpoints.cs2.Token
        Assert-Condition ([object]::ReferenceEquals($cs, (Read-Field $sources.cs2 snapshot))) 'Camera switch churned the activity'
        Send-GameState $endpoints.csgo cs2-local-player $endpoints.csgo.Token -age 120
        Send-GameState $endpoints.csgo cs2-spectating-other $endpoints.csgo.Token
        Assert-Condition ((Read-Field $sources.csgo snapshot).State -eq $score) 'Stale local frame seeded the cache'
        # Simulate a telemetry gap between callbacks without sleeping or sending a real game event.
        $source = $sources.cs2
        $source.GetType().GetField('lastProviderTime', $instance).SetValue($source, [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() - 30)
        Send-GameState $endpoints.cs2 cs2-spectating-other $endpoints.cs2.Token
        Assert-Condition ((Read-Field $source snapshot).State -eq $score) 'Local stats survived a telemetry gap'
        $readProcess = $source.GetType().GetMethod('ActivityForProcess', $instance)
        $started = [DateTimeOffset]::UtcNow.AddHours(-1)
        $null = $readProcess.Invoke($source, @(111, $started, $null))
        Send-GameState $endpoints.cs2 cs2-local-player $endpoints.cs2.Token
        $before = $readProcess.Invoke($source, @(111, $started, $null))
        Assert-Condition ($before.State -eq $cs.State) 'Missing stats before process restart'
        $null = $readProcess.Invoke($source, @(222, $started, $null))
        Send-GameState $endpoints.cs2 cs2-spectating-other $endpoints.cs2.Token
        Assert-Condition ((Read-Field $source snapshot).State -eq $score) 'Local stats survived a process restart'

        $source = $sources.dota2
        $endpoint = $endpoints.dota2
        $first = $readProcess.Invoke($source, @(333, $started, $null))
        Send-GameState $endpoint dota-in-match $endpoint.Token -extraKills 2
        $burst = $readProcess.Invoke($source, @(333, $started, $null))
        Assert-Condition ($burst.Details -match '×2$' -and $burst.StartedAt -eq $first.StartedAt) 'Dota moment or timer failed'
        Send-GameState $endpoint dota-in-match $endpoint.Token -age 100
        Assert-Condition ((Read-Field $source snapshot).Details -match '×2$') 'Expired packet changed Dota moment'
        $source.GetType().GetField('lastProviderTime', $instance).SetValue($source, [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() - 30)
        Send-GameState $endpoint dota-in-match $endpoint.Token -extraKills 4
        Assert-Condition ((Read-Field $source snapshot).Details -notmatch '×') 'Dota moment survived a telemetry gap'
        $null = $readProcess.Invoke($source, @(444, $started, $null))
        Send-GameState $endpoint dota-in-match $endpoint.Token -extraKills 6
        Assert-Condition ((Read-Field $source snapshot).Details -notmatch '×') 'Dota moment survived a process restart'

        $idle = [Activator]::CreateInstance($activityType, $true)
        $idle.GameId = 'r6siege'
        $choice = [Activator]::CreateInstance($reportType, $true)
        $consider.Invoke($null, @($choice, $idle, $null, 'r6siege'))
        $save = [Activator]::CreateInstance($activityType, $true)
        $save.GameId = 'cyberpunk'
        $save.IsSnapshot = $true
        $consider.Invoke($null, @($choice, $save, $null, 'r6siege'))
        Assert-Condition ((Read-Field $choice Activity) -eq $save) 'An idle game displaced a fresh save'
        $consider.Invoke($null, @($choice, $cs, $null, 'r6siege'))
        $consider.Invoke($null, @($choice, $save, $null, 'cyberpunk'))
        Assert-Condition ((Read-Field $choice Activity) -eq $cs) 'Match did not take priority over a save'
        foreach ($candidate in @($dota, $idle, $cs)) {
            $consider.Invoke($null, @($choice, $candidate, $candidate.GameId, 'dota2'))
        }
        Assert-Condition ((Read-Field $choice Activity) -eq $dota -and (Read-Field $choice Hint) -eq 'dota2') 'Unstable selection'
        $consider.Invoke($null, @($choice, $idle, $null, 'r6siege'))
        Assert-Condition ((Read-Field $choice Activity) -eq $dota) 'A running game displaced a match'
    }
    $listeners = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
    $endpoint = [Net.IPEndPoint]::new([Net.IPAddress]::Loopback, $endpoints.cs2.Port)
    Assert-Condition ($listeners -notcontains $endpoint) 'GSI port still listening after shutdown'
    'PASS: shared loopback listener, separate routes, auth, freshness, adapters and game priority'

    [IO.File]::WriteAllText($files.dota2, 'Other tool')
    Invoke-TestMonitor {
        param($report, $sources)
        Assert-Condition ((Read-Field $report Problems).ContainsKey('dota2')) 'Missed foreign config'
        Assert-Condition ([IO.File]::ReadAllText($files.dota2) -ceq 'Other tool') 'Replaced foreign config'
        Assert-Condition ($sources.Count -eq 2) 'A failed game disabled working sources'
        $retry = Read-Endpoint cs2 $sources['cs2']
        Assert-Condition ($retry.Token -ceq $endpoints.cs2.Token) 'Lost saved config on restart'
        Send-GameState $retry cs2-local-player $retry.Token
    }
    [IO.File]::Delete($files.dota2)
    Invoke-TestMonitor -manualDota "$run\missing" -check {
        param($report, $sources)
        Assert-Condition ((Read-Field $report Problems).ContainsKey('dota2')) 'Missing manual path went unnoticed'
        Assert-Condition (!$sources.ContainsKey('dota2') -and ![IO.File]::Exists($files.dota2)) 'Wrong game folder after manual selection'
    }
    'PASS: shutdown, restart, foreign config protection, invalid manual folder and partial operation'
} finally {
    if (Test-Path -LiteralPath $run) {
        $target = (Resolve-Path -LiteralPath $run).Path
        if ((Split-Path -Parent $target) -eq $parent -and (Split-Path -Leaf $target) -match '^[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $target -Recurse
        }
    }
}
