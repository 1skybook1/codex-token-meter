# Codex Token 统计 · Codex Token Meter

**简体中文** · [English](README.en.md)

A Windows companion for Codex. Track tokens, output speed, cache hits and context usage locally, with optional update checks via GitHub Releases.

在 Windows 版 Codex 中，点击模型选择器左侧的圆钮，就能看到这次对话用了多少 Token、缓存命中率有多高、上下文还剩多少。圆钮外环显示上下文占用估算值，收起后不占用输入栏下方的空间。

**[下载 Windows 安装包](https://github.com/1skybook1/codex-token-meter/releases/latest/download/Codex-Token-Windows.zip)** · [查看发行说明](https://github.com/1skybook1/codex-token-meter/releases/latest) · [统计口径](#统计口径)

<p>
  <img src="docs/session.png" width="46%" alt="浅色模式下的会话统计和输出速度">
  <img src="docs/context.png" width="46%" alt="深色模式下的上下文占用和剩余容量">
</p>

*界面预览使用模拟数据。*

## 安装

1. 在 Windows 10 或 11 上安装并登录 Codex 桌面版。运行环境需要 .NET Framework 4.x 和 Node.js 18 或更高版本。脚本会先查找 Codex 自带的 Node.js。
2. 下载发行版中的 **Codex-Token-Windows.zip**，全部解压到固定目录。请保留解压后的文件夹，插件市场和启动快捷方式会引用它。
3. 双击 **一键安装.cmd**，按提示选择是否随 Windows 登录启动。脚本会尝试用 Codex CLI 安装查询插件。没有 CLI 时也可以使用圆钮和本机报表。
4. 打开一个已有对话，点击圆钮，再点任意一行查看详情。再次点击同一行返回摘要，点击面板外或按 `Esc` 收起。

从 GitHub 的 **Code → Download ZIP** 下载的是源码。请先运行 `编译圆钮.cmd`，生成 `SessionButton.exe` 后再安装。Windows 发行包中的程序未做代码签名。

## 更新

**从 v1.0.0 升级**：先从托盘退出旧版，下载最新发行包并解压到原目录，运行一次 `一键安装.cmd`。如果用的是 Git 源码目录，请改用独立的发行包目录，或更新源码后重新编译。

从 v1.1.0 起，圆钮启动约 6 秒后检查一次 [GitHub 最新正式版](https://docs.github.com/en/rest/releases/releases#get-the-latest-release)，之后每 24 小时检查一次。网络失败时约 1 小时后重试。只有运行圆钮的电脑会自动检查。

- 右键点击系统托盘图标，可手动**检查更新**、取消**自动检查更新**，也可查看发行说明。
- 有新版时会提示。确认后才下载 ZIP，检查 SHA-256、程序版本与插件版本，备份并替换运行文件，随后重启圆钮。不会重启 Codex。安装包与校验信息来自同一个 GitHub 仓库，校验用于检测文件差异。
- 更新保留原有启动快捷方式。备份位于安装目录的 `.meter-backup-*` 文件夹。文件替换或启动进程失败时会尝试还原。若 Codex CLI 刷新失败，请重新运行一键安装。源码和文档请从仓库单独获取。
- 自动更新仅适用于独立解压的发行包。Git 工作目录会提示手动更新，避免覆盖本地改动。

## 三种查看方式

| 入口 | 适合查看的内容 |
| --- | --- |
| 模型按钮旁的圆钮 | 当前对话的速度、轮数、步数、Token 明细和上下文占用 |
| 双击 `查看用量.cmd` | 今天、近七天、本月及全部本机用量，最近 14 个活跃日的趋势和近七天各模型用量。按 `R` 刷新、`Q` 退出 |
| 在 Codex 中输入 `$token-usage 统计最近七天各模型的用量` | 让 Codex 根据本机记录回答问题。安装后可新开对话，必要时重启 Codex |

圆钮通过 Windows 辅助功能定位输入栏，作为独立浮层运行。三组详情共用固定大小的面板，支持浅色和深色显示。开启系统界面效果时，点击切换有约 135 毫秒的渐变。

## 统计口径

| 指标 | 计算方法 |
| --- | --- |
| 轮数与步数 | 按对话轮次 ID 去重，每次模型响应记为一步。一轮对话可以包含多次工具调用和模型响应 |
| 输出速度 | 最近一步的输出 Token 数除以估算耗时，包含首字等待。模型完成响应后更新，无法逐 Token 测速 |
| 缓存命中率 | 缓存读取量除以输入总量。缓存计入输入，推理计入输出，均不重复累加 |
| 上下文占用 | 最近一次响应的输入与输出总量除以模型窗口容量。压缩上下文后，估算值可能与客户端显示不同 |
| 本机累计用量 | 按会话累计值的变化量统计，归入事件发生的本地日期。近七天包含今天。自动审核等独立会话可能计入本机汇总 |

圆钮约每 3 秒检查一次本地数据。历史日志缺失、会话分叉、计数重置都可能造成偏差。统计结果仅供参考，无法用于确认官方账单或套餐余额。

## 数据与隐私

本地脚本读取 `CODEX_HOME`（默认 `~/.codex`）下的会话索引、`sessions` 和 `archived_sessions` 日志。圆钮和命令行报表在本机计算，无需 API Key，也不会主动上传会话或统计结果。通过 Codex 对话查询时，统计结果会进入该次对话，并消耗 Token。

检查更新时会向 GitHub 请求公开发行信息，可能使用发行附件中的 `update.json`。请求不包含聊天内容、用量、账号或访问令牌。

请勿在公开反馈中附上原始会话日志、登录凭据或带有私人对话的截图。

## 常见问题

**看不到圆钮怎么办？** 确保 Codex 窗口在前台，并打开有用量记录、标题唯一的对话。窗口太窄、标题重名、索引尚未同步或界面布局变化时，程序会隐藏圆钮。可先用 `查看用量.cmd` 检查日志。

**如何退出或卸载？** 右键系统托盘中的统计图标选择退出。若启用了登录启动，按 `Win + R`，输入 `shell:startup`，删除 `Codex Token Meter` 快捷方式。然后依次运行下列命令移除插件和本地市场。

```powershell
codex plugin remove token-usage@local-token-tools
codex plugin marketplace remove local-token-tools
```

## 开发与测试

在项目目录运行以下命令。统计脚本只使用 Node.js 内置模块。

```powershell
node test.mjs
node session.test.mjs
node marketplace/plugins/token-usage/skills/token-usage/usage.mjs --json
```

用 PowerShell 编译界面测试并生成模拟数据预览。测试覆盖圆钮位置、三组详情、连续切换和收起操作，预览图保存在系统临时目录。

```powershell
$fx='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
& "$fx\csc.exe" /nologo /target:exe /main:TestRunner /codepage:65001 /reference:"$fx\WPF\UIAutomationClient.dll" /reference:"$fx\WPF\UIAutomationTypes.dll" /reference:"$fx\WPF\WindowsBase.dll" /reference:System.Web.Extensions.dll /out:"$env:TEMP\MeterTest.exe" /reference:System.IO.Compression.dll TokenMeter.cs Update.cs MeterTests.cs
$OutputEncoding=[Text.UTF8Encoding]::new($false)
node demo.mjs | & "$env:TEMP\MeterTest.exe"
```

## 如何发布新版

1. 将 `Update.cs` 中正式构建的 `AssemblyVersion` 和 `marketplace/plugins/token-usage/.codex-plugin/plugin.json` 的 `version` 同步递增，例如 `1.2.0.0` 和 `1.2.0`。
2. 在 Windows 项目目录运行 PowerShell 脚本 `.\build-release.ps1`。它会在临时目录编译并测试，生成 `dist/Codex-Token-Windows.zip` 和 `dist/update.json`。
3. 提交源码并在 GitHub 创建正式 Release，标签采用 `v1.2.0` 这样的格式。把上面两个文件按原名一起上传，发布并设为 **Latest**。仅推送代码或创建标签不会触发升级。

更新器只替换 `Releases.Files` 中列出的运行文件。引入新运行依赖前，需要先发布能识别这些文件的过渡版本，或指导用户手动安装完整包。
