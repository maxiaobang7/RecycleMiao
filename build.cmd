@echo off
setlocal
cd /d "%~dp0"
set "NET=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%NET%\csc.exe" (
  echo This build needs 64-bit Windows and .NET Framework 4.8.
  exit /b 1
)
if not exist bin mkdir bin
set "ENTRY=/target:winexe /out:bin\RecycleMiao.exe /win32icon:art\miao.ico"
if /i "%~1"=="test" set "ENTRY=/target:exe /out:bin\Checks.exe /main:Checks tests\Checks.cs"
"%NET%\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /lib:"%NET%\WPF" /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Runtime.Serialization.dll /resource:art\mochi.png,mochi /resource:art\stride.png,stride /win32manifest:app.manifest %ENTRY% src\*.cs
if errorlevel 1 exit /b 1
for %%S in (Silver Tuxedo Cocoa) do (
  if not exist "bin\skins\%%S" mkdir "bin\skins\%%S"
  if not exist "bin\skins\%%S\skin.json" (
    copy /y "examples\%%S\skin.json" "bin\skins\%%S\skin.json" >nul
    if errorlevel 1 exit /b 1
  )
)
if /i "%~1"=="test" (
  bin\Checks.exe
  if errorlevel 1 exit /b 1
) else (
  echo OK: bin\RecycleMiao.exe
)
