# Windows PowerShell. Only synthetic Steam settings in a new test directory.
param([string]$Exe = "$PSScriptRoot\..\bin\Release\GamePresence.exe")
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe))
$type = $assembly.GetType('GamePresence.DotaOptions', $true)
$binding = [Reflection.BindingFlags]'NonPublic,Static'
$save = $type.GetMethod('Save', $binding)
$hasFlag = $type.GetMethod('HasFlag', $binding)
$choose = $type.GetMethod('AccountFromLogin', $binding)
$patch = $type.GetMethod('Enable', $binding)
function Assert-Check([bool]$condition, [string]$reason) {
    if (!$condition) { throw "Dota options: $reason" }
}
$flag = '-gamestateintegration'
foreach ($sample in @($flag, ('dota2.exe -novid "' + $flag + '"'), ("dota2.exe " + $flag + ' -console'))) {
    Assert-Check ($hasFlag.Invoke($null,@($sample))) 'Missed option'
}
foreach ($sample in @('', '-othergamestateintegration', '-gamestateintegration2', '+echo "abc -gamestateintegration test"')) {
    Assert-Check (!$hasFlag.Invoke($null,@($sample))) 'False flag detection'
}
$users = '"users" { "76561197960265729" { "AccountName" "alpha" } "76561197960265730" { "AccountName" "bravo" } }'
Assert-Check ($choose.Invoke($null,@($users,'BRAVO')) -eq 2) 'Wrong account'
Assert-Check ($choose.Invoke($null,@($users,'')) -eq 0) 'Ambiguous account guessed'
Assert-Check ($choose.Invoke($null,@($users,'missing')) -eq 0) 'Unknown account guessed'

$head = '"UserLocalConfigStore" { "Software" { "valve" { "steam" { "apps" {' + [Environment]::NewLine
$other = '"730" { "LaunchOptions" "-novid" } // unrelated: "570" { }' + [Environment]::NewLine
$tail = '} } } } }'
$original = $head + $other + '"570" { "Nested" { "LaunchOptions" "other" } "LaunchOptions" "-novid +exec \"path test.cfg\"" }' + $tail
$expected = $original.Replace('test.cfg\""','test.cfg\" -gamestateintegration"')
$dir = [IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ('DotaOptions-' + [Guid]::NewGuid().ToString('N')))).FullName
$path = [IO.Path]::Combine($dir, 'localconfig.vdf')
$closed = [Func[bool]]{ return $false }
$open = [Func[bool]]{ return $true }
try {
    [IO.File]::WriteAllText($path, $original, [Text.UTF8Encoding]::new($true))
    $oldHash = (Get-FileHash -LiteralPath $path).Hash
    $refused = $false
    try { $save.Invoke($null,@($path,$open)) } catch { $refused = $true }
    Assert-Check ($refused -and (Get-FileHash -LiteralPath $path).Hash -eq $oldHash) 'Changed settings while Steam was running'
    Assert-Check ($save.Invoke($null,@($path,$closed))) 'Missing update'
    Assert-Check ([IO.File]::ReadAllText($path) -ceq $expected) 'Changed unrelated data or launch options'
    Assert-Check ([IO.File]::ReadAllBytes($path)[0] -eq 239) 'BOM lost'
    Assert-Check (!$save.Invoke($null,@($path,$closed))) 'Repeated update'
    $backups = @(Get-ChildItem -LiteralPath $dir -Filter '*.bak')
    Assert-Check ($backups.Count -eq 1 -and (Get-FileHash -LiteralPath $backups[0].FullName).Hash -eq $oldHash) 'Original backup missing'
    foreach ($entry in @('', '"570" {}', '"570" { "LaunchOptions" "" }', '"570" { "lastplayed" "42" }')) {
        $text = ($head + $other + $entry + $tail).Replace([Environment]::NewLine,"`n")
        $result = $patch.Invoke($null,@($text))
        Assert-Check ($result -match '"LaunchOptions"\s+"-gamestateintegration"' -and !$result.Contains("`r")) 'Missing setting insertion or wrong line endings'
        Assert-Check ($patch.Invoke($null,@($result)) -ceq $result) 'Duplicate flag'
    }
    foreach ($text in @($original.Substring(0,$original.Length-1), ($head + '"570" {} "570" {}' + $tail),'"other" {}')) {
        $failed = $false
        try { $null = $patch.Invoke($null,@($text)) } catch { $failed = $true }
        Assert-Check $failed 'Unexpected VDF structure accepted'
    }
    'PASS: launch flag, user selection, Steam exit guard, atomic edit and backup, encoding, retry and malformed VDF'
} finally {
    foreach ($file in (Get-ChildItem -LiteralPath $dir -File)) {
        if ($file.Name -match '^localconfig\.vdf(\.gamepresence-[a-f0-9]{32}\.(bak|tmp))?$') {
            Remove-Item -LiteralPath $file.FullName
        }
    }
    [IO.Directory]::Delete($dir)
}
