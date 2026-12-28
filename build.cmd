@echo off
cd /d "%~dp0"
if not exist Fluide mkdir Fluide
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
set "VSROOT="
for /f "tokens=*" %%I in ('"%vswhere%" -latest -products * -requires Microsoft.Component.MSBuild -property installationPath') do set "VSROOT=%%I"
if not defined VSROOT exit /b 1
set "cs=%VSROOT%\MSBuild\Current\Bin\Roslyn\csc.exe"
"%cs%" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:Dashboard.ico /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /out:Fluide\Dashboard.exe Model.cs App.cs Controls.cs Midi.cs Picker.cs Colors.cs Monitors.cs Spout.cs Tutorial.cs /resource:LIRE-MOI.txt,Guide.txt
