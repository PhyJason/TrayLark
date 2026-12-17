@echo off
setlocal
cd /d "%~dp0"
set "fx=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" (
  echo TrayLark requires 64-bit Windows and .NET Framework 4.8.
  exit /b 1
)
if not exist build mkdir build
"%fx%\csc.exe" /nologo /codepage:65001 /platform:x64 /out:build\IconMaker.exe /r:System.Xml.Linq.dll /r:System.Xaml.dll /r:"%fx%\WPF\WindowsBase.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:"%fx%\WPF\PresentationFramework.dll" src\BuildIcon.cs || exit /b 1
build\IconMaker.exe || exit /b 1
"%fx%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /win32icon:build\TrayLark.ico /out:build\TrayLark.exe /resource:src\Main.xaml,Main.xaml /resource:build\TrayLark.ico,logo /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll /r:System.Xaml.dll /r:"%fx%\WPF\WindowsBase.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:"%fx%\WPF\PresentationFramework.dll" src\*.app.cs
exit /b %errorlevel%
