# Run against the Release build with Windows PowerShell.
param([string]$Exe = "$PSScriptRoot\..\bin\Release\GamePresence.exe")
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe).Path)
$assembly.GetType('GamePresence.Strings').GetMethod('Use',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@('ru'))
$feed = [Activator]::CreateInstance($assembly.GetType('GamePresence.SiegeReplayFeed'), $true)
$latest = $feed.GetType().GetMethod('Latest', [Reflection.BindingFlags]'Instance,NonPublic')
$now = [DateTimeOffset]::UtcNow
$started = $now.AddHours(-1)
$root = Join-Path ([IO.Path]::GetTempPath()) ('GamePresenceTest-' + [guid]::NewGuid().ToString('N'))
$match = 'Match-2026-01-01_10-00-00-321'
$folder = [IO.Directory]::CreateDirectory((Join-Path $root $match)).FullName

function Write-String($writer, [string]$value) {
    $bytes = [Text.Encoding]::UTF8.GetBytes($value)
    $writer.Write([long]$bytes.Length)
    $writer.Write($bytes)
}

function Write-Round([string]$file, [string]$recorder = '101', [bool]$hasFinalScore = $true) {
    # The globals may appear between players. The last player is on the opposite team.
    $pairs = @(
        'playerid','101','team','1','profileid','A','rolename','VIGIL',
        'matchtype','2','gamemodeid','327933806','recordingplayerid',$recorder,'recordingprofileid','A',
        'startingteamscore0','0','startingteamscore1','1','starttime',[string]$now.AddMinutes(-4).ToUnixTimeMilliseconds(),
        'playerid','202','team','0','profileid','B','rolename','THORN',
        'endtime',[string]$now.AddSeconds(-2).ToUnixTimeMilliseconds()
    )
    if ($hasFinalScore) { $pairs += @('teamscore0','0','teamscore1','2') }
    $writer = [IO.BinaryWriter]::new([IO.File]::Create($file))
    try {
        $writer.Write([Text.Encoding]::ASCII.GetBytes("dissect`0"))
        $writer.Write([uint32]8)
        Write-String $writer 'UNKNOWN'
        $writer.Write([long]0)
        $writer.Write([long]($pairs.Length / 2))
        foreach ($entry in $pairs) { Write-String $writer $entry }
    } finally { $writer.Dispose() }
}

function Read-Card([DateTimeOffset]$when = $now, [DateTimeOffset]$sessionStart = $started, [int]$gamePid = 321) {
    $latest.Invoke($feed, @($root.PSObject.BaseObject, $gamePid.PSObject.BaseObject,
        $sessionStart.PSObject.BaseObject, $when.PSObject.BaseObject))
}

try {
    $file = Join-Path $folder ($match + '-R02.rec')
    Write-Round $file
    $card = Read-Card
    if ($card.State -ne '2–0 · После раунда 2' -or $card.Details -ne 'Vigil · Рейтинг · Бомба' -or $card.IsInMatch) {
        throw 'Wrong score, player or live flag'
    }
    if (![object]::ReferenceEquals($card, (Read-Card))) { throw 'Duplicate activity on poll' }
    $language = $assembly.GetType('GamePresence.Strings').GetMethod('Use',[Reflection.BindingFlags]'Static,NonPublic')
    $language.Invoke($null,@('en'))
    $feed = [Activator]::CreateInstance($assembly.GetType('GamePresence.SiegeReplayFeed'), $true)
    $english = Read-Card
    if ($english.State -cne '2–0 · After round 2' -or $english.Details -cne 'Vigil · Ranked · Bomb') {
        throw 'Replay language did not follow settings'
    }
    $language.Invoke($null,@('ru'))
    $feed = [Activator]::CreateInstance($assembly.GetType('GamePresence.SiegeReplayFeed'), $true)
    if ($null -ne (Read-Card -when $now.AddMinutes(16))) { throw 'Expired round still visible' }
    if ($null -ne (Read-Card -sessionStart $now) -or $null -ne (Read-Card -gamePid 322)) { throw 'Stale process session' }

    $next = Join-Path $folder ($match + '-R03.rec')
    [IO.File]::WriteAllBytes($next, [Text.Encoding]::ASCII.GetBytes("dissect`0"))
    if ($null -ne (Read-Card)) { throw 'Partial file accepted' }
    Write-Round $next -hasFinalScore $false
    if ($null -ne (Read-Card)) { throw 'Starting score substituted for missing result' }
    Write-Round $next -recorder '999'
    $card = Read-Card
    if (!$card -or $card.State -ne 'После раунда 3' -or $card.Details -ne 'Рейтинг · Бомба') {
        throw 'Unidentified player received personal fields'
    }
    $newMatch = [IO.Directory]::CreateDirectory((Join-Path $root 'Match-2026-01-01_11-00-00-321')).FullName
    if ($null -ne (Read-Card)) { throw 'New match inherited old round' }
    'PASS: own operator and score, deduplication, expiration, session isolation, partial write, retry and new match'
} finally {
    foreach ($item in @($file, $next, $newMatch, $folder, $root)) {
        if ($item -and (Test-Path -LiteralPath $item)) { Remove-Item -LiteralPath $item }
    }
}
