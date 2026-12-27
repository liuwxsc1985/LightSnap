@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
for %%T in (TestsInk TestsTray Shot) do (
  "%CSC%" /nologo /codepage:65001 /optimize+ /target:exe /main:%%T /out:"%TEMP%\LightSnap-%%T.exe" *.cs
  if errorlevel 1 exit /b 1
  "%TEMP%\LightSnap-%%T.exe"
  if errorlevel 1 exit /b 1
)
