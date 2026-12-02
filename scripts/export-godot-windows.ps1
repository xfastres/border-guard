$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
$project = Join-Path $repo 'godot'
$launcher = Join-Path $PSScriptRoot 'godot.cmd'
$cache = Join-Path $project 'build'
$release = Join-Path $repo 'release/windows'
New-Item -ItemType Directory -Force $release, $cache | Out-Null
New-Item -ItemType File -Force (Join-Path $cache '.gdignore') | Out-Null

function Invoke-Engine([string[]] $EngineArgs, [string] $Log) {
    $messages = & $launcher --headless --path $project --log-file (Join-Path $cache $Log) @EngineArgs 2>&1
    $code = $LASTEXITCODE
    $messages | ForEach-Object { Write-Host $_ }
    if ($code -ne 0 -or $messages -match 'SCRIPT ERROR:|Parse Error:|Failed to load script') {
        throw "Godot failed during $Log"
    }
}

Invoke-Engine @('--import') 'release-import.log'
Invoke-Engine @('--script','res://tests/smoke.gd') 'release-smoke.log'
Invoke-Engine @('--export-release','Windows Desktop',(Join-Path $release 'BorderGuard.exe')) 'release-export.log'
Invoke-Engine @('--script','res://tools/export_notices.gd','--',(Join-Path $release 'GODOT-LICENSE.txt')) 'release-notices.log'
Copy-Item -LiteralPath (Join-Path $project 'PLAY.txt') -Destination (Join-Path $release 'PLAY.txt')
Copy-Item -LiteralPath (Join-Path $repo 'ASSET_MANIFEST.json') -Destination (Join-Path $release 'ASSET_MANIFEST.json')
$files = 'BorderGuard.exe', 'BorderGuard.pck', 'GODOT-LICENSE.txt', 'PLAY.txt', 'ASSET_MANIFEST.json' | ForEach-Object { Join-Path $release $_ }
Compress-Archive -LiteralPath $files -DestinationPath (Join-Path $repo 'release/BorderGuard-Windows-x64.zip') -Force
Get-FileHash (Join-Path $release 'BorderGuard.exe'), (Join-Path $release 'BorderGuard.pck') -Algorithm SHA256

