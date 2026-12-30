# v1.1.2 · 多模型统计与显示优化 / Multi-model reporting and display fixes

## 中文

**v1.1.2 合并了多模型统计和外观修复。** 使用 v1.1.0 的用户可以直接升级，无需先安装 v1.1.1。

### 多模型统计

- 点击圆钮的「上下文占用」，查看当前模型、服务商、窗口大小和数据来源。切换模型时会清除上一个模型的上下文读数。
- 本机报表按服务商和模型分组，优先统计单次响应用量，减少重复记录和继承计数造成的偏差。
- 普通数字来自日志或完整字段的计算。**≈** 表示估算，**≥** 表示已知小计，**—** 表示缺失或不适用。缺少缓存数据时不再显示为 0%。
- 可解析日志中保留的 OpenAI Responses、Chat Completions、DeepSeek、Claude 和 Gemini 常见用量字段。第三方格式用模拟记录测试，实际可见数据取决于接入服务。中转服务只返回别名时，无法确认背后的模型。

### 外观与文字

- 修复了打字时深色面板偶尔变亮的问题。自动模式会忽略取色失败和短暂干扰，连续三次检测一致后才切换主题。
- 右键托盘图标，打开「外观」，选择跟随 Codex、固定深色或固定浅色。
- 文字以目标分辨率的 3 倍绘制，再缩放到当前显示尺寸，改善中文笔画和数字在高 DPI 屏幕上的清晰度。

### 安装与升级

使用 v1.1.0 发行包时，右键托盘图标选择「检查更新」，确认后即可安装。首次安装或从 v1.0.0 升级时，请退出旧圆钮，下载下方的 **Codex-Token-Windows.zip**，完整解压到固定目录并运行 `一键安装.cmd`。已有安装请沿用原目录。无需单独下载 `update.json`。

## English

**v1.1.2 combines multi-model reporting with the theme and text fixes.** You can upgrade directly from v1.1.0.

### Model and provider reporting

- Open the context panel to see the current model, provider, window size and data source. Switching models clears the previous model’s context reading.
- Local reports group usage by provider and model. Per-response counts take priority to reduce double counting from duplicate events and inherited totals.
- Plain numbers come from logs or calculations on complete fields. **≈** means estimated, **≥** marks a known subtotal, and **—** means unavailable or not applicable. Missing cache data no longer appears as a 0% hit rate.
- The parser recognizes common OpenAI Responses, Chat Completions, DeepSeek, Claude and Gemini fields when present in Codex logs. Third-party formats were tested with simulated records. A gateway may expose only an alias or omit usage fields.

### Appearance and text

- Fixed intermittent flashes of light mode while typing in dark mode. Automatic detection ignores invalid readings and requires three consistent samples before switching.
- Right-click the tray icon and open **外观** to follow Codex or lock the theme to dark or light.
- Text renders at three times the target resolution before downsampling for sharper characters and numbers on high-DPI displays.

### Install or upgrade

With a v1.1.0 release installation, right-click the tray icon and choose **检查更新** to update. For a new installation or an upgrade from v1.0.0, exit any running copy, download **Codex-Token-Windows.zip**, extract all files and run `一键安装.cmd`. Keep the original folder when upgrading. The app retrieves `update.json` automatically.

Windows 10/11 · Node.js 18+ · .NET Framework 4.x · 未签名 / Unsigned
