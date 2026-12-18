@echo off
setlocal
set "GODOT_EXE="
if defined GODOT_BIN if exist "%GODOT_BIN%" set "GODOT_EXE=%GODOT_BIN%"
if not defined GODOT_EXE if exist "%~dp0..\..\..\.godot-tools\4.7.2-stable\Godot_v4.7.2-stable_win64_console.exe" set "GODOT_EXE=%~dp0..\..\..\.godot-tools\4.7.2-stable\Godot_v4.7.2-stable_win64_console.exe"
if not defined GODOT_EXE (
    for /f "delims=" %%I in ('where Godot_v4.7.2-stable_win64_console.exe 2^>nul') do if not defined GODOT_EXE set "GODOT_EXE=%%I"
)
if not defined GODOT_EXE (
    for /f "delims=" %%I in ('where godot 2^>nul') do if not defined GODOT_EXE set "GODOT_EXE=%%I"
)
if not defined GODOT_EXE (
    echo Godot 4.7.2 Standard x64 was not found. Set GODOT_BIN or add Godot to PATH. See godot\README.md. 1>&2
    exit /b 1
)
"%GODOT_EXE%" %*
exit /b %ERRORLEVEL%
