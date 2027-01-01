#requires -Version 7.0
param(
    [string]$Source = "$PSScriptRoot/../../Build/WebGL",
    [string]$Destination = "$PSScriptRoot/../../Build/WebSite"
)
$ErrorActionPreference = 'Stop'
$sourcePath = (Resolve-Path -LiteralPath $Source).Path
$site = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
$assets = (Resolve-Path "$PSScriptRoot/../../Landing/assets").Path
if ($site -eq $sourcePath -or $site.StartsWith($sourcePath + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Keep the site separate from the Unity output.'
}
$page = Get-Content -Raw -LiteralPath (Join-Path $sourcePath 'index.html')

# Read the actual player filenames (including hashes and compression) without
# evaluating the generated JavaScript or guessing the build directory name.
$paths = [ordered]@{}
foreach ($key in 'loaderUrl','dataUrl','frameworkUrl','codeUrl','symbolsUrl') {
    if ($page -match ('(?m)^\s*(?:var\s+|const\s+|let\s+)?' + $key + '\s*[:=]\s*buildUrl\s*\+\s*"/([^"/\\]+)"')) {
        $file = $Matches[1]
        if ($file -notmatch '^[\w.()-][\w. ()-]*$' -or $file -in '.', '..') { throw "Unexpected player file for $key" }
        $paths[$key] = "Build/$file"
        $item = Get-Item -LiteralPath (Join-Path $sourcePath $paths[$key])
        if ($item.PSIsContainer -or !$item.Length) { throw "Missing or empty $file" }
    } elseif ($key -ne 'symbolsUrl') {
        throw "Cannot find $key. Use Unity's Default Web template and disable progressive asset loading."
    }
}
$settings = [ordered]@{}
foreach ($key in 'companyName','productName','productVersion') {
    if ($page -notmatch ('(?m)^\s*' + $key + '\s*:\s*("(?:[^"\\]|\\.)*")')) { throw "Missing Unity $key" }
    $settings[$key] = ConvertFrom-Json -InputObject $Matches[1]
}
if (Test-Path -LiteralPath $site) {
    if ((Get-ChildItem -LiteralPath $site -Force) -and !(Test-Path -LiteralPath "$site/hexoria-build.js")) {
        throw 'Choose an empty destination or an existing Hexoria site.'
    }
}
foreach ($folder in 'Build','assets','assets/fonts') {
    [IO.Directory]::CreateDirectory((Join-Path $site $folder)) | Out-Null
}
# Split large gzip payloads for static hosts with a per-file cap.
$chunks = @{}
foreach ($key in $paths.Keys) {
    $file = $paths[$key]
    $src = Join-Path $sourcePath $file
    if ((Get-Item -LiteralPath $src).Length -le 25MB) {
        Copy-Item -LiteralPath $src -Destination (Join-Path $site $file) -Force
        continue
    }
    $bytes = [IO.File]::ReadAllBytes($src)
    if ($key -notin 'dataUrl','codeUrl' -or $bytes[0] -ne 31 -or $bytes[1] -ne 139) {
        throw "Expected a gzip-compressed data or WASM file: $file"
    }
    $parts = @()
    for ($offset = 0; $offset -lt $bytes.Length; $offset += 16MB) {
        $size = [Math]::Min([int]16MB, $bytes.Length - $offset)
        $part = "$file.part$($parts.Count)"
        $stream = [IO.File]::Create((Join-Path $site $part))
        try { $stream.Write($bytes, $offset, $size) } finally { $stream.Dispose() }
        $parts += $part
    }
    $chunks[$key] = @{ parts = $parts; bytes = $bytes.Length }
}
$settings['chunks'] = $chunks
$config = ConvertTo-Json -Compress -Depth 6 -InputObject ($paths + $settings) -EscapeHandling EscapeHtml
if (Test-Path -LiteralPath "$sourcePath/StreamingAssets") {
    $stream = Join-Path $site 'StreamingAssets'
    [IO.Directory]::CreateDirectory($stream) | Out-Null
    Get-ChildItem -LiteralPath "$sourcePath/StreamingAssets" | Where-Object Name -ne 'Phone' |
        Copy-Item -Destination $stream -Recurse -Force
}
foreach ($file in 'hexoria.svg','island.jpg','sea.svg','compass.svg','fonts/YoungSerif-Regular.ttf',
                  'fonts/YoungSerif-OFL.txt','fonts/InstrumentSans-Regular.ttf','fonts/InstrumentSans-OFL.txt') {
    Copy-Item -LiteralPath (Join-Path $assets $file) -Destination (Join-Path $site "assets/$file") -Force
}
Set-Content -LiteralPath "$site/hexoria-build.js" -Value "window.hexoriaBuild = $config;" -Encoding utf8NoBOM
$licenses = Join-Path $site 'licenses'
[IO.Directory]::CreateDirectory($licenses) | Out-Null
Copy-Item -Path "$PSScriptRoot/../../Hexoria/Assets/Art/Fonts/*-OFL.txt" -Destination $licenses -Force
Copy-Item -LiteralPath "$PSScriptRoot/../../Hexoria/Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt" -Destination $licenses -Force
foreach ($file in 'game.css','game.js','index.html','404.html','_headers') {
    Copy-Item -LiteralPath "$PSScriptRoot/$file" -Destination $site -Force
}
if ($paths.dataUrl -match '\.(br|gz)$') { Write-Warning "Configure Content-Encoding for .$($Matches[1]) or enable Unity decompression fallback." }
Write-Output "Hexoria $($settings.productVersion) ready at $site"
