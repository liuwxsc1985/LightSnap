@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /optimize+ /target:winexe /platform:anycpu /win32icon:LightSnap.ico /out:LightSnap.exe App.cs Shot.cs Surface.cs Ink.cs Tray.cs
exit /b %errorlevel%
