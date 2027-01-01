#requires -Version 7.0
param(
    [string]$Source = "$PSScriptRoot/../../Build/WebGL",
    [string]$Output = "$PSScriptRoot/../../Build/Hexoria-Pages.zip"
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$site = Join-Path $root ('Build/Pages-' + [guid]::NewGuid().ToString('N'))
& "$PSScriptRoot/Pack.ps1" -Source $Source -Destination $site
$files = Get-ChildItem -LiteralPath $site -File -Recurse -Force
if ($files.Count -gt 1000) { throw 'Cloudflare Pages Direct Upload allows 1,000 files via the dashboard.' }
$big = $files | Sort-Object Length -Descending | Select-Object -First 1
if ($big.Length -gt 25MB) { throw "$($big.Name) exceeds 25 MiB. Do not publish this package." }
$target = [IO.Path]::GetFullPath($Output)
$tmp = "$site.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($site, $tmp, [IO.Compression.CompressionLevel]::Fastest, $false)
$check = [IO.Compression.ZipFile]::OpenRead($tmp)
try {
    foreach ($file in $files) {
        $key = [IO.Path]::GetRelativePath($site,$file.FullName).Replace('\','/')
        $entry = $check.GetEntry($key)
        if (!$entry -or $entry.Length -ne $file.Length) { throw "Invalid package entry $key" }
    }
} finally { $check.Dispose() }
Move-Item -LiteralPath $tmp -Destination $target -Force
Write-Output ("{0} files. Largest {1:N2} MiB. Verified {2}" -f $files.Count, ($big.Length / 1MB), $target)
