# Compile the same file list with isolated shortcuts and no real uninstall registration.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$test = Join-Path $root ('Build\SetupCheck-' + [guid]::NewGuid().ToString('N'))
New-Item $test -ItemType Directory | Out-Null
$source = Get-Content "$PSScriptRoot\Hexoria.iss" -Raw
$source = $source.Replace('[Setup]',"[Setup]`r`nSourceDir=$PSScriptRoot`r`nCreateUninstallRegKey=no`r`nUninstallable=no`r`nUsePreviousAppDir=no")
$source = $source.Replace('{userprograms}', '{app}\TestStart').Replace('{userdesktop}', '{app}\TestDesktop')
$source = $source.Replace('1A834CC8-9D30-4AD4-94C7-77BFF0468C4B', [guid]::NewGuid().ToString())
$source = $source.Replace('OutputDir=..\Build', "OutputDir=$test")
$source = $source.Replace('DefaultDirName={localappdata}\Programs\Hexoria', "DefaultDirName=$test\Game")
if ($source -match '\{userdesktop\}|\{userprograms\}|1A834CC8|DefaultDirName=\{localappdata\}') { throw 'Isolation check failed.' }
$source | Set-Content "$test\Smoke.iss" -Encoding utf8BOM
& "$root\Build\Inno\ISCC.exe" /Q "$test\Smoke.iss"
if ($LASTEXITCODE) {throw 'Failed to build test installer'}
$game = "$test\Game"
$shell = New-Object -ComObject WScript.Shell
foreach ($lang in 'english','portuguese') {
    $proc = Start-Process -FilePath "$test\Hexoria-Setup.exe" -WindowStyle Hidden -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LANG=$lang /TASKS=desktopicon /DIR=`"$game`" /LOG=`"$test\$lang.log`"" -Wait -PassThru
    if ($proc.ExitCode -ne 0) {throw "Setup failed $($proc.ExitCode) at $test"}
    foreach ($link in 'TestDesktop','TestStart') {
        $shortcut = $shell.CreateShortcut("$game\$link\Hexoria.lnk")
        if ($shortcut.TargetPath -ne "$game\Hexoria.exe" -or $shortcut.IconLocation -ne "$game\Hexoria.ico,0") {throw "Wrong $link shortcut at $game"}
    }
    foreach ($name in 'Hexoria.exe','Hexoria.ico','Hexoria_Data\globalgamemanagers','Hexoria_Data\Managed\Hexoria.UI.dll') {
        if ((Get-FileHash "$game\$name").Hash -ne (Get-FileHash "$root\Build\Windows\$name").Hash) {throw "Unexpected file $name"}
    }
    if ((Get-ChildItem "$game\Licenses\*.txt").Count -ne 4 -or !(Test-Path "$game\QuickStart.txt")) {throw 'Missing guide or licences'}
    Write-Output "Passed $lang at $test"
}
