# Windows PowerShell with synthetic records only. No real game, IPC or Steam access.
param([string]$Exe = "$PSScriptRoot\..\bin\Release\GamePresence.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Web.Extensions
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe).Path)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$assembly.GetType('GamePresence.Strings').GetMethod('Use',$flags).Invoke($null,@('ru'))
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$dotaType = $assembly.GetType('GamePresence.DotaSnapshot')
$dota = $dotaType.GetMethod('Parse', $instance)
$options = [Activator]::CreateInstance($assembly.GetType('GamePresence.DotaCardOptions'))
$options.GetType().GetField('View', $instance).SetValue($options, [Enum]::Parse($assembly.GetType('GamePresence.DotaView'), 'Classic'))
$options.GetType().GetField('LogoFirst', $instance).SetValue($options, $true)
$classic = $dotaType.GetConstructors($instance)[0].Invoke(@(,$options))
$cs = $assembly.GetType('GamePresence.CounterStrikeSnapshot').GetMethod('Parse', $flags)
$card = $assembly.GetType('GamePresence.DiscordSession').GetMethod('BuildActivity', $flags)
$json = New-Object System.Web.Script.Serialization.JavaScriptSerializer

function Read-Fixture([string]$name) {
    $file = "$PSScriptRoot\fixtures\$name.json"
    return ,$json.DeserializeObject([IO.File]::ReadAllText($file))
}
function Assert-Label($activity, [string]$expected, [string]$reason) {
    $payload = $card.Invoke($null, @(,$activity))
    $actual = [regex]::Match($payload['details'], '(Тащит|Фидит|Неудержим|Машина убийств|Саппорт мечты|Мастер ассистов|Неуловим|В каждом замесе|Мастер денаев|Король фарма)$').Value
    if ($actual -ne $expected) { throw "$reason - expected '$expected', got '$actual'" }
    if ($payload['state'] -match 'K/D/A') { throw 'Unexpected stats prefix' }
}
function Test-Dota([string]$expected, [string]$reason) {
    Assert-Label ($dota.Invoke($classic, @(,$game))) $expected $reason
}
function Test-CS([string]$expected, [string]$reason) {
    Assert-Label ($cs.Invoke($null, @($game,'cs2'))) $expected $reason
}
$game = Read-Fixture dota-in-match
Test-Dota 'Тащит' 'Puck'
$activity = $dota.Invoke($classic, @(,$game))
$payload = $card.Invoke($null,@(,$activity))
if ($payload['details'] -cne 'Puck · ур. 16 · За Свет • Тащит' -or $payload['state'] -cne '7/2/9 · Свет 24–15 Тьма · 24:38' -or
    $payload['assets']['small_image'] -cne 'https://cdn.steamstatic.com/apps/dota2/images/dota_react/heroes/icons/puck.png' -or
    $payload['assets']['small_text'] -cne 'Puck · Силы Света' -or $payload['assets']['large_text'] -cne 'Dota 2') {
    throw 'Wrong Dota card or portrait'
}
$game['player']['team_name'] = 'dire'
$game['map']['radiant_score'] = 15
$game['map']['dire_score'] = 24
$dire = $card.Invoke($null,@(,$dota.Invoke($classic,@(,$game))))
if ($dire['details'] -cne 'Puck · ур. 16 · За Тьму • Тащит' -or $dire['assets']['small_text'] -cne 'Puck · Силы Тьмы' -or
    $dire['state'] -cne '7/2/9 · Свет 15–24 Тьма · 24:38') { throw 'Wrong Dire side, tooltip or score order' }
$game['player']['team_name'] = 'unknown'
if ($dota.Invoke($classic,@(,$game)).Details -cne 'Puck · ур. 16') { throw 'Assumed an unknown team' }
$game['map']['game_state'] = 'DOTA_GAMERULES_STATE_HERO_SELECTION'
$game['player']['team_name'] = 'radiant'
$null = $game.Remove('hero')
if ($dota.Invoke($classic,@(,$game)).Details -cne 'За Свет') { throw 'Missing side during hero selection' }
$game = Read-Fixture dota-in-match
$names = $assembly.GetManifestResourceNames()
foreach ($hero in [IO.File]::ReadAllLines("$PSScriptRoot\..\assets\dota-heroes.txt")) {
    $key = $hero.Split('=')[0].Substring('npc_dota_hero_'.Length)
    if ($names -cnotcontains "GamePresence.heroes.$key.png") { throw "Missing bundled badge for $key" }
}
foreach ($activityName in 'spectating','menu','playing') {
    $game['player']['activity'] = $activityName
    if ($activityName -eq 'playing') { $game['hero']['name'] = 'npc_dota_hero_unknown' }
    $activity = $dota.Invoke($classic,@(,$game))
    $payload = $card.Invoke($null,@(,$activity))
    if ($payload['assets'].ContainsKey('small_image') -or $payload['assets'].ContainsKey('small_text')) {
        throw "Wrong Dota portrait for $activityName"
    }
    if ($activityName -ne 'playing' -and $payload['details'] -match 'За Свет|За Тьму') {
        throw "Unexpected Dota side for $activityName"
    }
}
'PASS: Dota sides, score order, hero selection, unknown team, spectator and menu'
$game = Read-Fixture dota-in-match
$player = $game['player']
$map = $game['map']
$player['kills'] = 1
$player['deaths'] = 3
$player['assists'] = 14
Test-Dota 'Мастер ассистов' 'high assists without role evidence'
$player['last_hits'] = 35
Test-Dota 'Саппорт мечты' 'low farm with frequent assists'
$player['last_hits'] = 105
Test-Dota 'Мастер ассистов' 'high participation with farm'
$player['deaths'] = 0
$player['kills'] = 11
$player['assists'] = 4
Test-Dota 'Машина убийств' 'finisher'
$player['kill_streak'] = 5
Test-Dota 'Неудержим' 'active streak priority'
$player['kill_streak'] = 0
$player['kills'] = 4
Test-Dota 'Неуловим' 'active without deaths'
$player['deaths'] = 5
$player['last_hits'] = 197
Test-Dota '' 'below farm threshold'
$player['last_hits'] = 198
Test-Dota 'Король фарма' 'last hits per minute'
$player['denies'] = 15
Test-Dota 'Мастер денаев' 'denies'
$player['kills'] = 8
$player['assists'] = 12
Test-Dota 'В каждом замесе' 'very high participation'
$null = $player.Remove('denies')
$null = $player.Remove('last_hits')
$player['kills'] = 1
$player['assists'] = 12
$player['deaths'] = 7
Test-Dota '' 'support with high participation'
$map['clock_time'] = 479
$player['assists'] = 1
Test-Dota '' 'early deaths'
$map['clock_time'] = 1200
Test-Dota 'Фидит' 'low participation and frequent deaths'
$map['dire_score'] = 32
Test-Dota '' 'team-wide deaths'
$player['team_name'] = 'dire'
$map['radiant_score'] = 12
Test-Dota 'Фидит' 'Dire perspective'
$player['activity'] = 'spectating'
Test-Dota '' 'observer'
$player['activity'] = 'playing'
$map['game_state'] = 'DOTA_GAMERULES_STATE_POST_GAME'
Test-Dota '' 'post-game'
$map['game_state'] = 'DOTA_GAMERULES_STATE_GAME_IN_PROGRESS'
$null = $map.Remove('clock_time')
Test-Dota '' 'incomplete clock'
$map['clock_time'] = 1400
$null = $player.Remove('assists')
Test-Dota '' 'missing assists'

$game = Read-Fixture cs2-local-player
Test-CS 'Тащит' 'live performance without scoreboard'
foreach ($id in 'cs2','csgo') {
    foreach ($team in 'CT','T','unknown') {
        $game['player']['team'] = $team
        $activity = $cs.Invoke($null,@($game,$id))
        $payload = $card.Invoke($null,@(,$activity))
        $side = if ($team -eq 'unknown') { '' } else { " · За $team" }
        if ($payload['details'] -cne "Mirage$side • Тащит" -or $payload['assets']['large_text'] -cne 'Соревновательный' -or
            $payload['assets']['small_image'] -cnotlike 'https://raw.githubusercontent.com/MurkyYT/cs2-map-icons/*/images/de_mirage.png' -or
            $payload['assets']['small_text'] -cne 'Mirage' -or $payload['state'] -cne '14/9/3 · CT 8–6 T') {
            throw "Wrong $id card for $team"
        }
    }
}
$mapFiles = @(Get-ChildItem -LiteralPath "$PSScriptRoot\..\assets\maps" -Filter '*.png' -File)
foreach ($file in $mapFiles) {
    $code = $file.BaseName -creplace '^map_icon_', ''
    $game['map']['name'] = $code
    $activity = $cs.Invoke($null,@($game,'cs2'))
    $payload = $card.Invoke($null,@(,$activity))
    $url = $payload['assets']['small_image']
    if ($names -cnotcontains "GamePresence.maps.$($file.Name)" -or !$url -or $url.Length -gt 128 -or
        !$url.EndsWith('/' + $file.Name) -or !$payload['assets']['small_text']) {
        throw "Wrong map badge for $code"
    }
}
$game['map']['name'] = 'workshop/12345/DE_DUST2.vpk'
$dust = $card.Invoke($null, @(,$cs.Invoke($null,@($game,'cs2'))))
if ($dust['assets']['small_text'] -cne 'Dust II' -or $dust['assets']['small_image'] -cnotlike '*/de_dust2.png') {
    throw 'Wrong badge for workshop path'
}
$game['map']['name'] = 'maps\cs_assault.bsp'
$assault = $card.Invoke($null, @(,$cs.Invoke($null,@($game,'csgo'))))
if ($assault['assets']['small_text'] -cne 'Assault' -or
    $assault['assets']['small_image'] -cnotlike 'https://raw.githubusercontent.com/vgalisson/csgo-map-icons/*/256x256/map_icon_cs_assault.png') {
    throw 'Wrong badge for a legacy map'
}
foreach ($phase in 'live','gameover','loading','menu') {
    $game = Read-Fixture cs2-local-player
    if ($phase -eq 'live') { $game['map']['name'] = 'de_custom_mirage' }
    elseif ($phase -eq 'menu') { $game['player']['activity'] = 'menu' }
    else { $game['map']['phase'] = $phase }
    $payload = $card.Invoke($null, @(,$cs.Invoke($null,@($game,'cs2'))))
    if ($payload['assets'].ContainsKey('small_image') -or $payload['assets'].ContainsKey('small_text') -or
        !$payload['assets']['large_image']) { throw "Unexpected assets during $phase" }
}
"PASS: $($mapFiles.Count) CS map badges, paths, unknown map and menu cleanup"
$game = Read-Fixture cs2-local-player
$game['player']['team'] = 'CT'
$one = $cs.Invoke($null,@($game,'cs2'))
$game['map']['mode'] = 'premier'
$two = $cs.Invoke($null,@($game,'cs2'))
$same = $assembly.GetType('GamePresence.DiscordSession').GetMethod('SameActivity', $flags)
if ($one.Details -cne $two.Details -or $one.State -cne $two.State -or $same.Invoke($null,@($one,$two))) {
    throw 'A change to the mode tooltip alone must refresh the card'
}
$game['map']['mode'] = 'competitive'
$game['round']['phase'] = 'freezetime'
if ($cs.Invoke($null,@($game,'cs2')).State -cne '14/9/3 · CT 8–6 T · Закупка') { throw 'Wrong buy phase' }
$game['round']['phase'] = 'live'
$game['map']['team_ct']['score'] = 2
$game['map']['team_t']['score'] = 2
Test-CS '' 'early rounds'
$game['map']['team_ct']['score'] = 8
$game['map']['team_t']['score'] = 6
$game['allplayers'] = $json.DeserializeObject('{}')
$all = $game['allplayers']
$all[$game['player']['steamid']] = $game['player']
foreach ($score in 8,12,15,20) {
    $all["mate$score"] = $json.DeserializeObject('{"team":"CT","match_stats":{}}')
    $all["mate$score"]['match_stats']['score'] = $score
}
$all['enemy'] = $json.DeserializeObject('{"team":"T","match_stats":{"score":100}}')
Test-CS 'Тащит' 'team leader excluding opponents'
$stats = $game['player']['match_stats']
$stats['score'] = 15
Test-CS '' 'middle of team'
$stats['score'] = 20
Test-CS '' 'shared top score'
$stats['score'] = 2
$stats['kills'] = 2
$stats['deaths'] = 12
Test-CS 'Фидит' 'last place and low contribution'
$null = $game.Remove('allplayers')
Test-CS 'Фидит' 'low impact without scoreboard'
$game['map']['phase'] = 'warmup'
Test-CS '' 'warmup'
$game['map']['phase'] = 'live'
$game['map']['mode'] = 'deathmatch'
Test-CS '' 'non-round mode'
$game = Read-Fixture cs2-spectating-other
Test-CS '' 'another player'
if ($cs.Invoke($null,@($game,'cs2')).Details -match ' · За ') { throw 'Displayed the observed player side' }

# A single adapter receives alternating local and camera-target frames.
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$adapter = $assembly.GetType('GamePresence.CounterStrikeSnapshot')
$update = $adapter.GetMethod('Update', $instance)
function Read-CSCard($frame) {
    $activity = $update.Invoke($stream, @(,$frame))
    return ,$card.Invoke($null, @(,$activity))
}
foreach ($id in 'cs2','csgo') {
    $stream = $adapter.GetConstructors($instance)[0].Invoke(@($id))
    $own = Read-Fixture cs2-local-player
    $other = Read-Fixture cs2-spectating-other
    $owner = $own['provider']['steamid']
    if ((Read-CSCard $other)['state'] -cne 'CT 8–6 T') { throw "Cold observer inherited stats in $id" }
    $first = Read-CSCard $own
    $camera = Read-CSCard $other
    if ($first['details'] -cne $camera['details'] -or $first['state'] -cne $camera['state'] -or
        $first['assets']['small_image'] -cne $camera['assets']['small_image']) {
        throw "Switching to another player changed the $id card"
    }
    $other['player']['activity'] = 'spectating'
    $other['player']['match_stats']['kills'] = 45
    $other['map']['team_ct']['score'] = 9
    $other['round']['phase'] = 'freezetime'
    $camera = Read-CSCard $other
    if ($camera['details'] -cne $first['details'] -or $camera['state'] -cne '14/9/3 · CT 9–6 T · Закупка') {
        throw "Observer lost local fields or froze the match in $id"
    }
    $other['allplayers'] = $json.DeserializeObject('{}')
    $other['allplayers'][$owner] = $other['player']
    if ((Read-CSCard $other)['state'] -notlike '14/9/3 *') { throw 'Conflicting player ID accepted' }
    $own['map']['team_ct']['score'] = 9
    $own['player']['match_stats']['deaths'] = 10
    $other['allplayers'][$owner] = $own['player']
    if ((Read-CSCard $other)['state'] -notlike '14/10/3 *') { throw 'Own row was not updated while spectating' }
    $null = $other.Remove('allplayers')
    $own['player']['team'] = 'T'
    $own['player']['match_stats']['kills'] = 15
    $null = $own['player']['match_stats'].Remove('assists')
    if ((Read-CSCard $own)['state'] -notlike '14/10/3 *') { throw 'Incomplete row overwrote the last complete stats' }
    $own['player']['match_stats']['assists'] = 4
    $back = Read-CSCard $own
    if ($back['state'] -cne '15/10/4 · CT 9–6 T' -or $back['details'] -notmatch 'За T' -or
        (Read-CSCard $other)['state'] -notlike '15/10/4 *') { throw "Local update lost in $id" }
}
foreach ($boundary in 'gameover','warmup','menu','map','mode','owner','round','score') {
    $own = Read-Fixture cs2-local-player
    $own['map']['round'] = 14
    $null = Read-CSCard $own
    $other = Read-Fixture cs2-spectating-other
    switch ($boundary) {
        'menu'  { $other['player']['activity'] = 'menu' }
        'map'   { $other['map']['name'] = 'de_nuke' }
        'mode'  { $other['map']['mode'] = 'premier' }
        'owner' { $other['provider']['steamid'] = '76561197960265731' }
        'round' { $other['map']['round'] = 1 }
        'score' { $other['map']['team_ct']['score'] = 0 }
        default { $other['map']['phase'] = $boundary }
    }
    $changed = Read-CSCard $other
    $after = Read-CSCard (Read-Fixture cs2-spectating-other)
    if ($boundary -eq 'map' -and ($changed['assets']['small_text'] -cne 'Nuke' -or $after['assets']['small_text'] -cne 'Mirage')) {
        throw 'Badge did not follow the active map'
    }
    if ($changed['state'] -match '/' -or $changed['details'] -match 'За |Тащит' -or
        $after['state'] -cne 'CT 8–6 T' -or $after['details'] -match 'За |Тащит') { throw "Cache leaked across $boundary" }
}
'PASS: camera switches, live score, local row, partial stats, return to play and match resets'
'PASS: Dota and CS labels, both sides, team comparison, incomplete data, observers and Discord formatting'
