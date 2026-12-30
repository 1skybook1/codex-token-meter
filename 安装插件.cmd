@echo off
chcp 65001 >nul
setlocal
codex plugin marketplace add "%~dp0marketplace" || goto fail
codex plugin add token-usage@local-token-tools || goto fail
echo 安装完成，请在 Codex 新对话中输入 $token-usage 统计今天的用量
pause
exit /b 0
:fail
echo 安装失败，请查看上方提示。仍可双击查看用量。
pause
exit /b 1
