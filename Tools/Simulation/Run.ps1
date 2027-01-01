param(
    [ValidateRange(1,100000)][int]$Seeds = 400,
    [ValidateRange(0,2000000000)][int]$Start = 1,
    [ValidateRange(1,64)][int]$Workers = 4,
    [string]$Output = "$PSScriptRoot/../../Build/simulation.csv",
    [string]$Dotnet
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
if (!$Dotnet) {
    $version = ((Get-Content "$root/Hexoria/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
    $Dotnet = "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Data/DotNetSdk/dotnet.exe"
    if (!(Test-Path $Dotnet)) { $Dotnet = 'dotnet' }
}
$homeBefore = $env:DOTNET_CLI_HOME
$dataBefore = $env:APPDATA
try {
    $env:DOTNET_CLI_HOME = "$root/Build/Simulation"
    $env:APPDATA = $env:DOTNET_CLI_HOME
    & $Dotnet run --project "$PSScriptRoot/Simulation.csproj" -c Release --disable-build-servers -- $Seeds $Start $Workers $Output
} finally {
    $env:DOTNET_CLI_HOME = $homeBefore
    $env:APPDATA = $dataBefore
}
exit $LASTEXITCODE
