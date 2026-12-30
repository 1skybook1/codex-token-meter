@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0" || exit /b 1
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
"%fx%\csc.exe" /nologo /target:winexe /codepage:65001 /reference:"%fx%\WPF\UIAutomationClient.dll" /reference:"%fx%\WPF\UIAutomationTypes.dll" /reference:"%fx%\WPF\WindowsBase.dll" /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /out:SessionButton.exe TokenMeter.cs Update.cs
if errorlevel 1 goto failed
echo 编译完成，请运行一键安装.cmd。
popd
exit /b 0
:failed
echo 编译失败，请退出正在运行的圆钮并检查 .NET Framework 4.x。
popd
pause
exit /b 1
