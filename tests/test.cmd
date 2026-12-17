@echo off
setlocal
cd /d "%~dp0.."
if not exist build\TrayLark.exe call build.cmd
if not exist build\TrayLark.exe exit /b 1
if not exist build\tests mkdir build\tests
set "fx=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
"%fx%\csc.exe" /nologo /codepage:65001 /target:winexe /out:build\tests\Receiver.exe tests\Receiver.cs || exit /b 1
"%fx%\csc.exe" /nologo /codepage:65001 /target:exe /main:Smoke /platform:x64 /out:build\tests\Smoke.exe /resource:src\Main.xaml,Main.xaml /resource:build\TrayLark.ico,logo /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll /r:System.Xaml.dll /r:"%fx%\WPF\WindowsBase.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:"%fx%\WPF\PresentationFramework.dll" src\*.app.cs tests\ShortcutSmoke.cs || exit /b 1
build\tests\Smoke.exe
exit /b %errorlevel%
