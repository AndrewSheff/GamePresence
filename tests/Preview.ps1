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
    $prefs.CounterStrikeFolder = $prefs.DotaFolder = ''
    $prefs.Language = $Language
    $windowType.GetMethod('ApplyLanguage', $instance).Invoke($window,@())
    $examples = Read-Field $window 'examples'
    Update-View
    # A demo source skips the Steam settings check while the hidden form gets focus.
    Set-Field $window 'sourceIndex' 5
    $window.StartPosition = 'Manual'
    $window.Location = [Drawing.Point]::new(-9000,-9000)
    $window.ShowInTaskbar = $false
    $window.Show()
    [Windows.Forms.Application]::DoEvents()
    Set-Field $window 'sourceIndex' 0
    Save-View $window 'off'
    Set-Field $window 'sourceIndex' 5
    if ((Read-Field $window 'enabled') -or (Read-Field $window 'clock').Enabled) { throw 'Active on load' }
    $dialog = $assembly.GetType('GamePresence.SettingsDialog').GetConstructors($instance)[0].Invoke(@($prefs, $examples, 0))
    try {
        Save-View $dialog 'settings'
        $source = Read-Field $dialog 'source'
        $languageBox = Read-Field $dialog 'language'
        if ($languageBox.Items.Count -ne 3 -or $languageBox.SelectedItem -cne @{'ru'='Русский'; 'en'='English'}[$Language]) {
            throw 'Wrong language selection'
        }
        $identity = Read-Field $dialog 'identity'
        $source.SelectedIndex = $source.Items.Count - 1
        if ($source.SelectedItem.GameId -ne 'r6siege') { throw 'Missing Siege example' }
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
    foreach ($game in $examples) {
        $game.StartedAt = [DateTimeOffset]::UtcNow.AddMinutes(-46)
        Set-Field $report 'Activity' $game
        Set-Field $report 'DotaRunning' ($game.GameId -eq 'dota2')
        Set-Field $report 'DotaFlag' $true
        Update-View
        if ((Read-Field $window 'activate').Visible) { throw 'Activation button for configured game' }
        $badge = Read-Field $window 'badge'
        if (($badge -ne $null) -ne ($game.GameId -in 'dota2','cs2')) { throw 'Wrong preview badge' }
        if ($game.GameId -eq 'cs2' -and (Read-Field (Read-Field $window 'badgeAsset') 'Resource') -cne 'maps.de_mirage.png') {
            throw 'Switch to CS did not replace hero with Mirage'
        }
        if (!(Read-Field $window 'clock').Enabled) { throw 'Missing clock' }
        Save-View $window $game.GameId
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
