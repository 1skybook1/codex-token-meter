@echo off
chcp 65001 >nul
setlocal
set "runtime=node"
where node >nul 2>nul || set "runtime=%USERPROFILE%\.cache\codex-runtimes\codex-primary-runtime\dependencies\node\bin\node.exe"
:report
"%runtime%" "%~dp0marketplace\plugins\token-usage\skills\token-usage\usage.mjs"
if errorlevel 1 (pause & exit /b 1)
choice /c RQ /m "R 刷新，Q 退出"
if errorlevel 2 exit /b 0
cls
goto report
