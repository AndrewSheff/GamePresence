# Fresh synthetic Dota frames only. Exercise the same parser and Discord serialization as the app.
param([string]$Exe = "$PSScriptRoot\..\bin\Release\GamePresence.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Web.Extensions
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe).Path)
$static = [Reflection.BindingFlags]'Static,NonPublic'
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$use = $assembly.GetType('GamePresence.Strings').GetMethod('Use', $static)
$use.Invoke($null, @('ru'))
$adapter = $assembly.GetType('GamePresence.DotaSnapshot')
$read = $adapter.GetMethod('Parse', $instance)
$build = $assembly.GetType('GamePresence.DiscordSession').GetMethod('BuildActivity', $static)
$json = [Web.Script.Serialization.JavaScriptSerializer]::new()
$fixture = [IO.File]::ReadAllText("$PSScriptRoot\fixtures\dota-in-match.json")

function Start-Sample([string]$mode = 'Moments', [string]$stat = 'Participation', [switch]$hidden, [switch]$small) {
    $options = [Activator]::CreateInstance($assembly.GetType('GamePresence.DotaCardOptions'))
    foreach ($pair in @{View=$mode;Metric=$stat;LogoFirst=$small.IsPresent;HideStats=$hidden.IsPresent}.GetEnumerator()) {
        $field = $options.GetType().GetField($pair.Key, $instance)
        $value = if ($field.FieldType.IsEnum) { [Enum]::Parse($field.FieldType, $pair.Value) } else { $pair.Value }
        $field.SetValue($options, $value)
    }
    $script:feed = $adapter.GetConstructors($instance)[0].Invoke(@(,$options))
    $script:game = $json.DeserializeObject($fixture)
    $script:map = $game['map']
    $script:p = $game['player']
    $map['matchid'] = '12345678901'
    $p['last_hits'] = 153
    $p['denies'] = 12
    $p['gpm'] = 543
    $p['xpm'] = 616
    $p['kill_streak'] = 3
    $p['name'] = $p['steamid'] = 'never-send-this'
}
function Read-Sample([int]$time = 1478) {
    $map['clock_time'] = $time
    $script:card = $read.Invoke($feed,@(,$game))
    $script:rpc = $build.Invoke($null,@(,$card))
    $script:wire = $json.Serialize($rpc)
    if ($wire -match '12345678901|never-send-this') {throw 'Private identifiers in card'}
}
function Check-Sample($valid, [string]$reason) {
    if (!$valid) { throw "$reason $wire" }
}

Start-Sample
Read-Sample
Check-Sample ($card.Details -match 'Тащит$' -and $card.State -eq '7/2/9 · Свет 24–15 Тьма · 24:38') 'Initial frame'
Check-Sample ($rpc.assets.large_image -match '/puck.png$' -and $rpc.assets.small_image -match '_full.jpg$') 'Hero-first card'
Check-Sample ($rpc.assets.large_text -eq 'Участие 67% · Серия ×3' -and $rpc.assets.small_text -eq '153 LH · 12 DN · 543 GPM · 616 XPM') 'Hover stats'
$p['kills'] = 8
$map['radiant_score'] = 25
Read-Sample 1483
Check-Sample ($card.Details -notmatch 'Фраги') 'Single kill'
$p['kills'] = 9
$map['radiant_score'] = 26
Read-Sample 1486
Check-Sample ($card.Details -match 'Фраги ×2$') 'Two kills'
$p['kills'] = 10
$map['radiant_score'] = 27
Read-Sample 1492
Check-Sample ($card.Details -match 'Фраги ×3$') 'Three kills'
Read-Sample 1502
Read-Sample 1511
Check-Sample ($card.Details -match 'Фраги ×3$') 'Highlight disappeared too early'
Read-Sample 1512
Check-Sample ($card.Details -match 'Машина убийств$') 'Duplicate frames extended highlight'
Start-Sample
Read-Sample
$p['assists'] = 12
$map['radiant_score'] = 27
Read-Sample 1485
Check-Sample ($card.Details -match 'Помощь ×3$') 'Assist run'
$p['kills'] = 9
$map['radiant_score'] = 29
Read-Sample 1486
Check-Sample ($card.Details -match 'Фраги ×2$') 'Highlight priority'
Start-Sample
$p['team_name'] = 'dire'
$map['dire_score'] = 19
Read-Sample
$map['dire_score'] = 24
Read-Sample 1486
Check-Sample ($card.Details -match 'За Тьму • Отыгрались$') 'Dire comeback'
$map['paused'] = $true
Read-Sample 1486
Check-Sample ($card.Details -notmatch 'Отыгрались' -and $card.State -match 'Пауза') 'Pause'
Start-Sample
$p['kills'] = $p['deaths'] = $p['assists'] = $map['radiant_score'] = $map['dire_score'] = 0
Read-Sample 0
Check-Sample ($wire -notmatch '%|Серия') 'Undefined participation or invalid streak'
$p['kills'] = $map['radiant_score'] = 1
Read-Sample 1
Check-Sample ($card.Details -match 'Первый фраг') 'Opener'
'PASS: Dota portrait, match stats, assists, opener, comeback, priority, pause and timing'

foreach ($reset in 'match','rollback','team','gap','hero','menu','spectate','missing','reset','partial','invalid') {
    Start-Sample
    Read-Sample
    $time = 1482
    switch ($reset) {
        'match' { $map['matchid'] = '12345678902' }
        'rollback' { $time = 1472 }
        'team' { $p['team_name'] = 'dire'; $map['dire_score'] = 24 }
        'gap' { $time = 1491 }
        'hero' { $game['hero']['name'] = 'npc_dota_hero_pudge' }
        'menu' { $p['activity'] = 'menu'; Read-Sample; $p['activity'] = 'playing' }
        'spectate' { $p['activity'] = 'spectating'; Read-Sample; $p['activity'] = 'playing' }
        'missing' { $p['kills'] = -1; Read-Sample }
        'reset' { $adapter.GetMethod('Reset',$instance).Invoke($feed,@()) }
        'partial' { $p['assists'] = $null; Read-Sample; $p['assists'] = 9 }
        'invalid' { $p['assists'] = 251; Read-Sample; $p['assists'] = 9 }
    }
    $p['kills'] = 10
    $map['radiant_score'] = 27
    Read-Sample $time
    Check-Sample ($card.Details -notmatch 'Фраги') "Spurious highlight after $reset"
}
Start-Sample
$map['game_state'] = 'DOTA_GAMERULES_STATE_POST_GAME'
Read-Sample
Check-Sample (!$card.IsInMatch -and $card.State -eq 'Матч завершён' -and !$card.Details) 'Guessed winner'
$map['win_team'] = 'dire'
Read-Sample
Check-Sample (!$card.IsInMatch -and $card.Details -match 'Поражение' -and $card.State -match '24–15') 'Winner is independent of kill count'
$map['win_team'] = 'radiant'
Read-Sample
Check-Sample ($card.Details -match 'Победа') 'Win'
$p['activity'] = 'spectating'
Read-Sample
Check-Sample ($wire -notmatch 'Победа|Поражение|Puck|7/2/9|GPM|Участие') 'Observer received personal result'
Start-Sample
$game['hero']['name'] = 'https://never-send-this'
Read-Sample
Check-Sample (!$rpc.assets.ContainsKey('small_image') -and $rpc.assets.large_image -match '_full.jpg$') 'Unknown hero fallback'
Start-Sample
$p['team2'] = $json.DeserializeObject('{}')
Read-Sample
Check-Sample (!$card.IsInMatch -and $wire -notmatch 'Puck|7/2/9|GPM|Участие|Серия') 'Nested observer data'
'PASS: Dota match boundaries, unknown heroes, confirmed results and spectator privacy'

foreach ($language in 'ru','en') {
    $use.Invoke($null,@($language))
    foreach ($style in 'Classic','Moments','Stats') {
        Start-Sample $style -hidden
        Read-Sample
        $p['kills'] = 10
        $map['radiant_score'] = 27
        Read-Sample 1481
        Check-Sample ($wire -cnotmatch '10/2/9|%|GPM|XPM|LH|DN|×|•' -and $card.State -match '27–15' -and $card.Details -match 'Puck') "Hidden $style"
    }
    Start-Sample Stats -small
    Read-Sample
    Check-Sample ($card.Details -match '67%' -and $rpc.assets.small_image -match '/puck.png$' -and $rpc.assets.large_text -match 'GPM') 'Swapped icons'
    $p['assists'] = 999
    Read-Sample
    Check-Sample ($wire -notmatch '%') 'Inconsistent participation'
    Start-Sample Stats LastHits
    Read-Sample
    Check-Sample ($card.Details -match '153/12 LH/DN') 'Last hits'
    Start-Sample Stats Economy
    Read-Sample
    Check-Sample ($card.Details -match '543 GPM') 'Gold rate'
    $null = $p.Remove('gpm')
    Read-Sample
    Check-Sample ($card.Details -notmatch 'GPM|XPM|•') 'Missing stat replaced with a different one'
}
'PASS: Dota privacy, numbers, fallbacks and both languages'
