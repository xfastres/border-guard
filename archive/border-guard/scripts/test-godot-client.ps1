#requires -Version 7.0
# Run on an interactive Windows desktop after exporting the release.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class BorderGuardWindow {
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint id);
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
}
'@

$repo = Split-Path $PSScriptRoot
$release = Join-Path $repo 'release/windows'
$evidence = Join-Path $repo 'godot/build/evidence'
$runName = 'BorderGuard-QA-' + [Guid]::NewGuid().ToString('N')
$stage = Join-Path ([IO.Path]::GetTempPath()) $runName
$save = Join-Path ([Environment]::GetFolderPath('ApplicationData')) $runName
$log = Join-Path $save 'client.log'
$process = $null
$oldDpi = [BorderGuardWindow]::SetThreadDpiAwarenessContext([IntPtr](-4))

function Assert-ClientWindow {
    [uint32]$ownerId = 0
    [void][BorderGuardWindow]::GetWindowThreadProcessId($window, [ref]$ownerId)
    if ($process.HasExited -or $ownerId -ne $process.Id) { throw 'The release window is no longer available.' }
}

function Wait-Screen([string]$prefix) {
    $limit = [DateTime]::UtcNow.AddSeconds(15)
    do {
        Assert-ClientWindow
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($window)
        $items = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
        $names = @($items | ForEach-Object { $_.Current.Name })
        if ($names | Where-Object { $_ -and $_.StartsWith($prefix) }) { return }
        Start-Sleep -Milliseconds 250
    } while ([DateTime]::UtcNow -lt $limit)
    throw "Expected '$prefix'. Exposed controls: $($names -join ', ')"
}

function Client-Rect {
    Assert-ClientWindow
    $rect = [BorderGuardWindow+Rect]::new()
    if (![BorderGuardWindow]::GetClientRect($window, [ref]$rect)) { throw 'Unable to measure release window.' }
    return $rect
}

function Save-Screen([string]$name) {
    Start-Sleep -Milliseconds 250
    $rect = Client-Rect
    $frame = [Drawing.Bitmap]::new($rect.Right,$rect.Bottom)
    try {
        $graphics = [Drawing.Graphics]::FromImage($frame)
        try {
            $dc = $graphics.GetHdc()
            try {
                if (![BorderGuardWindow]::PrintWindow($window,$dc,3)) { throw 'Unable to capture release window.' }
            } finally { $graphics.ReleaseHdc($dc) }
        } finally { $graphics.Dispose() }
        $colors = @(for ($y = 12; $y -lt $frame.Height; $y += 32) {
            for ($x = 12; $x -lt $frame.Width; $x += 32) { $frame.GetPixel($x,$y).ToArgb() }
        })
        if (($colors | Sort-Object -Unique).Count -lt 12) { throw "Blank client image for $name." }
        $frame.Save((Join-Path $evidence "release-$name.png"), [Drawing.Imaging.ImageFormat]::Png)
    } finally { $frame.Dispose() }
    Write-Host "Verified $name"
}

function Send-WindowMessage([int]$msg,[int]$key,[int]$data) {
    Assert-ClientWindow
    if (![BorderGuardWindow]::PostMessage($window,$msg,[IntPtr]$key,[IntPtr]$data)) { throw 'Unable to deliver window input.' }
}

function Click-Client([int]$x,[int]$y) {
    $rect = Client-Rect
    $point = ([int]($x*$rect.Right/1440)) -bor (([int]($y*$rect.Bottom/900)) -shl 16)
    Send-WindowMessage 0x200 0 $point
    Send-WindowMessage 0x201 1 $point
    Start-Sleep -Milliseconds 100
    Send-WindowMessage 0x202 0 $point
}

try {
    New-Item -ItemType Directory $stage | Out-Null
    New-Item -ItemType Directory -Force $evidence | Out-Null
    foreach ($name in 'BorderGuard.exe','BorderGuard.pck') {
        Copy-Item -LiteralPath (Join-Path $release $name) -Destination $stage
        Write-Host $name (Get-FileHash (Join-Path $stage $name)).Hash
    }
    # Export overrides are scoped to this copy. Verify the native log reaches
    # the disposable user directory before starting a run or dispatching input.
    Set-Content -LiteralPath (Join-Path $stage 'override.cfg') -Encoding utf8NoBOM -Value @"
[application]
config/use_custom_user_dir=true
config/custom_user_dir_name="$runName"
[debug]
file_logging/enable_file_logging=true
file_logging/log_path="user://client.log"
"@
    $process = Start-Process -FilePath (Join-Path $stage 'BorderGuard.exe') -WorkingDirectory $stage -ArgumentList '--windowed','--resolution','960x600','--accessibility','always' -PassThru
    $limit = [DateTime]::UtcNow.AddSeconds(25)
    do {
        Start-Sleep -Milliseconds 200
        $process.Refresh()
        if ($process.HasExited) { throw "Release exited with code $($process.ExitCode)." }
        $window = $process.MainWindowHandle
    } while (($window -eq [IntPtr]::Zero -or !(Test-Path -LiteralPath $log)) -and [DateTime]::UtcNow -lt $limit)
    if (!(Test-Path -LiteralPath $log)) { throw 'Release did not confirm the isolated user directory.' }
    Wait-Screen '开 启'
    Save-Screen 'title'
    Click-Client 320 470
    Wait-Screen '择一神通'
    Save-Screen 'starter'
    Click-Client 290 340
    Wait-Screen '坊市'
    Save-Screen 'shop'
    Click-Client 1210 826
    Wait-Screen '气血'
    Start-Sleep -Milliseconds 1100
    Save-Screen 'w1'
    Send-WindowMessage 0x100 0x50 0x190001
    Send-WindowMessage 0x101 0x50 (-1072103423)
    Wait-Screen '继续战斗'
    Save-Screen 'paused'
    if (Select-String -LiteralPath $log -Pattern 'SCRIPT ERROR:|Parse Error:|Failed to load script') {
        throw 'The release reported a script error.'
    }
} finally {
    if ($process -and !$process.HasExited) { $process.Kill(); $process.WaitForExit() }
    [void][BorderGuardWindow]::SetThreadDpiAwarenessContext($oldDpi)
    foreach ($base in [IO.Path]::GetTempPath(),[Environment]::GetFolderPath('ApplicationData')) {
        $expected = [IO.Path]::GetFullPath((Join-Path $base $runName))
        if (Test-Path -LiteralPath $expected) {
            $target = (Resolve-Path -LiteralPath $expected).ProviderPath
            if ($target -eq $expected -and (Split-Path $target -Leaf) -eq $runName) {
                Remove-Item -LiteralPath $target -Recurse -Force
            }
        }
    }
}
