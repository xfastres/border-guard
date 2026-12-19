@echo off
cd /d "%~dp0"
dotnet build LingguanInk.csproj --nologo
if errorlevel 1 pause & exit /b 1
start "" "D:\Tools\Godot\4.7.2-stable-mono\Godot_v4.7.2-stable_mono_win64.exe" --path "%~dp0"
