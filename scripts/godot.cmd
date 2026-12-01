@echo off
setlocal
set "GODOT_EXE=%~dp0..\.godot-tools\4.7.2-stable\Godot_v4.7.2-stable_win64_console.exe"
if not exist "%GODOT_EXE%" (
    echo Godot 4.7.2 Standard x64 was not found. See godot\README.md. 1>&2
    exit /b 1
)
"%GODOT_EXE%" %*
exit /b %ERRORLEVEL%
