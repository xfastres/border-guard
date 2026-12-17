$ErrorActionPreference = 'Stop'
$godot = 'D:\Tools\Godot\4.7.2-stable-mono\Godot_v4.7.2-stable_mono_win64.exe'
if (-not (Test-Path $godot)) {
    throw "未找到 Godot .NET：$godot"
}
Push-Location $PSScriptRoot
try {
    dotnet build LingguanInk.csproj --nologo
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Start-Process -FilePath $godot -ArgumentList @('--path', $PSScriptRoot)
} finally {
    Pop-Location
}
