# Windows PowerShell -STA. Render the embedded examples off-screen, without starting the monitor or Discord.
param([string]$Exe = "$PSScriptRoot\..\bin\Release\GamePresence.exe",
    [ValidateSet('ru','en')][string]$Language = 'ru')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Web.Extensions
[Windows.Forms.Application]::EnableVisualStyles()
$exePath = (Resolve-Path -LiteralPath $Exe).Path
$assembly = [Reflection.Assembly]::LoadFrom($exePath)
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$windowType = $assembly.GetType('GamePresence.MainWindow')
$directory = [IO.Directory]::CreateDirectory("$PSScriptRoot\..\obj\preview\$Language").FullName

function Set-Field($obj, $name, $value) {
    $obj.GetType().GetField($name, $instance).SetValue($obj, $value)
}
function Read-Field($obj, $name) {
    return ,$obj.GetType().GetField($name, $instance).GetValue($obj)
}
function Save-View($form, $name) {
    if (!$form.Visible) {
        $form.StartPosition = 'Manual'
        $form.Location = [Drawing.Point]::new(-9000,-9000)
        $form.ShowInTaskbar = $false
        $form.Show()
    }
    [Windows.Forms.Application]::DoEvents()
    foreach ($control in $form.Controls) {
        if ($control.Visible -and !$form.ClientRectangle.Contains($control.Bounds)) { throw "Clipped control in $name" }
    }
    $image = [Drawing.Bitmap]::new($form.Width, $form.Height)
    try {
        $form.DrawToBitmap($image, [Drawing.Rectangle]::new(0, 0, $form.Width, $form.Height))
        $image.Save((Join-Path $directory ($name+'.png')), [Drawing.Imaging.ImageFormat]::Png)
    } finally { $image.Dispose() }
}
function Update-View {
    $windowType.GetMethod('UpdateView', $instance).Invoke($window, @())
}

$window = $windowType.GetConstructors($instance)[0].Invoke(@('preview-test-', $null, $null))
try {
    $window.Icon = [Drawing.Icon]::ExtractAssociatedIcon($exePath)
    $prefs = Read-Field $window 'settings'
    # Use in-memory values only. The settings dialog is disposed without saving.
    $prefs.ApplicationId = $prefs.GetType().GetField('DefaultId', [Reflection.BindingFlags]'Static,NonPublic').GetRawConstantValue()
    $prefs.PreviewOnly = $false
    $prefs.DotaView = 'Moments'
    $prefs.DotaMetric = 'Participation'
    $prefs.DotaHideStats = $prefs.DotaLogoFirst = $false
    $prefs.StardewMetric = 'Perfection'
    $prefs.StardewPlayful = $true
    $prefs.CyberpunkView = 'Events'
    $prefs.CyberpunkFeatures = 'All'
    $prefs.CounterStrikeFolder = $prefs.DotaFolder = ''
    $prefs.Language = $Language
    $windowType.GetMethod('ApplyLanguage', $instance).Invoke($window,@())
    $examples = Read-Field $window 'examples'
    Update-View
    # A demo source skips the Steam settings check while the hidden form gets focus.
    $sources = $windowType.GetField('Sources',[Reflection.BindingFlags]'Static,NonPublic').GetValue($null)
    Set-Field $window 'sourceIndex' $sources.Length
    $window.StartPosition = 'Manual'
    $window.Location = [Drawing.Point]::new(-9000,-9000)
    $window.ShowInTaskbar = $false
    $window.Show()
    [Windows.Forms.Application]::DoEvents()
    $fn = [Activator]::CreateInstance($assembly.GetType('GamePresence.FortniteDialog'), $true)
    try {
        Save-View $fn 'fortnite'
        $games = Read-Field $fn games
        $tabs = Read-Field $fn tabs
        $phases = Read-Field $fn phases
        $playful = Read-Field $fn playful
        foreach ($i in 0..4) {
            $games[$i].PerformClick()
            $tabs[0].PerformClick()
            $last = 0
            foreach ($step in $phases) {
                if (!$step.Enabled) { if ($i -ne 0) { throw 'Missing match phase' }; continue }
                $step.PerformClick()
                $frame = Read-Field $fn sample
                $activity = Read-Field $frame Card
                if ($activity.IsInMatch -or $activity.IsSnapshot -or $activity.GameId -ne 'fortnite' -or
                    (Read-Field $frame Duration) -le $last) { throw 'Fortnite demo data or timing' }
                $last = Read-Field $frame Duration
                if ($Language -eq 'en' -and ($activity.Details+$activity.State+$activity.IconHint+$activity.BadgeHint) -match '[А-Яа-яёЁ]') {throw 'Untranslated Fortnite text'}
            }
            $tabs[1].PerformClick()
            $end = Read-Field $fn sample
            $place = @(73,4,2,1,1)[$i]
            if (!(Read-Field $end Card).Details.EndsWith("#$place") -or (Read-Field $end Won) -ne ($place -eq 1)) { throw 'Team placement' }
            if ($i -eq 4) { Save-View $fn 'fortnite-result' }
            $tabs[2].PerformClick()
            $aggregate = Read-Field $fn sample
            if ((Read-Field $aggregate Wins) -ne @(0,0,0,1,2)[$i] -or (Read-Field $aggregate Kills) -ne @(0,3,9,14,24)[$i] -or
                !(Read-Field $aggregate Card).State.Contains([string]($i+1))) {throw 'Future or duplicate match in session totals' }
            $playful.Checked = $false
            if ((Read-Field (Read-Field $fn sample) Card).Details -notmatch ($i+1)) {throw 'Missing session size'}
            $playful.Checked = $true
        }
        Save-View $fn 'fortnite-session'
        if ((Read-Field $window session) -or (Read-Field $window monitor) -or (Read-Field $window enabled)) {throw 'Demo started live integration'}
        'PASS: local Fortnite demo, all phases, match results, caption toggle and session totals'
    } finally { $fn.Dispose() }
    $dotaOptions = $prefs.GetType().GetProperty('DotaCard', $instance).GetValue($prefs)
    $dota = $assembly.GetType('GamePresence.DotaDialog').GetConstructors($instance)[0].Invoke(@(,$dotaOptions))
    try {
        Save-View $dota 'dota2-settings'
        $scenes = Read-Field $dota 'scene'
        $modes = Read-Field $dota 'modes'
        $metric = Read-Field $dota 'metric'
        if ($scenes.Items.Count -ne 12 -or $modes.Length -ne 3 -or $metric.Items.Count -ne 3) { throw 'Missing Dota controls' }
        foreach ($index in 0..11) {
            $scenes.SelectedIndex = $index
            $card = Read-Field $dota 'card'
            if (($index -eq 11) -eq [bool]$card.ArtworkKey) { throw "Dota observer or portrait error $index" }
            if ($index -in 3,4,9) { Save-View $dota ("dota2-scene-" + $index) }
        }
        $scenes.SelectedIndex = 0
        $modes[1].PerformClick()
        if (!$metric.Enabled -or (Read-Field $dota card).Details -notmatch '67%') { throw 'Dota stats view' }
        $metric.SelectedIndex = 2
        if ((Read-Field $dota card).Details -notmatch '543 GPM') { throw 'Dota stat selector' }
        Save-View $dota 'dota2-stats'
        (Read-Field $dota hide).Checked = $true
        if ($metric.Enabled -or (Read-Field $dota card).State -match '7/2/9') { throw 'Dota privacy switch' }
        (Read-Field $dota hide).Checked = $false
        $modes[2].PerformClick()
        (Read-Field $dota portrait).Checked = $false
        if ((Read-Field $dota card).BadgeKey -ne 'puck' -or $metric.Enabled) { throw 'Dota classic preview' }
        if ($prefs.DotaView -ne 'Moments' -or $prefs.DotaLogoFirst) { throw 'Preview saved Dota options' }
    } finally { $dota.Dispose() }
    $custom = $assembly.GetType('GamePresence.CyberpunkDialog').GetConstructors($instance)[0].Invoke(@(
        $prefs.CyberpunkView, $prefs.CyberpunkFeatures
    ))
    try {
        Save-View $custom 'cyberpunk-settings'
        $scenes = Read-Field $custom 'scene'
        $builds = Read-Field $custom 'build'
        $modes = Read-Field $custom 'mode'
        if ($scenes.Items.Count -ne 12 -or $builds.Items.Count -ne 16 -or $modes.Items.Count -ne 3) { throw 'Missing options' }
        foreach ($index in 0..15) {
            $builds.SelectedIndex = $index
            if (!(Read-Field $custom 'badge')) { throw "Missing build icon $index" }
        }
        foreach ($index in 0..11) {
            $scenes.SelectedIndex = $index
            if (((Read-Field $custom 'card') -eq $null) -ne ($index -eq 11)) { throw "Bad scene $index" }
        }
        $scenes.SelectedIndex = 1
        $modes.SelectedIndex = 1
        Save-View $custom 'cyberpunk-progress'
        $modes.SelectedIndex = 2
        foreach ($box in $custom.Controls) {
            if ($box -is [Windows.Forms.CheckBox]) { $box.Checked = $false }
        }
        if ((Read-Field $custom 'badge') -or (Read-Field $custom 'card').ArtworkKey) { throw 'Privacy toggle failed' }
        Save-View $custom 'cyberpunk-private'
    } finally { $custom.Dispose() }
    $farm = $assembly.GetType('GamePresence.StardewDialog').GetConstructors($instance)[0].Invoke(@(
        $prefs.StardewMetric, $prefs.StardewPlayful
    ))
    try {
        Save-View $farm 'stardew-settings'
        $stage = Read-Field $farm stage
        $story = Read-Field $farm story
        $stats = Read-Field $farm stats
        $tone = Read-Field $farm playful
        if ($stage.Items.Count -ne 8 -or $stats.Count -ne 6 -or $story.Items.Count -lt 33) { throw 'Missing farm scenarios' }
        foreach ($i in 0..7) {
            $stage.SelectedIndex = $i
            foreach ($button in $stats) { $button.PerformClick() }
        }
        $stage.SelectedIndex = 5
        $stats[0].PerformClick()
        $top = (Read-Field $farm card).Details
        foreach ($i in 0..($story.Items.Count-1)) {
            $story.SelectedIndex = $i
            $card = Read-Field $farm card
            if (!$card.State -or $card.Details -cne $top) { throw 'Daily preview changed the career title' }
        }
        if (Read-Field $farm badge) { throw 'Badge without two mornings' }
        $story.SelectedIndex = 17
        Save-View $farm 'stardew-late'
        $tone.Checked = $false
        $stats[1].PerformClick()
        if ((Read-Field $farm card).Details -notmatch '64/72') { throw 'Career focus did not update' }
        Save-View $farm 'stardew-stats'
        $farmSaveType = $assembly.GetType('GamePresence.StardewSave')
        $farmSave = [Activator]::CreateInstance($farmSaveType,$true)
        Set-Field $farmSave Year 2
        Set-Field $farmSave Season 2
        Set-Field $farmSave Day 17
        Set-Field $farmSave House 1
        Set-Field $farmSave Played ([long]230400000)
        Set-Field $farmSave Perfection 35
        Set-Field $farmSave Player ([Activator]::CreateInstance($assembly.GetType('GamePresence.StardewProgress'),$true))
        $snapshot = $assembly.GetType('GamePresence.StardewCard').GetConstructors($instance)[0].Invoke(@($farmSave,$null,[DateTimeOffset]::UtcNow))
        $farm.GetType().GetMethod('ShowSave',$instance).Invoke($farm,@($snapshot))
        if ($story.Enabled -or $stats[0].Text -notmatch '35%' -or (Read-Field $farm badge)) { throw 'Player preview uses a sample' }
        Save-View $farm 'stardew-save'
        $stage.SelectedIndex = 3
        if (!$story.Enabled -or $story.SelectedIndex -ne 17) { throw 'Did not restore sample selection' }
    } finally { $farm.Dispose() }
    Set-Field $window 'sourceIndex' 0
    Save-View $window 'off'
    Set-Field $window 'sourceIndex' $sources.Length
    if ((Read-Field $window 'enabled') -or (Read-Field $window 'clock').Enabled) { throw 'Active on load' }
    $dialog = $assembly.GetType('GamePresence.SettingsDialog').GetConstructors($instance)[0].Invoke(@($prefs, $examples, 0))
    try {
        Save-View $dialog 'settings'
        $tabs = Read-Field $dialog 'tabs'
        $tabs[1].PerformClick()
        Save-View $dialog 'settings-games'
        $tabs[2].PerformClick()
        if (!(Read-Field $dialog identity).Visible -or (Read-Field $dialog source).Visible) { throw 'Wrong Discord settings page' }
        Save-View $dialog 'settings-discord'
        $tabs[0].PerformClick()
        $source = Read-Field $dialog 'source'
        $languageBox = Read-Field $dialog 'language'
        if ($languageBox.Items.Count -ne 3 -or $languageBox.SelectedItem -cne @{'ru'='Русский'; 'en'='English'}[$Language]) {
            throw 'Wrong language selection'
        }
        $identity = Read-Field $dialog 'identity'
        if ($source.Items[7] -cne 'Fortnite' -or $identity.Items[7] -cne 'Fortnite') { throw 'Missing Fortnite source or ID' }
        if ($source.Items[6] -cne 'Stardew Valley' -or $identity.Items[6] -cne 'Stardew Valley') { throw 'Missing Stardew source or ID' }
        if ($identity.Items.Count -ne $sources.Length -or $source.Items.Count -ne ($sources.Length + $examples.Length)) {
            throw 'Game and Discord App ID selectors are out of sync with the available sources'
        }
        if ($source.Items[5] -cne 'Cyberpunk 2077' -or $identity.Items[5] -cne 'Cyberpunk 2077') { throw 'Missing Cyberpunk game or ID' }
        $source.SelectedIndex = $source.Items.Count - 1
        if ($source.SelectedItem.GameId -ne 'stardew') { throw 'Missing Stardew example' }
        if ($source.Items[$source.SelectedIndex - 1].GameId -ne 'cyberpunk') { throw 'Missing Cyberpunk example' }
        if ($source.Items[$source.SelectedIndex - 2].GameId -ne 'r6siege') { throw 'Missing Siege example' }
        $identity.SelectedIndex = 2
        (Read-Field $dialog 'appId').Text = '333'
        $identity.SelectedIndex = 0
        $identity.SelectedIndex = 2
        if ((Read-Field $dialog 'appId').Text -ne '333') { throw 'App ID lost during selection' }
    } finally { $dialog.Dispose() }

    Set-Field $window 'sourceIndex' 0
    $report = [Activator]::CreateInstance($assembly.GetType('GamePresence.GameReport'), $true)
    $ready = Read-Field $report 'Ready'
    $null = $ready.Add('cs2')
    $null = $ready.Add('dota2')
    Set-Field $report 'DotaRoot' 'synthetic'
    Set-Field $window 'report' $report
    $prefs.PreviewOnly = $true
    Set-Field $window 'enabled' $true
    $preview = @{'ru'='Предпросмотр на этом компьютере';'en'='Preview on this computer only'}
    Set-Field $window 'status' $preview[$Language]
    Set-Field $window 'savedFlag' $false
    Set-Field $window 'waitingForSteam' $true
    Update-View
    if ((Read-Field $window 'activate').Text -ne @{'ru'='Отменить';'en'='Cancel'}[$Language]) { throw 'Steam wait cannot be cancelled' }
    Save-View $window 'waiting'
    Set-Field $window 'waitingForSteam' $false
    Set-Field $window 'savedFlag' $true
    Set-Field $report 'CyberpunkHint' (@{ru='Ждём свежего сохранения'; en='Waiting for a new save'}[$Language])
    Update-View
    if ((Read-Field $window 'clock').Enabled) { throw 'Cyberpunk timer started before a save' }
    Save-View $window 'cyberpunk-waiting'
    Set-Field $report 'CyberpunkHint' $null
    foreach ($game in $examples) {
        $game.StartedAt = [DateTimeOffset]::UtcNow.AddMinutes(-46)
        Set-Field $report 'Activity' $game
        Set-Field $report 'DotaRunning' ($game.GameId -eq 'dota2')
        Set-Field $report 'DotaFlag' $true
        Update-View
        if ((Read-Field $window 'activate').Visible) { throw 'Activation button for configured game' }
        $badge = Read-Field $window 'badge'
        if (($badge -ne $null) -ne ($game.GameId -in 'dota2','cs2','cyberpunk','stardew')) { throw 'Wrong preview badge' }
        if ($game.GameId -eq 'cs2' -and (Read-Field (Read-Field $window 'badgeAsset') 'Resource') -cne 'maps.de_mirage.png') {
            throw 'Switch to CS did not replace hero with Mirage'
        }
        if (!(Read-Field $window 'clock').Enabled) { throw 'Missing clock' }
        Save-View $window $game.GameId
    }
    $viewType = $assembly.GetType('GamePresence.FortniteView')
    foreach ($view in 'Match','Result','Session') {
        $sample = $assembly.GetType('GamePresence.FortniteDemo').GetConstructors($instance)[0].Invoke(@(
            [Enum]::Parse($viewType,$view), 4, 3, $true))
        $card = Read-Field $sample Card
        $card.StartedAt = [DateTimeOffset]::UtcNow.AddMinutes(-36)
        Set-Field $report Activity $card
        $key = if ($view -eq 'Match') { 'FnLive' } else { 'Fn'+$view }
        $strings = $assembly.GetType('GamePresence.Strings')
        $hint = $strings.GetMethod('Get',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@($key))
        Set-Field $report FortniteHint $hint
        Update-View
        if (!(Read-Field $window artwork) -or (Read-Field $window badge)) {throw 'Fortnite preview retained another game icon'}
        Save-View $window ('fortnite-' + $view.ToLowerInvariant() + '-main')
    }
    Set-Field $window 'report' $null
    Set-Field $window 'enabled' $false
    Set-Field $window 'status' $null
    Update-View
    if ((Read-Field $window 'clock').Enabled -or (Read-Field $window 'session') -or (Read-Field $window 'monitor')) {
        throw 'Clock or background activity left running'
    }
    "PASS: off, settings, Steam wait, game previews, badge and timer cleanup. Views in $directory"
} finally { $window.Dispose() }
