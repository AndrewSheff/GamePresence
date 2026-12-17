# Entirely synthetic saves. No real game folders, processes, network or Discord.
param([string]$Exe = "$PSScriptRoot\..\bin\Release\GamePresence.exe")
$ErrorActionPreference = 'Stop'
$asm = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe).Path)
$static = [Reflection.BindingFlags]'Static,NonPublic'
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$save = $asm.GetType('GamePresence.StardewSave',$true)
$progress = $asm.GetType('GamePresence.StardewProgress',$true)
$day = $asm.GetType('GamePresence.StardewDay',$true)
$format = $asm.GetType('GamePresence.StardewCard',$true)
$reader = $asm.GetType('GamePresence.StardewPresence',$true)
$metric = $asm.GetType('GamePresence.FarmMetric',$true)
$lang = $asm.GetType('GamePresence.Strings').GetMethod('Use',$static)
$payload = $asm.GetType('GamePresence.DiscordSession').GetMethod('BuildActivity',$static)
$now = [DateTimeOffset]::new(2026,12,1,9,0,0,[TimeSpan]::Zero)
$start = $now.AddMinutes(-14)
$stop = [Threading.CancellationToken]::None
$utf8 = [Text.UTF8Encoding]::new($false)
$folder = [IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ('gp-farm-'+[Guid]::NewGuid().ToString('N')))).FullName
function Assert-That($condition,$why) { if (!$condition) { throw $why } }
function Get-Field($target,$name) { return ,$target.GetType().GetField($name,$instance).GetValue($target) }
function Get-Keys($name) { $progress.GetField($name,$static).GetValue($null) }
function New-Pair($key,$value) { "<item><key><string>$key</string></key><value><int>$value</int></value></item>" }
function New-Fish($key,$n) {
    "<item><key><string>(O)$key</string></key><value><ArrayOfInt><int>$n</int><int>78</int></ArrayOfInt></value></item>"
}
function New-Xml([int]$date,[hashtable]$changes=@{}) {
    $v = @{
        farm=4242; year=2; season='spring'; house=2; version='1.6.15'; time=230400000+$date
        mine=100; fish=(New-Fish 128 318); food=''; shipped=''; craft=''; mail=''; friends=''; monsters=0; kills=''
        skills=10; combat=5; waivers=0; walnuts=0; buildings=''; hands=''
    }
    foreach ($key in $changes.Keys) { $v[$key]=$changes[$key] }
    return @"
<SaveGame xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
<player><name>PRIVATE_NAME</name><farmName>PRIVATE_FARM</farmName><favoriteThing>PRIVATE_TEXT</favoriteThing>
<houseUpgradeLevel>$($v.house)</houseUpgradeLevel><millisecondsPlayed>$($v.time)</millisecondsPlayed>
<deepestMineLevel>$($v.mine)</deepestMineLevel><fishCaught>$($v.fish)$(New-Fish PRIVATE_MOD 120)</fishCaught>
<recipesCooked>$($v.food)</recipesCooked><basicShipped>$($v.shipped)</basicShipped>
<craftingRecipes>$($v.craft)</craftingRecipes><friendshipData>$($v.friends)</friendshipData>
<mailReceived>$($v.mail)</mailReceived><stats><Values>$(New-Pair monstersKilled $v.monsters)</Values>
<specificMonstersKilled>$($v.kills)</specificMonstersKilled></stats>
<farmingLevel>$($v.skills)</farmingLevel><fishingLevel>10</fishingLevel><miningLevel>$($v.skills)</miningLevel>
<foragingLevel>10</foragingLevel><combatLevel>$($v.combat)</combatLevel></player>
<locations><GameLocation xsi:type="Farm"><buildings>$($v.buildings)</buildings></GameLocation></locations>
<farmhands>$($v.hands)</farmhands><uniqueIDForThisGame>$($v.farm)</uniqueIDForThisGame>
<dayOfMonth>$date</dayOfMonth><currentSeason>$($v.season)</currentSeason><year>$($v.year)</year>
<perfectionWaivers>$($v.waivers)</perfectionWaivers><goldenWalnutsFound>$($v.walnuts)</goldenWalnutsFound>
<gameVersion>$($v.version)</gameVersion></SaveGame>
"@
}
function Read-Xml([string]$xml) {
    $stream = [IO.MemoryStream]::new($utf8.GetBytes($xml))
    try { return $save.GetMethod('Parse',$static).Invoke($null,@($stream,$stop)) } finally { $stream.Dispose() }
}
function Compare-Saves($a,$b,[int]$count=1) {
    return $day.GetMethod('Compare',$static).Invoke($null,@($a,$b,$count))
}
function Get-Card($after,$story,[string]$key='Perfection',[bool]$fun=$true) {
    return $format.GetMethod('Create',$static).Invoke($null,@($after,$story,[Enum]::Parse($metric,$key),$fun,$start))
}
function Get-Current([int]$sec,[int]$gameId=65,[DateTimeOffset]$since=$start) {
    return $reader.GetMethod('Read',$instance).Invoke($feed,@([string]$folder,$gameId,$since,$now.AddSeconds($sec),$stop))
}
function Write-Data([string]$path,[string]$body,[int]$sec) {
    [IO.File]::WriteAllText($path,$body,$utf8)
    [IO.File]::SetLastWriteTimeUtc($path,$now.AddSeconds($sec).UtcDateTime)
}
try {
    $lang.Invoke($null,@('ru'))
    foreach ($bad in @('<SaveGame>','<Farmer/>',(New-Xml 30),(New-Xml 2 @{season='secret'}),(New-Xml 2 @{version='1.5.6'}),
        ('<!DOCTYPE SaveGame [<!ENTITY private "not allowed">]>'+(New-Xml 2)))) {
        Assert-That ($null -eq (Read-Xml $bad)) 'Invalid save accepted'
    }
    $a = Read-Xml (New-Xml 16)
    $today = New-Xml 17 @{fish=(New-Fish 128 341)}
    $b = Read-Xml $today
    $story = Compare-Saves $a $b
    $card = Get-Card $b $story Fish
    Assert-That ($card.IsSnapshot -and !$card.IsInMatch -and $card.StartedAt -eq $start) 'Wrong activity type'
    Assert-That ($card.State -ceq 'Клёвый день · 23 рыбы' -and $card.Details.EndsWith('1/72')) 'Fish count, record size or category mismatch'
    $rpc = $payload.Invoke($null,@(,$card))
    Assert-That ($rpc.name -ceq 'Stardew Valley' -and $rpc.assets.large_image.EndsWith('/farm-02.png') -and $rpc.assets.small_image.EndsWith('/day-0.png')) 'RPC artwork'
    Assert-That (($rpc | ConvertTo-Json -Depth 5) -notmatch 'PRIVATE|4242|SaveGame|xml|_old') 'Private data in RPC'
    Assert-That ($card.IconHint -match '64 ч' -and $card.BadgeHint -match '16 весны') 'Tooltip dates or hours'
    Assert-That ((Get-Card $b $story Mine $false).Details -ceq 'Год 2 · Шахта · 100/120') 'Literal focus'
    Assert-That ((Get-Card $b $null).BadgeKey -eq $null -and (Get-Card $b $null).State -eq '17 весны · 64 ч') 'First save fabricated a highlight'
    foreach ($other in @((New-Xml 18),(New-Xml 17 @{farm=2024}),(New-Xml 17 @{time=3}),(New-Xml 17 @{fish=(New-Fish 128 9)}))) {
        Assert-That ($null -eq (Compare-Saves $a (Read-Xml $other))) 'Bad baseline accepted'
    }
    $winter = Read-Xml (New-Xml 28 @{year=1;season='winter';time=146000000})
    Assert-That ($null -ne (Compare-Saves $winter (Read-Xml (New-Xml 1)))) 'Year rollover'
    $cases = @{
        Legend=@{fish=((New-Fish 128 341)+(New-Fish 163 1));mine=120}
        Bottom=@{mine=120;monsters=15}; Home=@{house=3}; MaxSkill=@{combat=10}
        Goal=@{kills=(New-Pair 'Mummy' 100)}; Duel=@{kills=(New-Pair 'Green Slime' 1);monsters=1}
        Club=@{mail=(('ccCraftsRoom','ccPantry','ccBoilerRoom','ccVault','ccFishTank','ccBulletin' | ForEach-Object {"<string>$_</string>"}) -join '')}
        Pumpkins=@{shipped=(New-Pair 276 84)}; Gus=@{food=((New-Pair 194 1)+(New-Pair 195 5)+(New-Pair 196 1))}
        Quiet=@{}; Deep=@{mine=220}; Boss=@{monsters=60}
    }
    foreach ($key in $cases.Keys) {
        $sample = Read-Xml (New-Xml 17 $cases[$key])
        Assert-That ((Get-Field (Compare-Saves $a $sample) Key) -ceq $key) "Wrong priority $key"
    }
    Assert-That ((Get-Field (Compare-Saves $a $b 7) Key) -eq 'Week') 'Session weeks'
    $partial = Read-Xml ((New-Xml 17).Replace('<friendshipData></friendshipData>',''))
    Assert-That ((Get-Field $partial Perfection) -eq -1 -and (Get-Card $partial $null).Details -notmatch '%') 'Unknown score presented as confirmed'
    'PASS: farm XML, privacy, both lines, progression, rollback, annual rollover and highlights'

    Assert-That (@(Get-Keys Fish).Length -eq 72 -and @(Get-Keys Food).Length -eq 81 -and @(Get-Keys Shipping).Length -eq 154) 'Collection totals'
    $guild = $progress.GetField('Groups',$static).GetValue($null)
    $maxKills = foreach ($group in $guild) { New-Pair $group[0] 1000 }
    $friends = @(Get-Keys Datable) + @(Get-Keys Villagers)
    $complete = @{
        fish=((Get-Keys Fish | ForEach-Object {New-Fish $_ 1}) -join '')
        food=((Get-Keys Food | ForEach-Object {New-Pair $_ 1}) -join '')
        shipped=((Get-Keys Shipping | ForEach-Object {New-Pair $_ 1}) -join '')
        craft=((1..149 | ForEach-Object {New-Pair "Craft$_" 1}) -join '')
        kills=($maxKills -join ''); walnuts=130; mine=120; combat=10
        friends=(($friends | ForEach-Object {"<item><key><string>$_</string></key><value><Friendship><Points>2500</Points></Friendship></value></item>"}) -join '')
        mail='<string>gotMaxStamina</string>'
        buildings=((Get-Keys Landmarks | ForEach-Object {"<Building><buildingType>$_</buildingType></Building>"}) -join '')
    }
    $full = Read-Xml (New-Xml 17 $complete)
    Assert-That ((Get-Field $full Perfection) -eq 100) 'Missing components of perfection'
    $complete.food=''
    Assert-That ((Get-Field (Read-Xml (New-Xml 17 $complete)) Perfection) -eq 90) 'Cooking weight'
    $complete.waivers=3
    Assert-That ((Get-Field (Read-Xml (New-Xml 17 $complete)) Perfection) -eq 93) 'Waivers'
    $complete.hands=((New-Xml 17 @{food=((Get-Keys Food | ForEach-Object {New-Pair $_ 1}) -join '')}) -split '<player>|</player>')[1]
    $complete.hands='<Farmer>'+$complete.hands+'</Farmer>'
    $coop = Read-Xml (New-Xml 17 $complete)
    Assert-That ((Get-Field $coop Perfection) -eq 100 -and (Get-Card $coop $null Cooking).Details.EndsWith('0/81')) 'Shared perfection or host attribution'
    foreach ($culture in 'ru','en') {
        $lang.Invoke($null,@($culture))
        foreach ($m in [Enum]::GetValues($metric)) {
            foreach ($i in 0..7) {
                $ex = $format.GetMethod('Example',$static).Invoke($null,@($m,$true,$i,0))
                Assert-That (!!$ex.Details -and !!$ex.State) 'Missing rank'
            }
        }
        foreach ($moment in $format.GetField('Stories',$static).GetValue($null)) {
            if (!$moment) {continue}
            foreach ($tone in $true,$false) {
                $data = Get-Card $b $moment Perfection $tone
                Assert-That ($data.State -notmatch '\{|\}|\|' -and !!$data.BadgeHint) 'Bad localization'
                if ($culture -eq 'en') { Assert-That (($data | ConvertTo-Json) -notmatch '[а-яё]') 'Russian text in English' }
            }
        }
    }
    'PASS: collection lists, waivers, multiplayer totals, localized titles and day stories'
    $lang.Invoke($null,@('ru'))
    $feed = [Activator]::CreateInstance($reader,$true)
    $dir = [IO.Directory]::CreateDirectory((Join-Path $folder 'Farm_Name_4242')).FullName
    $main = Join-Path $dir 'Farm_Name_4242'
    $info = Join-Path $dir 'SaveGameInfo'
    Write-Data ($main+'_old') (New-Xml 16) -1200
    Write-Data $main $today -1000
    Write-Data $info '<Farmer/>' -1000
    Assert-That ($null -eq (Get-Current 1)) 'Prior game launch'
    Write-Data $main $today 0
    Assert-That ($null -eq (Get-Current 1)) 'Missing paired save'
    Write-Data $info '<Farmer/>' 0
    $fresh=Get-Current 2
    Assert-That ($fresh.State -eq $card.State -and $fresh.StartedAt -eq $start) 'Lost the previous day backup'
    Write-Data $main '<SaveGame>' 14
    Write-Data $info '<Farmer/>' 14
    Assert-That ($null -eq (Get-Current 15)) 'Truncated latest write'
    Write-Data $main (New-Xml 18 @{fish=(New-Fish 128 342)}) 14
    $fresh=Get-Current 16
    Assert-That ($fresh.State.EndsWith('1 рыба') -and $fresh.StartedAt -eq $start) 'Read retry or stable game timer'
    Assert-That ($null -eq (Get-Current 1814)) 'Save did not expire'
    Assert-That ($null -eq (Get-Current 17 99 ($now.AddSeconds(15)))) 'Stale data on restart'
    'PASS: save pair, backups, partial file retries, expiry and game PID reset'
} finally {
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
}
