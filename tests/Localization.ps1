# Synthetic cards and an off-screen settings dialog. No live pipe or disk settings writes.
param([string]$Exe = "$PSScriptRoot\..\bin\Release\GamePresence.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Configuration
Add-Type -AssemblyName System.Web.Extensions
[Windows.Forms.Application]::EnableVisualStyles()
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Exe).Path)
$static = [Reflection.BindingFlags]'Static,NonPublic'
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$strings = $assembly.GetType('GamePresence.Strings')
$use = $strings.GetMethod('Use', $static)
$get = $strings.GetMethod('Get', $static)
$cards = $assembly.GetType('GamePresence.DemoCards').GetMethod('Create', $static)
$build = $assembly.GetType('GamePresence.DiscordSession').GetMethod('BuildActivity', $static)
$ru = $strings.GetField('Russian', $static).GetValue($null)
$en = $strings.GetField('English', $static).GetValue($null)
if (Compare-Object @($ru.Keys) @($en.Keys) -CaseSensitive) { throw 'Locale keys differ' }
foreach ($key in $en.Keys) {
    if ([string]::IsNullOrWhiteSpace($ru[$key]) -or [string]::IsNullOrWhiteSpace($en[$key]) -or
        $en[$key] -match '[А-Яа-яёЁ]') { throw "Missing translation for $key" }
    $left = [regex]::Matches($ru[$key], '\{\d+\}') | ForEach-Object Value
    $right = [regex]::Matches($en[$key], '\{\d+\}') | ForEach-Object Value
    if (($left -join ',') -cne ($right -join ',')) { throw "Different format arguments for $key" }
}
foreach ($file in Get-ChildItem -LiteralPath "$PSScriptRoot\..\src" -Filter '*.cs' -Recurse) {
    foreach ($hit in [regex]::Matches([IO.File]::ReadAllText($file.FullName), 'Strings\.Get\("([^"]+)"\)')) {
        if (!$en.ContainsKey($hit.Groups[1].Value)) { throw "Unknown key $hit in $file" }
    }
}
function Field($obj, $name) { return ,$obj.GetType().GetField($name, $instance).GetValue($obj) }
function Set-Field($obj, $name, $value) { $obj.GetType().GetField($name, $instance).SetValue($obj, $value) }
$thread = [Threading.Thread]::CurrentThread
$previous = $thread.CurrentUICulture
$window = $null
try {
    foreach ($culture in 'en-US','ru-RU','ru-KZ','fr-FR') {
        $thread.CurrentUICulture = [Globalization.CultureInfo]::GetCultureInfo($culture)
        foreach ($preference in 'auto','en','ru','invalid') {
            $use.Invoke($null, @($preference))
            $russian = $preference -eq 'ru' -or ($preference -notin 'ru','en' -and $culture.StartsWith('ru-'))
            $examples = $cards.Invoke($null, @())
            $expected = if ($russian) { 'За Свет', 'За CT', 'Рейтинг', 'Призрак Сети', 'Свой в долине' } else { 'Radiant', 'Playing CT', 'Ranked', 'Net ghost', 'Valley local' }
            for ($i = 0; $i -lt $expected.Count; $i++) {
                $payload = $build.Invoke($null,@(,$examples[$i]))
                if (!$payload['details'].Contains($expected[$i])) { throw "$culture/$preference wrong demo $i" }
                if (!$russian -and ($payload | ConvertTo-Json -Depth 5) -match '[А-Яа-яёЁ]') { throw 'Russian text in English RPC' }
            }
        }
    }
    $thread.CurrentUICulture = [Globalization.CultureInfo]::GetCultureInfo('en-US')
    $main = $assembly.GetType('GamePresence.MainWindow')
    $window = $main.GetConstructors($instance)[0].Invoke(@('locale-test-', $null, $null))
    $settings = Field $window 'settings'
    $settings.Language = 'auto'
    $settings.DotaView = 'Moments'
    $settings.DotaHideStats = $false
    $settings.PreviewOnly = $true
    $settings.ApplicationId = '777'
    $settings.DotaApplicationId = '888'
    $settings.DotaFolder = 'synthetic'
    # Exercise the actual Save button, intercepting persistence before the provider writes user.config.
    $saved = [Collections.Generic.List[string]]::new()
    $settings.add_SettingsSaving({ param($sender, $eventArgs)
        $eventArgs.Cancel = $true
        $saved.Add($sender.Language)
    })
    Set-Field $window 'sourceIndex' ($main.GetField('Sources',$static).GetValue($null).Length)
    $main.GetMethod('ApplyLanguage',$instance).Invoke($window,@())
    $window.StartPosition = 'Manual'
    $window.Location = [Drawing.Point]::new(-9000,-9000)
    $window.ShowInTaskbar = $false
    $window.Show()
    $toggle = Field $window 'toggle'
    $toggle.PerformClick()
    if ((Field $window 'session') -or (Field $window 'monitor')) { throw 'Preview opened a real connection' }
    foreach ($choice in 1,2,0) {
        $timer = [Windows.Forms.Timer]::new()
        $timer.Interval = 50
        $timer.add_Tick({
            $dialog = [Windows.Forms.Application]::OpenForms | Where-Object { $_.GetType().Name -eq 'SettingsDialog' } | Select-Object -First 1
            if (!$dialog) { return }
            $timer.Stop()
            (Field $dialog 'language').SelectedIndex = $choice
            if ($choice -eq 1) {
                $options = Field $dialog 'dotaCard'
                $options.GetType().GetField('View',$instance).SetValue($options, [Enum]::Parse($assembly.GetType('GamePresence.DotaView'), 'Stats'))
                $options.GetType().GetField('Metric',$instance).SetValue($options, [Enum]::Parse($assembly.GetType('GamePresence.DotaMetric'), 'Economy'))
                $options.GetType().GetField('LogoFirst',$instance).SetValue($options, $true)
                Set-Field $dialog 'dotaCard' $options
            }
            $dialog.AcceptButton.PerformClick()
        })
        try {
            $timer.Start()
            (Field $window 'options').PerformClick()
        } finally { $timer.Dispose() }
        [Windows.Forms.Application]::DoEvents()
        $expectedLanguage = @('auto','ru','en')[$choice]
        $expectedText = if ($choice -eq 1) { 'Выключить' } else { 'Disable' }
        if ($saved.Count -eq 0 -or $saved[$saved.Count-1] -ne $expectedLanguage -or $toggle.Text -cne $expectedText) {
            throw "Save or language refresh failed for $expectedLanguage"
        }
        $details = (Field (Field $window 'report') 'Activity').Details
        if (($details -match 'За Свет') -ne ($choice -eq 1)) { throw 'Demo card did not refresh' }
        if ($settings.DotaView -ne 'Stats' -or $settings.DotaMetric -ne 'Economy' -or !$settings.DotaLogoFirst -or
            $details -notmatch '543 GPM' -or (Field (Field $window 'report') 'Activity').BadgeKey -ne 'puck') {
            throw "Dota settings at $choice ($($settings.DotaView), $($settings.DotaMetric), $($settings.DotaLogoFirst)) produced $details"
        }
        if ($settings.DotaApplicationId -ne '888' -or $settings.DotaFolder -ne 'synthetic' -or !$settings.PreviewOnly) {
            throw 'Changing language overwrote another preference'
        }
    }
    $window.Close()
    [Windows.Forms.Application]::DoEvents()
    if (!$window.IsDisposed) { throw 'Window stayed open' }
    "PASS: $($en.Count) translations, Windows UI language, explicit choices, settings save event and live demo refresh"
} finally {
    if ($window) { $window.Dispose() }
    $thread.CurrentUICulture = $previous
}
