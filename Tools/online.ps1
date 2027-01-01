param([ValidateRange(2, 6)][int]$Players = 2, [switch]$Relay, [switch]$Direct, [switch]$Quick, [ValidateSet('leave','drop','guest')][string]$Migration)
if ($Quick) { $Relay = $true }
if ($Direct -and ($Relay -or $Migration)) { throw 'Choose either direct or Relay.' }
if ($Migration) { $Relay = $true; $Players = 3 }

# Run over loopback or Unity Relay, with separate seats and logs.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$exe = Join-Path $root 'Build/WinDev/Hexoria.exe'
if (!(Test-Path -LiteralPath $exe)) { throw 'Build Windows (Development) in Unity first.' }
$run = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$folder = New-Item -ItemType Directory -Path "$root/Build/Reports/online-$run"
Write-Output $folder.FullName
$copies = @()
$codeFile = Join-Path $folder.FullName 'invite.txt'
try {
    for ($i = 0; $i -lt $Players; $i++) {
        $role = if ($i -eq 0) { 'host' } else { 'join' }
        $log = Join-Path $folder.FullName "$i.log"
        $options = "-batchmode -nographics -hexoriaOnline $role -hexoriaPlayers $Players -hexoriaProfile p$i-$run -logFile `"$log`""
        if ($Migration) { $options += " -hexoriaMigration $Migration" }
        if ($Quick) { $options += " -hexoriaQuickPool $run" }
        if ($Relay -or $Direct) {
            $flag = if ($Direct) { '-hexoriaDirectFile' } else { '-hexoriaRelayFile' }
            $options += " $flag `"$codeFile`""
            $deadline = [DateTime]::UtcNow.AddSeconds(60)
            while ($i -gt 0 -and !(Test-Path -LiteralPath $codeFile)) {
                if ($copies[0].HasExited -or [DateTime]::UtcNow -gt $deadline) { throw 'Invitation unavailable. See 0.log.' }
                Start-Sleep -Milliseconds 250
            }
        }
        $copies += Start-Process -FilePath $exe -ArgumentList $options -WindowStyle Hidden -PassThru
    }
    $minutes = if ($Migration) { 10 } else { 4 }
    $deadline = [DateTime]::UtcNow.AddMinutes($minutes)
    $dropped = $false
    while ($copies.HasExited -contains $false) {
        if ($Migration -eq 'drop' -and !$dropped -and (Select-String -LiteralPath "$folder/0.log" -Pattern 'ONLINE departing drop' -Quiet)) {
            $copies[0].Kill()
            $dropped = $true
        }
        if ($Migration -eq 'leave' -and (Select-String -LiteralPath "$folder/0.log" -Pattern 'ONLINE departure InMatch' -Quiet)) {
            throw 'The host could not complete the handoff. See 0.log.'
        }
        if ([DateTime]::UtcNow -gt $deadline) { throw 'Match timed out.' }
        if ($copies | Where-Object { $_.HasExited -and $_.ExitCode -ne 0 -and !($dropped -and $_.Id -eq $copies[0].Id) }) { throw 'A player crashed.' }
        if ($Relay -and (Select-String -Path "$folder/*.log" -Pattern 'ONLINE stopped:|Quick match selected an unexpected host' -Quiet -ErrorAction SilentlyContinue)) { throw 'Relay connection stopped or players split between rooms.' }
        Start-Sleep -Milliseconds 500
    }
    $first = 0
    if ($Migration) {
        if ($Migration -ne 'guest') { $first = 1 }
        if ($Migration -eq 'drop' -and !$dropped) { throw 'Host process was not interrupted.' }
        if ($Migration -eq 'leave' -and !(Select-String -LiteralPath "$folder/0.log" -Pattern 'ONLINE departure Offline' -Quiet)) { throw 'Host did not leave.' }
        $checkpoints = @(Select-String -Path "$folder/*.log" -Pattern 'ONLINE checkpoint (\d+ turn \d+) seat')
        $states = @($checkpoints | ForEach-Object { $_.Matches[0].Groups[1].Value } | Sort-Object -Unique)
        if ($checkpoints.Count -ne 3 -or $states.Count -ne 1) { throw 'Initial checkpoints disagree.' }
        $resumed = foreach ($i in $first..2) {
            $entry = @(Select-String -LiteralPath "$folder/$i.log" -Pattern "ONLINE resumed $($states[0]) seat [$first-2] host (True|False) intact True")
            if ($entry.Count -ne 1) { throw "Missing or inconsistent recovered state in $i.log" }
            $entry[0].Line
        }
        if (@($resumed -match 'host True').Count -ne 1) { throw 'Expected exactly one successor.' }
        if ($Migration -eq 'guest' -and $resumed[0] -notmatch 'seat 0 host True') { throw 'The original host changed.' }
        $resumed
        $start = @(Select-String -Path "$folder/*.log" -Pattern 'ONLINE (?:departing (?:leave|drop)|guest interrupted) at (\S+)')
        $end = @(Select-String -Path "$folder/*.log" -Pattern 'ONLINE restored at (\S+)')
        if ($start.Count -ne 1 -or $end.Count -ne $resumed.Count) { throw 'Missing recovery timestamps.' }
        $startedAt = [DateTimeOffset]::Parse($start[0].Matches[0].Groups[1].Value)
        $latest = ($end | ForEach-Object { [DateTimeOffset]::Parse($_.Matches[0].Groups[1].Value) } | Sort-Object -Descending | Select-Object -First 1)
        $failures = @(Select-String -Path "$folder/*.log" -SimpleMatch 'Failed to connect to lobby events')
        'Recovery time {0:N2} s, lobby event errors {1}' -f ($latest - $startedAt).TotalSeconds, $failures.Count
    }
    $results = foreach ($i in $first..($Players - 1)) {
        $lines = Get-Content -LiteralPath (Join-Path $folder.FullName "$i.log")
        if ($Direct -and $i -gt 0 -and !($lines -match 'ONLINE direct checks passed')) { throw "Direct checks missing in $i.log" }
        if ($copies[$i].ExitCode -ne 0 -or
            $lines -match '^[\w.]*Exception:|impossible|is missing!|No NetcodeConfig found|Assertion failed|network connection of this room failed') {
            throw "Errors in $i.log"
        }
        $finish = @($lines -match 'ONLINE finished:')
        if ($finish.Count -ne 1 -or $finish[0] -notmatch 'ONLINE finished: (.+), seat (\d+)$') {
            throw "No unique result in $i.log"
        }
        [pscustomobject]@{ Result = $Matches[1]; Seat = [int]$Matches[2] }
    }
    $results
    if (@($results.Result | Sort-Object -Unique).Count -ne 1 -or
        (Compare-Object ($first..($Players - 1)) $results.Seat)) { throw 'Results or seats disagree.' }
}
finally {
    foreach ($copy in $copies) {
        if (!$copy.HasExited) { $copy.Kill() }
    }
}
