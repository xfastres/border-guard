param(
    [ValidateSet('play', 'smoke', 'benchmark', 'balance', 'render')]
    [string]$Task = 'play'
)
$ErrorActionPreference = 'Stop'

function Find-Dotnet {
    if (Test-Path 'C:\Tools\dotnet\dotnet.exe') { return 'C:\Tools\dotnet\dotnet.exe' }
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw '未找到 .NET SDK。'
}

function Find-Godot([switch]$Console) {
    $names = @()
    if ($env:GODOT_MONO) { $names += $env:GODOT_MONO }
    $names += @(
        'C:\Tools\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe',
        'C:\Tools\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe',
        'D:\Tools\Godot\4.7.2-stable-mono\Godot_v4.7.2-stable_mono_win64.exe',
        'D:\Tools\Godot\4.7.2-stable-mono\Godot_v4.7.2-stable_mono_win64_console.exe'
    )
    $cmd = Get-Command godot -ErrorAction SilentlyContinue
    if ($cmd) { $names += $cmd.Source }
    foreach ($path in $names) {
        if (-not $path -or -not (Test-Path $path)) { continue }
        $full = (Resolve-Path $path).Path
        if ($Console -and $full -notmatch 'console') {
            $sibling = $full -replace '\.exe$', '_console.exe'
            if ($sibling -eq $full) { $sibling = $full -replace '_console\.exe$', '.exe' }
            if (Test-Path $sibling) { return (Resolve-Path $sibling).Path }
        }
        if (-not $Console -and $full -match 'console') {
            $window = $full -replace '_console\.exe$', '.exe'
            if (Test-Path $window) { return (Resolve-Path $window).Path }
        }
        return $full
    }
    throw '未找到 Godot 4.7.2 .NET。请设置 GODOT_MONO 为可执行文件路径。'
}

$dotnet = Find-Dotnet
if (Test-Path 'C:\Tools\dotnet') { $env:DOTNET_ROOT = 'C:\Tools\dotnet' }
$sdk = (& $dotnet --version).Trim()
if ($sdk -notlike '8.*') { throw "需要 .NET 8 SDK，当前是 $sdk" }

$godot = Find-Godot -Console:($Task -ne 'play' -and $Task -ne 'render')
$version = (& $godot --version 2>&1 | Out-String)
if ($version -notmatch '4\.7\.2\.' -or $version -notmatch 'mono') {
    throw "需要 Godot 4.7.2 .NET，当前是 $($version.Trim())"
}

$feed = Join-Path (Split-Path $godot) 'GodotSharp\Tools\nupkgs'
if (-not (Test-Path (Join-Path $feed 'Godot.NET.Sdk.4.7.2.nupkg'))) {
    throw "Godot 安装旁没有 Godot.NET.Sdk 4.7.2：$feed"
}
$config = Join-Path $env:TEMP 'LingguanInk.NuGet.Config'
$doc = New-Object System.Xml.XmlDocument
$decl = $doc.CreateXmlDeclaration('1.0', 'utf-8', $null)
[void]$doc.AppendChild($decl)
$root = $doc.CreateElement('configuration')
[void]$doc.AppendChild($root)
$sources = $doc.CreateElement('packageSources')
[void]$root.AppendChild($sources)
[void]$sources.AppendChild($doc.CreateElement('clear'))
$add = $doc.CreateElement('add')
$add.SetAttribute('key', 'godot')
$add.SetAttribute('value', $feed)
[void]$sources.AppendChild($add)
$doc.Save($config)

Push-Location $PSScriptRoot
try {
    & $dotnet build LingguanInk.csproj --nologo -p:NuGetAudit=false --configfile $config
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    $out = Join-Path (Split-Path $PSScriptRoot) 'ink-out'
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    switch ($Task) {
        'play' { Start-Process -FilePath $godot -ArgumentList @('--path', $PSScriptRoot) }
        'smoke' { & $godot --headless --path $PSScriptRoot --quit-after 30 -- --ink-smoke }
        'benchmark' { & $godot --headless --path $PSScriptRoot --quit-after 30 -- --ink-benchmark }
        'balance' { & $godot --headless --path $PSScriptRoot --quit-after 30 -- --ink-balance }
        'render' { & $godot --path $PSScriptRoot --rendering-method gl_compatibility --quit-after 300 -- --ink-render }
    }
    if ($Task -ne 'play' -and $LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
} finally {
    Pop-Location
}
