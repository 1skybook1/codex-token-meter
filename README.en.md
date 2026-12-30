# Codex Token Meter

[简体中文](README.md) · **English**

Click the button beside the model selector in Codex for Windows to see token usage, cache hit rate, output speed and remaining context. Local reports separate models by provider, even when two services use the same model name.

**New in v1.1.2** · See where each context window size came from and which values are estimates. Dark mode stays stable while typing, and text is sharper on high-DPI displays. [Read the bilingual release notes](CHANGELOG.md#english).

**[Download for Windows](https://github.com/1skybook1/codex-token-meter/releases/latest/download/Codex-Token-Windows.zip)** · [Release notes](https://github.com/1skybook1/codex-token-meter/releases/latest)

<p>
  <img src="docs/session.png" width="46%" alt="Session statistics and output speed in light mode">
  <img src="docs/context.png" width="46%" alt="Context usage and available capacity in dark mode">
</p>

The screenshots use sample data. The desktop controls and installer are in Chinese.

## Install

1. Sign in to Codex for Windows 10 or 11. The app uses .NET Framework 4.x and Node.js 18 or later. The installer looks for the Node.js runtime bundled with Codex first.
2. Extract **Codex-Token-Windows.zip** to a permanent, writable local folder. The startup shortcut and plugin marketplace reference that folder.
3. Run **一键安装.cmd**. Choose Y to start at Windows sign-in or N to launch manually. The installer uses the Codex CLI for the in-chat skill. The desktop button and local report work independently.
4. Open an existing conversation. Click the button to see three summaries, then select a row to view details. Click the row again to go back, or click outside the panel or press Esc to close.

The executable is unsigned. To build from the source archive instead, run `编译圆钮.cmd` before running the installer.

## Appearance

Right-click the tray icon and open **外观** to follow Codex (**跟随 Codex**) or lock the appearance to dark (**固定深色**) or light (**固定浅色**). The choice persists on this computer.

Automatic mode samples background colors around the input toolbar, ignoring obscured or unreadable points. After the initial detection, three consecutive readings must agree before the theme changes. Text is rendered at three times the target resolution and downsampled for the current monitor.

## Updates

**Upgrading from v1.0.0** requires one manual install. Exit the old tray app, extract the latest release over the previous installation, and run `一键安装.cmd` again.

From v1.1.0 the running tray app checks for the [latest stable GitHub release](https://docs.github.com/en/rest/releases/releases#get-the-latest-release) about six seconds after launch and every 24 hours after that. Network failures are retried after an hour. Right-click the tray icon to check now (**检查更新**), toggle automatic checks (**自动检查更新**), or open the release notes.

The app asks before downloading the ZIP. It compares its SHA-256 digest with release metadata, checks the app and plugin versions, backs up runtime files under `.meter-backup-*`, and restarts the button. The digest and archive come from the same repository. This checks file integrity, not publisher identity. If replacing files or starting the new process fails, the app attempts to restore the backup. If the CLI refresh fails, rerun the installer.

In-place updates apply to extracted release packages. Git checkouts receive a manual update prompt to protect local changes. Documentation and source files are maintained separately.

## Model detection

Open the context panel for the model, provider and window source. Recorded window sizes take priority over estimates from matching local settings and the model catalog. A gateway alias may be the only name available. Reports separate models by provider and model ID. No provider calls are made for discovery.

Plain numbers are logged or calculated from complete records. ≈ indicates an estimate, ≥ indicates a subtotal from incomplete records, and — means unavailable or not applicable. A reported zero stays zero. The parser recognizes Codex records and common OpenAI-compatible, DeepSeek, Claude and Gemini usage fields when present in the logs. Third-party formats were tested with simulated records.

## Reports

| Entry point | What it shows |
| --- | --- |
| Model selector button | Current session, token breakdown and context usage. The Windows overlay uses UI Automation to find the input toolbar. |
| `查看用量.cmd` | Today, seven days including today, current month, lifetime totals, the last 14 active days and recent totals by provider and model. R refreshes and Q exits. |
| `$token-usage Show my token usage by model for the last seven days` | A report in Codex. Start a new chat or restart Codex if the skill has just been installed. |

A turn is a distinct turn ID. Each model response counts as a step. Output speed is estimated from the last completed step and includes time waiting for the first token. Cache hit rate is cached input divided by all input. Cached input and reasoning output are already included in the corresponding totals. The panel divides recorded context usage by the window size. When the used count is missing, it estimates usage from the latest input and output.

The button checks local logs about every three seconds. The machine-wide report groups individual responses or changes in cumulative usage by local date and may include separate review sessions. Missing logs, forks, counter resets and context compaction affect estimates. These reports cannot establish billing or remaining plan limits.

## Privacy and troubleshooting

The scripts read the session index and logs under `CODEX_HOME`, normally `~/.codex`. Local reports need no API key. Update requests to GitHub fetch public release metadata and may use `update.json`. They do not include chat content, usage data or credentials. Asking Codex for a report adds the results to the chat and consumes tokens.

If the button is missing, bring Codex to the foreground, widen the window, and open a conversation with a unique title and usage records. A delayed session index or UI changes can prevent matching.

To uninstall, exit the tray app and delete the **Codex Token Meter** shortcut from `shell:startup` if enabled. Run `codex plugin remove token-usage@local-token-tools` followed by `codex plugin marketplace remove local-token-tools`.

## Build and publish

Run `node test.mjs` and `node session.test.mjs` for the statistics tests. To export a report, run `node marketplace/plugins/token-usage/skills/token-usage/usage.mjs --json`.

Bump the production assembly version in `Update.cs` and the version in `marketplace/plugins/token-usage/.codex-plugin/plugin.json` together. Run `.\build-release.ps1` on Windows. Publish a stable release tagged `vX.Y.Z` with both `dist/Codex-Token-Windows.zip` and `dist/update.json` under their original names, then mark it **Latest**. A commit or tag alone will not deliver updates. Existing clients only replace the runtime files listed in `Releases.Files`.
