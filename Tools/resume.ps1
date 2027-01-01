param([switch]$Direct)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$exe = Join-Path $root 'Build/WinDev/Hexoria.exe'
$run = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$folder = (New-Item -ItemType Directory -Path "$root/Build/Reports/resume-$run").FullName
$flag = if ($Direct) { '-hexoriaDirectFile' } else { '-hexoriaRelayFile' }
Write-Output "$flag $folder"
foreach ($phase in 'save','restore') {
    $copies = @()
    $order = if ($phase -eq 'save') { 0,1,2 } else { 0,2,1 }
    try {
        foreach ($i in $order) {
            $role = if ($i -eq 0) { 'host' } else { 'join' }
            $log = "$folder/$phase-$i.log"
            $invite = if ($phase -eq 'save') { "$folder/invite.txt" } else { "$folder/p$i-$run.invite" }
            $deadline = [DateTime]::UtcNow.AddSeconds(75)
            while ($i -gt 0 -and !(Test-Path -LiteralPath $invite)) {
                if ($copies.HasExited -contains $true -or [DateTime]::UtcNow -gt $deadline) { throw "Missing invite for $phase $i" }
                Start-Sleep -Milliseconds 250
            }
            $options = "-batchmode -nographics -hexoriaOnline $role -hexoriaPlayers 3 -hexoriaProfile p$i-$run -hexoriaRestart $phase $flag `"$folder/invite.txt`" -logFile `"$log`""
            $copies += Start-Process -FilePath $exe -ArgumentList $options -WindowStyle Hidden -PassThru
            if ($i -eq $order[1]) {
                while (!(Test-Path -LiteralPath $log) -or !(Select-String -LiteralPath $log -Pattern 'ONLINE InRoom' -Quiet)) {
                    if ($copies.HasExited -contains $true -or [DateTime]::UtcNow -gt $deadline) { throw "Failed to join $phase $i" }
                    Start-Sleep -Milliseconds 250
                }
            }
        }
        $deadline = [DateTime]::UtcNow.AddMinutes(5)
        while ($copies.HasExited -contains $false) {
            if (Select-String -Path "$folder/$phase-*.log" -Pattern '^\w+Exception:|ONLINE stopped:' -Quiet) { throw "Error during $phase" }
            if ([DateTime]::UtcNow -gt $deadline) { throw "Timeout during $phase" }
            Start-Sleep -Milliseconds 500
        }
        $results = foreach ($i in 0..2) {
            $log = Get-Content -LiteralPath "$folder/$phase-$i.log" -Raw
            if ($phase -eq 'save') {
                if ($log -notmatch 'ONLINE paused' -or $log -notmatch 'ONLINE checkpoint (.+)') { throw "Failed to pause $i" }
                Write-Host "Saved $($Matches[1])"
            } else {
                if ($log -notmatch 'ONLINE verified (.+)') { throw "Failed to verify $i" }
                Write-Host "Verified $($Matches[1])"
                if ($log -notmatch 'ONLINE finished: (.+), seat (\d+)') { throw "Missing result $i" }
                [PSCustomObject]@{Result=$Matches[1];Seat=$Matches[2]}
            }
        }
        if ($phase -eq 'restore') {
            if (($results.Seat | Sort-Object) -join ',' -ne '0,1,2' -or @($results.Result | Sort-Object -Unique).Count -ne 1) { throw 'Results disagree' }
            Write-Output $results[0].Result
        }
    } finally {
        foreach ($copy in $copies) { if (!$copy.HasExited) { $copy.Kill(); $copy.WaitForExit() } }
    }
}
