param(
    [Parameter(Mandatory)]
    [string] $Godot
)

$ErrorActionPreference = 'Stop'
$Godot = (Resolve-Path -LiteralPath $Godot).ProviderPath
$repo = Split-Path $PSScriptRoot
$project = Join-Path $repo 'godot'
$cache = Join-Path $project 'build'
$release = Join-Path $repo 'release'
$build = Join-Path $release ('windows-dotnet-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))

$version = & $Godot --version
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^4\.7\.2\.stable\.mono\.') {
    throw "Use the Godot 4.7.2 .NET x64 console executable. Reported version: $version"
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET SDK is required.'
}
$sdks = & dotnet --list-sdks
if ($LASTEXITCODE -ne 0 -or -not $sdks) {
    throw 'Install a .NET SDK that supports the net8.0 target.'
}

New-Item -ItemType Directory -Force -Path $cache, $build | Out-Null
New-Item -ItemType File -Force -Path (Join-Path $cache '.gdignore') | Out-Null

function Invoke-Godot([string] $Log, [string[]] $Arguments) {
    $messages = & $Godot --headless --path $project --log-file (Join-Path $cache $Log) @Arguments 2>&1
    $code = $LASTEXITCODE
    $messages | ForEach-Object { Write-Host $_ }
    if ($code -ne 0 -or $messages -match 'SCRIPT ERROR:|Parse Error:|Failed to load script') {
        throw "Godot failed during $Log"
    }
}

& dotnet build (Join-Path $project 'BorderGuard.csproj') -c Debug
if ($LASTEXITCODE -ne 0) { throw 'BorderGuard.csproj did not compile.' }

Invoke-Godot 'dotnet-import.log' @('--editor', '--import', '--quit')
Invoke-Godot 'dotnet-projection.log' @('--script', 'res://tests/managed_projection_test.gd')
Invoke-Godot 'dotnet-w5.log' @('--script', 'res://tests/fortress_art_test.gd', '--', '--managed-projection')
Invoke-Godot 'dotnet-smoke.log' @('--script', 'res://tests/smoke.gd')

$executable = Join-Path $build 'BorderGuard.exe'
Invoke-Godot 'dotnet-export.log' @('--export-release', 'Windows Desktop', $executable)
Invoke-Godot 'dotnet-notices.log' @('--script', 'res://tools/export_notices.gd', '--', (Join-Path $build 'GODOT-LICENSE.txt'))
Copy-Item -LiteralPath (Join-Path $project 'PLAY.txt'), (Join-Path $repo 'ASSET_MANIFEST.json') -Destination $build

$launchLog = Join-Path $build 'dotnet-release-launch.log'
$player = Start-Process -FilePath $executable -WorkingDirectory $build -WindowStyle Hidden -PassThru -ArgumentList @(
    '--headless', '--quit-after', '120', '--log-file', ('"' + $launchLog + '"'), '--', '--fortress-art', '--managed-projection'
)
if (-not $player.WaitForExit(30000)) {
    Stop-Process -Id $player.Id
    throw 'The exported executable did not finish its launch check.'
}
if ($player.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $launchLog) -or
    (Select-String -Quiet -Pattern 'SCRIPT ERROR:|Parse Error:|The managed projection requires|Build BorderGuard.csproj' -Path $launchLog)) {
    throw 'The exported executable failed its launch check.'
}

$archive = Join-Path $release 'BorderGuard-Windows-DotNet-x64.zip'
Compress-Archive -Path (Join-Path $build '*') -DestinationPath $archive -Force
Get-FileHash -LiteralPath $archive -Algorithm SHA256
