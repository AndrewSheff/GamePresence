# Synthetic logs and recordings only. No game processes, local profiles or Discord.
param([string]$Exe = "$PSScriptRoot\..\bin\Release\GamePresence.exe")
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe).Path)
$i=[Reflection.BindingFlags]'NonPublic,Instance'
$s=[Reflection.BindingFlags]'NonPublic,Static'
$t=$assembly.GetType('GamePresence.FortnitePresence',$true)
$read=$assembly.GetType('GamePresence.FortniteReplay').GetMethod('Read',$s)
$token=[Threading.CancellationToken]::None
$root=Join-Path ([IO.Path]::GetTempPath()) ('presence-fn-'+[guid]::NewGuid().ToString('N'))
$log=Join-Path $root 'Logs\FortniteGame.log'
$dir=Join-Path $root 'Demos'
$null=[IO.Directory]::CreateDirectory($dir)
$null=[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($log))
$start=[DateTimeOffset]::UtcNow.AddHours(-1)
$adapter=$t.GetConstructors($i)[0].Invoke(@([string]$root))
function Check($value,[string]$message) { if (!$value) {throw $message} }
function Read-Fortnite([int]$at,[int]$owner=99) {
    $params=@($owner,$start,$start.AddSeconds($at),$token,$null)
    $card=$t.GetMethod('Scan',$i).Invoke($adapter,$params)
    $script:hint=$params[4]
    return $card
}
function Add-Event([int]$at,[string]$message,[bool]$newline=$true) {
    $stamp=$start.AddSeconds($at).UtcDateTime.ToString('yyyy.MM.dd-HH.mm.ss:fff',[cultureinfo]::InvariantCulture)
    $line="[$stamp][  3]$message"
    if ($newline){$line+=[Environment]::NewLine}
    [IO.File]::AppendAllText($log,$line)
}
function Write-Label($writer,[string]$label) {
    $bytes=[Text.Encoding]::ASCII.GetBytes($label+[char]0)
    $writer.Write([int]$bytes.Length)
    $writer.Write($bytes)
}
function Write-Event($writer,[string]$label,[int[]]$values,[byte[]]$key,[int]$time) {
    $body=[byte[]]::new(4*$values.Length)
    [Buffer]::BlockCopy($values,0,$body,0,$body.Length)
    if ($key) {
        $aes=[Security.Cryptography.Aes]::Create()
        $aes.Mode='ECB'; $aes.Padding='PKCS7';$aes.Key=$key
        $cipher=$aes.CreateEncryptor()
        try {$body=$cipher.TransformFinalBlock($body,0,$body.Length)} finally {$cipher.Dispose();$aes.Dispose()}
    }
    $writer.Write([int]3)
    $before=$writer.BaseStream.Position
    $writer.Write([int]0)
    Write-Label $writer 'PrivatePlayer'
    Write-Label $writer 'Results'
    Write-Label $writer $label
    $writer.Write($time);$writer.Write($time);$writer.Write([int]$body.Length);$writer.Write($body)
    $after=$writer.BaseStream.Position
    $writer.BaseStream.Position=$before
    $writer.Write([int]($after-$before-4))
    $writer.BaseStream.Position=$after
}
function Write-Match([string]$path,[int]$record,[int]$rank,[int]$kills,[int]$version=7,[int]$live=0,[bool]$encrypted=$true,[int]$time=57000) {
    $w=[IO.BinaryWriter]::new([IO.File]::Create($path))
    try {
        $w.Write([int]0x1CA2E27F);$w.Write($version);$w.Write([int]1);$w.Write([byte[]]::new(20))
        $w.Write([int]64000);$w.Write([long]0);Write-Label $w 'Example'
        $w.Write($live);$w.Write($start.AddSeconds($record).LocalDateTime.Ticks)
        $w.Write([int]1);$w.Write([int]$encrypted)
        $key=$null
        if($encrypted){$key=[byte[]](1..32);$w.Write([int]32);$w.Write($key)}else{$w.Write([int]0)}
        $w.Write([int]1);$w.Write([int]10);$w.Write([byte[]]::new(10))
        if($kills -ge 0){Write-Event $w 'AthenaMatchStats' @(0,0,0,$kills,1234,50,0,0,0,0,0,0) $key $time}
        Write-Event $w 'AthenaMatchTeamStats' @(0,$rank,100) $key 57000
    } finally {$w.Dispose()}
}
function Start-Match([int]$at,[string]$team) {
    Add-Event $at 'LogLoad: LoadMap: /Game/BR'
    Add-Event ($at+1) "LogFort: PLAYLIST: Playlist Object replicated to client in AFortGameStateAthena::OnRep_CurrentPlaylistInfo() PlaylistName is Playlist_$team (Client Only)"
    Add-Event ($at+2) 'LogBattleRoyaleGamePhaseLogic: HandleGamePhaseChanged. OldPhase = EAthenaGamePhase::Setup. NewPhase = EAthenaGamePhase::Warmup'
    Add-Event ($at+3) 'LogDemo: UReplaySubsystem::RecordReplay: Starting recording with demo driver.'
}
$bus='LogBattleRoyaleGamePhaseLogic: UpdateGamePhaseStep. Phase = EAthenaGamePhase::Aircraft. PhaseStep = EAthenaGamePhaseStep::BusFlying'
$storm='LogBattleRoyaleGamePhaseLogic: UpdateGamePhaseStep. Phase = EAthenaGamePhase::SafeZones. PhaseStep = EAthenaGamePhaseStep::StormShrinking'
$placed='LogFortPostGamePlacementOverlay: UPostGamePlacementOverlay::LocalPlacementChanged We now have placement for the local player.'
$first=Join-Path $dir 'first.replay'
$second=Join-Path $dir 'next.replay'
try {
    $assembly.GetType('GamePresence.Strings').GetMethod('Use',$s).Invoke($null,@('en'))
    Write-Match $first -600 1 5
    Check (!(Read-Fortnite 0)) 'Process or old replay created an activity'
    Start-Match 1 'VK_Play'
    Add-Event 6 $bus
    Check (!(Read-Fortnite 7)) 'Unsupported playlist'
    Start-Match 10 'DefaultSolo'
    Add-Event 15 $bus $false
    $warm=Read-Fortnite 16
    Check ($warm -and !$warm.IsInMatch) 'Warmup or incomplete line falsely confirmed a match'
    [IO.File]::AppendAllText($log,[Environment]::NewLine)
    $card=Read-Fortnite 17
    Check ($card.IsInMatch -and $card.Details -match 'Solo' -and $card.StartedAt -eq $start) 'Missing solo bus'
    Add-Event 19 $storm
    Add-Event 20 'LogFort: [FortAthenaMutator_FinalCountdown_C] WarnCountdownStartingSoon: Invoked with PlayersRemaining: 5'
    Check ((Read-Fortnite 21).State -match '5') 'Missing remaining player count'
    Check ((Read-Fortnite 27).State -match 'shrinking') 'Stale remaining count'
    Add-Event 70 $placed
    Add-Event 72 $storm
    Check (!(Read-Fortnite 73).IsInMatch) 'Spectator stage restored a finished match'
    Write-Match $first 13 2 4
    [void](Read-Fortnite 74)
    $card=Read-Fortnite 77
    Check ($card.IsSnapshot -and $card.Details -match '#2' -and $card.State -match '4.*0' -and $card.StartedAt -eq $start) 'Personal result or timer'
    $rpc=$assembly.GetType('GamePresence.DiscordSession').GetMethod('BuildActivity',$s).Invoke($null,@($card))
    Check ($rpc.name -eq 'Fortnite' -and $rpc.assets.large_image -match 'epicgames.com' -and
        ($rpc | ConvertTo-Json -Depth 6) -notmatch 'PrivatePlayer|1234|replay') 'Leaked private fields or missing assets'
    Copy-Item -LiteralPath $first -Destination (Join-Path $dir 'copy.replay')
    Check ((Read-Fortnite 124).State -match '4.*1') 'Duplicate results or missing session'
    Start-Match 130 'DefaultDuo'
    Add-Event 135 $bus
    Add-Event 190 $placed
    Write-Match $second 133 1 3
    [void](Read-Fortnite 191)
    Start-Match 192 'DefaultDuo'
    Add-Event 198 $bus
    $card=Read-Fortnite 199
    Check ($card.IsInMatch -and $card.Details -match 'Duos') 'Late result replaced live match'
    Add-Event 200 'LogLoad: LoadMap: /Game/Maps/Frontend'
    $card=Read-Fortnite 201
    Check ($card.IsSnapshot -and $card.State -match '7.*2' -and $card.Details -match '1') 'Late match not counted exactly once'
    Add-Event 202 'LogDemo: UReplaySubsystem::PlayReplay: Starting'
    Start-Match 203 'DefaultDuo'
    Add-Event 207 $bus
    Check (!(Read-Fortnite 208)) 'Replay playback created a live match after a local map load'
    Check (!(Read-Fortnite 208 0) -and !(Read-Fortnite 208 110)) 'Session survived restart'
    Add-Event 209 'LogLoad: LoadMap: /Game/Maps/Frontend'
    Start-Match 210 'DefaultSolo'
    Add-Event 214 $storm
    Check ((Read-Fortnite 215 110).IsInMatch) 'Fresh game missing'
    Add-Event 333 'LogFort: Unrelated'
    Check (!(Read-Fortnite 336 110)) 'Expired game still live'
    [IO.File]::WriteAllText($log,'')
    Add-Event 337 $storm
    Check (!(Read-Fortnite 338 110)) 'Truncated log reused playlist'
    foreach ($case in @(@(8,0,57000),@(7,1,57000),@(7,0,55000))) {
        Write-Match $second 133 1 3 $case[0] $case[1] $true $case[2]
        Check (!$read.Invoke($null,@([string]$second,$token))) 'Invalid recording accepted'
    }
    Write-Match $second 133 1 -1 7 0 $false
    $teamOnly=$read.Invoke($null,@([string]$second,$token))
    Check ($teamOnly -and $null -eq $teamOnly.GetType().GetField('Kills',$i).GetValue($teamOnly)) 'Missing personal score became zero'
    $stream=[IO.File]::OpenWrite($second)
    try {$stream.SetLength($stream.Length-1)}finally{$stream.Dispose()}
    Check (!$read.Invoke($null,@([string]$second,$token))) 'Truncated file accepted'
    'PASS: Fortnite phases, replay privacy, time matching, duplicates, late results, stale data and reset'
} finally {
    foreach ($path in $first,$second,$log,(Join-Path $dir 'copy.replay')) {
        if (Test-Path -LiteralPath $path) {Remove-Item -LiteralPath $path}
    }
    [IO.Directory]::Delete($dir)
    [IO.Directory]::Delete([IO.Path]::GetDirectoryName($log))
    [IO.Directory]::Delete($root)
}
