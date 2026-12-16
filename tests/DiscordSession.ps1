# Run with Windows PowerShell. Only an isolated, randomly named test pipe is used.
param([string]$AssemblyPath = "$PSScriptRoot/../bin/Release/GamePresence.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath))
$sessionType = $assembly.GetType('GamePresence.DiscordSession', $true)
$activityType = $assembly.GetType('GamePresence.GameActivity', $true)
$binding = [Reflection.BindingFlags]'Instance,NonPublic'
$prefix = 'gp-test-' + [guid]::NewGuid().ToString('N') + '-'
$messages = [Collections.Generic.List[string]]::new()
$callback = [Delegate]::CreateDelegate([Action[string]], $messages, 'Add')
$startedAt = [DateTimeOffset]::UtcNow.AddMinutes(-31)

function Assert-Condition([bool]$condition, [string]$label) {
    if (!$condition) { throw "DiscordSession check failed: $label" }
}

function Wait-Condition([scriptblock]$ready, [int]$timeout = 2000) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while (!(& $ready)) {
        if ($clock.ElapsedMilliseconds -ge $timeout) { throw "Timed out waiting for $ready. Status: $messages" }
        [Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 5
    }
}

function New-TestPipe {
    # Leave index zero empty to exercise discovery of later Discord instances.
    return [IO.Pipes.NamedPipeServerStream]::new(($prefix + '1'), 'InOut', 1, 'Byte', 'Asynchronous')
}

function Read-Bytes([int]$length, [int]$timeout) {
    $bytes = [byte[]]::new($length)
    $offset = 0
    while ($offset -lt $length) {
        $read = $server.ReadAsync($bytes, $offset, $length - $offset)
        Wait-Condition { $read.IsCompleted } $timeout
        $count = $read.GetAwaiter().GetResult()
        if ($count -eq 0) { throw 'Unexpected end of pipe' }
        $offset += $count
    }
    return ,$bytes
}

function Read-Frame([int]$opcode = 1, [int]$timeout = 2000) {
    $header = Read-Bytes 8 $timeout
    Assert-Condition ([BitConverter]::ToInt32($header, 0) -eq $opcode) "opcode $opcode"
    $size = [BitConverter]::ToInt32($header, 4)
    $payload = Read-Bytes $size $timeout
    return [Text.Encoding]::UTF8.GetString($payload) | ConvertFrom-Json
}

function Send-Frame($payload, [int]$opcode = 1) {
    $bytes = [Text.Encoding]::UTF8.GetBytes(($payload | ConvertTo-Json -Compress))
    $frame = [byte[]]([BitConverter]::GetBytes($opcode) + [BitConverter]::GetBytes($bytes.Length) + $bytes)
    $write = $server.WriteAsync($frame, 0, $frame.Length)
    Wait-Condition { $write.IsCompleted }
    $null = $write.GetAwaiter().GetResult()
}

function Send-Reply($request) {
    Send-Frame @{ cmd = 'SET_ACTIVITY'; nonce = $request.nonce }
}

function Accept-Session([switch]$handshakeOnly) {
    $accept = $server.WaitForConnectionAsync()
    Wait-Condition { $accept.IsCompleted } 8000
    $null = $accept.GetAwaiter().GetResult()
    $hello = Read-Frame 0
    Assert-Condition ($hello.v -eq 1 -and $hello.client_id -eq '777') 'handshake'
    if (!$handshakeOnly) { Send-Frame @{ evt = 'READY' } }
}

function New-Activity([string]$id, [string]$line) {
    $activity = [Activator]::CreateInstance($activityType, $true)
    $activity.GameId = $id
    $activity.StartedAt = $startedAt
    $activity.State = $line
    $activity.IsInMatch = $true
    return $activity
}

function Set-Activity($activity) {
    $sessionType.GetMethod('Select', $binding).Invoke($session, @(,$activity))
}

function Start-Session($activity) {
    # DoEvents can remove the synchronization context between message loops.
    [Threading.SynchronizationContext]::SetSynchronizationContext($context)
    $client = $sessionType.GetConstructors($binding)[0].Invoke(@('777', $callback, $prefix))
    $null = $sessionType.GetMethod('Start', $binding).Invoke($client, @(,$activity))
    return $client
}

function Stop-Session {
    [Threading.SynchronizationContext]::SetSynchronizationContext($context)
    return $sessionType.GetMethod('StopAsync', $binding).Invoke($session, @())
}

# Run the client with the same synchronization context that owns its real UI.
$previous = [Threading.SynchronizationContext]::Current
$context = [Windows.Forms.WindowsFormsSynchronizationContext]::new()
$session = $null
$server = $null
try {
    $server = New-TestPipe
    $session = Start-Session (New-Activity 'dota2' '7/2/9')
    Accept-Session
    $first = Read-Frame
    Assert-Condition ($first.args.pid -eq $PID -and $first.args.activity.name -eq 'Dota 2') 'PID and game'
    Assert-Condition ($first.args.activity.timestamps.start -eq $startedAt.ToUnixTimeSeconds()) 'game start'
    Send-Reply $first
    Wait-Condition { $messages.Count -ge 2 }
    $initialCount = $messages.Count
    Set-Activity (New-Activity 'dota2' '7/2/9')
    Set-Activity (New-Activity 'dota2' '7/2/10')
    Set-Activity (New-Activity 'dota2' '7/2/11')
    Send-Frame @{ ping = 'ok' } 3
    Assert-Condition ((Read-Frame 4).ping -eq 'ok') 'ping while updates are pending'
    $latest = Read-Frame 1 6500
    Assert-Condition ($latest.args.activity.state -eq '7/2/11') 'only newest state sent'
    Assert-Condition ($latest.args.activity.timestamps.start -eq $first.args.activity.timestamps.start) 'stable time'
    Send-Reply $latest
    $mirage = New-Activity 'cs2' 'Mirage'
    $mirage.BadgeKey = 'de_mirage'
    $mirage.BadgeHint = 'Mirage'
    Set-Activity $mirage
    $other = Read-Frame
    Assert-Condition ($other.args.activity.name -eq 'Counter-Strike 2') 'immediate switch'
    $assets = $other.args.activity.assets
    Assert-Condition ($assets.large_image -and $assets.small_image -like '*/de_mirage.png' -and
        $assets.small_text -ceq 'Mirage') 'CS map badge in IPC payload'
    Assert-Condition ($messages.Count -eq $initialCount) 'stable connection label'
    Send-Reply $other
    $idle = New-Activity 'cs2' 'Running'
    $idle.IsInMatch = $false
    Set-Activity $idle
    $fallback = Read-Frame
    Assert-Condition ($fallback.args.activity.state -eq 'Running') 'immediate loss of match data'
    Assert-Condition ($fallback.args.activity.assets.large_image -and !$fallback.args.activity.assets.small_image) 'map cleared on loss of telemetry'
    # A clear must not wait for an old update response.
    Set-Activity $null
    $clear = Read-Frame
    Assert-Condition ($null -eq $clear.args.activity -and $clear.args.pid -eq $PID) 'game exit'
    Send-Reply $fallback
    Send-Reply $clear
    Wait-Condition { $messages.Count -gt $initialCount }
    $server.Dispose()
    $server = New-TestPipe
    Set-Activity (New-Activity 'cs2' 'old')
    Set-Activity (New-Activity 'cs2' 'new')
    Accept-Session
    $restored = Read-Frame
    Assert-Condition ($restored.args.activity.state -eq 'new') 'reconnect uses current selection'
    $shutdown = Stop-Session
    $final = Read-Frame
    Assert-Condition ($null -eq $final.args.activity -and $final.args.pid -eq $PID) 'clear on stop'
    # Simulate a connected Discord that never acknowledges the final clear.
    Wait-Condition { $shutdown.IsCompleted } 1800
    $null = $shutdown.GetAwaiter().GetResult()
    Assert-Condition ((Stop-Session).IsCompleted) 'repeat stop'
    $server.Dispose()
    # RPC CLOSE distinguishes a bad application ID from rate limiting.
    $errors = @{}
    foreach ($code in 4000, 4002) {
        $server = New-TestPipe
        $messages.Clear()
        $session = Start-Session $null
        Accept-Session -handshakeOnly
        Send-Frame @{ code = $code; message = 'raw error' } 2
        Wait-Condition { $messages.Count -gt 0 }
        $errors[$code] = $messages[0]
        Assert-Condition ($messages[0] -notlike '*raw error*') 'friendly message'
        $shutdown = Stop-Session
        Wait-Condition { $shutdown.IsCompleted } 1800
        $null = $shutdown.GetAwaiter().GetResult()
        $server.Dispose()
    }
    Assert-Condition ($errors[4000] -ne $errors[4002]) 'invalid ID and rate limit are distinct'
    $server = $null
    $messages.Clear()
    $session = Start-Session $null
    Wait-Condition { $messages.Count -gt 0 } 3000
    Assert-Condition ($errors.Values -notcontains $messages[0]) 'missing Discord'
    $shutdown = Stop-Session
    Wait-Condition { $shutdown.IsCompleted } 1800
    $null = $shutdown.GetAwaiter().GetResult()
    'Discord IPC checks passed'
}
finally {
    if ($server) { $server.Dispose() }
    if ($session) {
        $cleanup = Stop-Session
        Wait-Condition { $cleanup.IsCompleted }
    }
    [Threading.SynchronizationContext]::SetSynchronizationContext($previous)
    $context.Dispose()
}
