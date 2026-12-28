@echo off
cd /d "%~dp0"
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
set "VSROOT="
for /f "tokens=*" %%I in ('"%vswhere%" -latest -products * -requires Microsoft.Component.MSBuild -property installationPath') do set "VSROOT=%%I"
if not defined VSROOT exit /b 1
set "cs=%VSROOT%\MSBuild\Current\Bin\Roslyn\csc.exe"
"%cs%" /nologo /target:exe /codepage:65001 /main:CheckBorder /platform:x64 /optimize+ /win32icon:Dashboard.ico /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /out:CheckBorder.exe CheckBorder.cs Model.cs App.cs Controls.cs Midi.cs Picker.cs Colors.cs Monitors.cs Spout.cs Tutorial.cs /resource:LIRE-MOI.txt,Guide.txt
