@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0" || exit /b 1
set "meterNode=%USERPROFILE%\.cache\codex-runtimes\codex-primary-runtime\dependencies\node\bin\node.exe"
if not exist "%meterNode%" set "meterNode=node.exe"
"%meterNode%" -e "process.exit(Number(process.versions.node.split('.')[0])>=18?0:1)" >nul 2>nul
if errorlevel 1 goto neednode
if not exist "SessionButton.exe" goto missing
if not exist "session.mjs" goto missing
if not exist "marketplace\.agents\plugins\marketplace.json" goto missing
set "meterCli=codex.exe"
where codex.exe >nul 2>nul && goto plugin
for /f "delims=" %%F in ('dir /b /ad /o-d "%LOCALAPPDATA%\OpenAI\Codex\bin" 2^>nul') do if exist "%LOCALAPPDATA%\OpenAI\Codex\bin\%%F\codex.exe" (
  set "meterCli=%LOCALAPPDATA%\OpenAI\Codex\bin\%%F\codex.exe"
  goto plugin
)
goto nocli
:plugin
if /i "%~1"=="--refresh" goto refresh
"%meterCli%" plugin marketplace add "%CD%\marketplace" || goto nocli
:refresh
"%meterCli%" plugin add token-usage@local-token-tools || goto nocli
if /i "%~1"=="--refresh" exit /b 0
echo Codex 查询插件已安装。
if /i not "%~1"=="--test" echo installed> ".meter-plugin-installed"
if /i "%~1"=="--test" goto done
goto button
:nocli
if /i "%~1"=="--refresh" exit /b 1
echo 查询插件未安装，请检查 Codex CLI 和上方提示。圆钮可以单独运行。
if /i "%~1"=="--test" exit /b 1
:button
start "" "%CD%\SessionButton.exe" "%meterNode%"
if errorlevel 1 goto missing
echo 圆钮已启动。请保留此目录，在 Codex 中打开已有对话。
choice /c YN /m "是否在登录 Windows 时自动启动圆钮？Y 是，N 否"
if errorlevel 2 goto done
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; $path=Join-Path ([Environment]::GetFolderPath('Startup')) 'Codex Token Meter.lnk'; $s=(New-Object -ComObject WScript.Shell).CreateShortcut($path); $s.TargetPath=(Resolve-Path 'SessionButton.exe').Path; $s.WorkingDirectory=(Get-Location).Path; $s.Arguments=[char]34+(Get-Command $env:meterNode -CommandType Application | Select-Object -First 1).Source+[char]34; $s.Save()"
if errorlevel 1 echo 设置自动启动失败。可再次运行本脚本。
:done
popd
if /i not "%~1"=="--test" pause
exit /b 0
:neednode
echo 请先安装 Node.js 18 或更高版本，然后重新运行。
goto failed
:missing
echo 请将 ZIP 全部解压后再运行，并检查安装文件是否完整。
:failed
popd
if /i not "%~1"=="--test" pause
exit /b 1
