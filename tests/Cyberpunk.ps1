# Synthetic metadata only. No game process, real Saved Games folder or Discord pipe.
param([string]$Exe = "$PSScriptRoot\..\bin\Release\GamePresence.exe")
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe).Path)
$static = [Reflection.BindingFlags]'Static,NonPublic'
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$saveType = $assembly.GetType('GamePresence.CyberpunkSave', $true)
$sessionType = $assembly.GetType('GamePresence.CyberpunkSession', $true)
$readerType = $assembly.GetType('GamePresence.CyberpunkPresence', $true)
$modeType = $assembly.GetType('GamePresence.CyberpunkMode', $true)
$featureType = $assembly.GetType('GamePresence.CardFeatures', $true)
$rpc = $assembly.GetType('GamePresence.DiscordSession').GetMethod('BuildActivity', $static)
$language = $assembly.GetType('GamePresence.Strings').GetMethod('Use', $static)
$language.Invoke($null, @('en'))
$zero = [DateTimeOffset]::new(2026, 11, 10, 15, 0, 0, [TimeSpan]::Zero)
$start = $zero.AddHours(-1)
$session = [Activator]::CreateInstance($sessionType, $true)
$reader = [Activator]::CreateInstance($readerType, $true)
$folder = Join-Path ([IO.Path]::GetTempPath()) ('gp-cp-' + [Guid]::NewGuid().ToString('N'))
$encoding = [Text.UTF8Encoding]::new($false)

function Assert-Condition($ok, $message) { if (!$ok) { throw $message } }
function Make-Json([int]$sec, [hashtable]$changes = @{}) {
    $fields = @{
        timestampString=$zero.AddSeconds($sec).LocalDateTime.ToString('H:mm:ss, d.M.yyyy',[Globalization.CultureInfo]::InvariantCulture)
        playthroughID='SENSITIVE_RUN'; level=46; streetCred=47; playTime=244800+$sec
        lifePath='StreetKid'; difficulty='Hard'; strength=9; reflexes=11; intelligence=20; technicalAbility=8; cool=19
        locationName='LocKey#10962'; finishedQuests='q101 SENSITIVE_STORY sts_bad_q01'; trackedQuest='SENSITIVE_TITLE'
    }
    foreach ($key in $changes.Keys) { $fields[$key] = $changes[$key] }
    return @{Data=@{metadata=$fields}} | ConvertTo-Json -Compress -Depth 5
}
function Decode([string]$json, [int]$sec) {
    return $saveType.GetMethod('Parse', $static).Invoke($null, @($json, $zero.AddSeconds($sec)))
}
function Accept-Save([int]$sec, [hashtable]$changes = @{}) {
    $save = Decode (Make-Json $sec $changes) $sec
    Assert-Condition ($null -ne $save) 'Valid input rejected'
    $sessionType.GetMethod('Accept', $instance).Invoke($session, @($save))
}
function Get-Card([int]$sec, [string]$mode='Events', [string]$features='All') {
    return $sessionType.GetMethod('Card', $instance).Invoke($session, @(
        $start, $zero.AddSeconds($sec), [Enum]::Parse($modeType, $mode), [Enum]::Parse($featureType, $features)
    ))
}
function Get-Payload($card) { return $rpc.Invoke($null, @(,$card)) }
function Read-Snapshot([int]$sec,[int]$processId=12,[DateTimeOffset]$since=$start) {
    return $readerType.GetMethod('Read', $instance).Invoke($reader, @(
        [string]$folder, $processId, $since, $zero.AddSeconds($sec), [Threading.CancellationToken]::None
    ))
}
function Write-Slot($slot, $sec, $json) {
    $dir = [IO.Directory]::CreateDirectory((Join-Path $folder $slot))
    $file = Join-Path $dir.FullName 'metadata.9.json'
    [IO.File]::WriteAllText($file, $json, $encoding)
    [IO.File]::SetLastWriteTimeUtc($file, $zero.AddSeconds($sec).UtcDateTime)
}

foreach ($bad in @('{','null','{}',('x' * 131073),(Make-Json -300),(Make-Json 0 @{streetCred=51}),
    (Make-Json 0 @{level='46'}),(Make-Json 0 @{playthroughID=$null}),(Make-Json 0 @{playTime=-1}))) {
    Assert-Condition ($null -eq (Decode $bad 0)) 'Accepted invalid, incomplete, oversized or cloud-copied save'
}
$build = $sessionType.GetMethod('Build',$static)
foreach ($code in '0','1','2','3','4','01','02','03','04','12','13','14','23','24','34','v') {
    [int[]]$values = 11,11,11,11,11
    if ($code -ne 'v') {
        $values[[int]$code.Substring(0,1)] = 15
        if ($code.Length -eq 2) { $values[[int]$code.Substring(1)] = 18 }
    }
    Assert-Condition ($build.Invoke($null, @(,$values)) -ceq $code) "Wrong build $code"
}
foreach ($values in @(@(14,4,4,4,4),@(20,19,16,5,5),@(16,14,10,5,5))) {
    Assert-Condition ($build.Invoke($null, @(,([int[]]$values))) -ceq 'v') 'Ambiguous build'
}
Accept-Save 0
$card = Get-Card 0
$data = Get-Payload $card
Assert-Condition ($card.IsSnapshot -and !$card.IsInMatch -and $data.name -ceq 'Cyberpunk 2077') 'Not a snapshot'
Assert-Condition ($card.Details -ceq 'Net ghost · Lv. 46' -and $card.State -ceq 'Save · Kabuki') 'Baseline formatting'
Assert-Condition ($card.BadgeHint -ceq 'Intelligence 20 + Cool 19' -and $data.assets.small_image.EndsWith('/build-24.png')) 'Build tooltip or icon'
Assert-Condition ($data.assets.large_image.EndsWith('_full.jpg') -and ($data | ConvertTo-Json -Depth 6) -notmatch 'SENSITIVE|LocKey|sts_|q101') 'Raw save data or wrong portrait'
Assert-Condition ((Get-Card 0 Character).State -ceq 'Street Cred 47 · 68h') 'Play time conversion'
Accept-Save 10 @{locationName='LocKey#94156'}
Assert-Condition ((Get-Card 10).State -ceq 'Saves · Kabuki → Dogtown') 'District change'
$hidden = Get-Payload (Get-Card 10 Events '0')
Assert-Condition (($hidden | ConvertTo-Json -Depth 6) -notmatch 'Kabuki|Dogtown|Net ghost|Hard|small_|SENSITIVE') 'Hidden info in payload'
Accept-Save 20 @{level=47; streetCred=48}
$up = Get-Card 20
Assert-Condition ($up.ArtworkKey -ceq 'event-level' -and $up.Details -ceq 'Net ghost' -and $up.State -ceq 'Level 46 → 47') 'Level priority'
Accept-Save 30 @{level=47; streetCred=48}
Assert-Condition ((Get-Card 109).ArtworkKey -ceq 'event-level' -and !(Get-Card 110).ArtworkKey) 'Repeated save extended event'
Assert-Condition ((Get-Card 110).StartedAt -eq $start -and (Get-Card 110 Session).State -ceq 'Session · +1 lvl · +1 cred') 'Session reset'
Accept-Save 120 @{level=47; streetCred=49}
Assert-Condition ((Get-Card 120).ArtworkKey -ceq 'event-cred') 'Street Cred'
Accept-Save 130 @{level=47; streetCred=50}
Assert-Condition ((Get-Card 131).ArtworkKey -ceq 'event-legend' -and !(Get-Card 131 Events 'Build').ArtworkKey) 'Legend or emblem visibility'
$language.Invoke($null, @('ru'))
Assert-Condition ((Get-Card 131).State -ceq 'Легенда Найт-Сити') 'Change language during event'
Accept-Save 240 @{level=47; streetCred=50; playTime=360000}
Assert-Condition ((Get-Card 240).ArtworkKey -ceq 'event-hours' -and !(Get-Card 240 Character).ArtworkKey) '100 hour milestone'
Accept-Save 250
Assert-Condition (!(Get-Card 250).ArtworkKey -and (Get-Card 250 Session).State -notmatch '\+') 'Rollback'
Accept-Save 260 @{finishedQuests='sts_wat_kab_01 sts_wat_kab_01 q101 sts_bad_000'}
Assert-Condition ((Get-Card 260).ArtworkKey -ceq 'event-gig') 'Gig allowlist or deduplication'
Accept-Save 270 @{finishedQuests="sts_wat_kab_01 sts_hey_gle_03 sts_ep1_03"}
Assert-Condition ((Get-Card 270).State -ceq '3 заказа за сессию') 'Gig count'
Assert-Condition (((Get-Payload (Get-Card 270 Events 'Build')) | ConvertTo-Json -Depth 6) -notmatch 'заказ|gig|Кабуки|SENSITIVE') 'Hidden gig'
Accept-Save 280 @{playthroughID='other'; locationName='LocKey#0'; strength=$null; streetCred=49}
Assert-Condition ((Get-Card 280).State -ceq 'Репутация 49' -and (Get-Card 280).BadgeKey -ceq 'build-v') 'Run switch, missing location or incomplete attributes'
Assert-Condition ($null -eq (Get-Card 1180)) 'Stale still visible'
'PASS: Cyberpunk builds, localized cards, privacy, event priority, session gains, rollback and expiry'

try {
    Write-Slot 'ManualSave-0' -3601 (Make-Json -3601)
    Write-Slot 'unrelated' 0 (Make-Json 0)
    Assert-Condition ($null -eq (Read-Snapshot 1)) 'Unrelated slot or save from an earlier launch'
    Write-Slot 'AutoSave-2' 4 (Make-Json 4)
    Assert-Condition ($null -eq (Read-Snapshot 4)) 'Unstable file'
    $card = Read-Snapshot 5
    Assert-Condition ($card.StartedAt -eq $start -and $card.State -ceq 'Сейв · Кабуки') 'Did not read current autosave'
    Write-Slot 'QuickSave-1' 10 '{"Data":'
    Assert-Condition ($null -eq (Read-Snapshot 11)) 'Incomplete latest save reused earlier one'
    Write-Slot 'QuickSave-1' 10 (Make-Json 10 @{streetCred=50})
    Assert-Condition ((Read-Snapshot 12).ArtworkKey -ceq 'event-legend') 'Did not retry partial save'
    Assert-Condition (!(Read-Snapshot 101).ArtworkKey -and $null -eq (Read-Snapshot 910)) 'Disk event or save expiry'
    Write-Slot 'ManualSave-4' 920 (Make-Json 920 @{level=48; streetCred=50})
    Assert-Condition ((Read-Snapshot 921).StartedAt -eq $start) 'Clock changed after stale gap'
    Assert-Condition ($null -eq (Read-Snapshot 925 13 ($zero.AddSeconds(922)))) 'Old process data'
    Write-Slot 'ManualSave-4' 931 (Make-Json 931 @{level=49; streetCred=50})
    Assert-Condition (!(Read-Snapshot 932 13 ($zero.AddSeconds(922))).ArtworkKey) 'Prior process comparison'
    Write-Slot 'AutoSave-3' 935 (Make-Json 0)
    Assert-Condition ($null -eq (Read-Snapshot 936 13 ($zero.AddSeconds(922)))) 'Cloud copy passed freshness checks'
    'PASS: synthetic save slots, latest file, incomplete writes, stale cloud copies and process changes'
} finally {
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
}
