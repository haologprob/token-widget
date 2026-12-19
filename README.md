# HaoLogProb Token Widget

**A lightweight, fast AI usage widget for Windows.** It shows how much of your **Claude Code, Codex and Antigravity** plan
limits you have used, and when they reset, right at the edge of your screen. It's free and open source.

<p align="center">
  <img src="docs/images/tab.png" width="72" alt="The edge tab: one row per tool with the % used of its closest limit">
  &nbsp;&nbsp;&nbsp;
  <img src="docs/images/overview.png" width="360" alt="The panel's overview: Claude Code 42% used, Codex 84% used in amber, Antigravity 19% used, each with its reset time">
</p>

<p align="center"><sub>The edge tab and the panel it opens, with example numbers.</sub></p>

Hover at the right edge of the screen → a tab slides out showing each tool and the % used of its closest limit.
Click it → a panel with every limit. Hover the icon rail → labels slide out.
Right-click the tab → *Pin tab*, *Refresh now*, *Settings…*, *Quit*. *Pin tab* (or the pin button in the panel header) keeps
the tab on screen so your usage is always in view.

<p align="center">
  <b>Enjoying it?</b> Please give it a ⭐ at the top of this page, or support its development.<br>
  We really appreciate it. Thank you!
</p>

<p align="center">
  <a href="https://buymeacoffee.com/haologprob"><img src="docs/images/support.png" width="299" alt="Buy HaoLogProb a coffee"></a>
</p>

## Light and fast

It stays out of sight until you move the mouse to the edge, and it's a native Windows app with no browser engine inside.

| | Version 0.1.2 on a Windows 11 PC |
|---|---|
| Memory | about 20 MB while it waits, 40 MB with the panel open (as Task Manager counts it) |
| CPU while it waits | about 0.5 % of one core |
| Startup | under half a second |
| Download | 16 MB, no installer |

Your numbers can differ a little. They don't include Google's own `agy` tool, which the widget runs briefly to read your
Antigravity usage.

## Install

You need 64-bit Windows 11, or Windows 10 version 2004 or later. There is no installer and nothing else to install.

1. Download `HaoLogProbTokenWidget-win-x64.zip` from the [latest release](../../releases/latest).
2. Extract the whole zip to a folder you'll keep, for example `C:\Tools\HaoLogProbTokenWidget`. The app needs the files beside it.
3. Run `HaoLogProbTokenWidget.exe`. The app isn't signed yet, so Windows may say it "protected your PC". If you downloaded it from
   this repository, choose **More info → Run anyway**.
4. Move the mouse to the right edge of your main screen and click the tab that slides out.

Then set up the tools you use:

* **Claude Code** (Pro or Max): in the panel, open **Settings** (the gear) → **Claude Code** → **Connect**, and confirm. Your
  limits appear after Claude Code's next reply. [What Connect changes](#the-one-setting-it-changes).
* **Codex:** nothing to do. Limits appear once you've used Codex.
* **Antigravity:** needs `agy` v1.5.22 or later, signed in.

Turn off any tool you don't use under **Settings → Tools**. **Start with Windows** is in Settings too, and is off at first.

<p align="center">
  <img src="docs/images/claude.png" width="300" alt="Claude Code's page: the 5-hour and weekly limits with their reset times">
  &nbsp;&nbsp;
  <img src="docs/images/settings.png" width="300" alt="Settings: which tools to show, alert levels, refresh interval, Start with Windows and Connect for Claude Code">
</p>

**Update:** quit the widget (right-click the tab → *Quit*), replace the files in its folder with the new ones, and start it
again. If you move the folder, click **Connect** again, because Claude Code's setting holds the app's full path.

**Coming from MeowKO Token Widget (0.1.3 or earlier)?** It's the same app with a new name. Quit the old one, then start the new one:
it copies your settings. If you use Claude Code, click **Connect** once more before you delete the old program.
The old settings stay in `%APPDATA%\MeowKOTokenWidget` and `%USERPROFILE%\.meowkotokenwidget` until you delete them.

**Uninstall:**

1. In Settings, click **Disconnect** and turn off **Start with Windows**. Skipping Disconnect leaves Claude Code calling an
   app that's no longer there, and your status line stays blank until you put it back from the backup described below.
2. Right-click the tab → *Quit*, then delete the app's folder.
3. To remove its data too, delete `%APPDATA%\HaoLogProbTokenWidget` and `%USERPROFILE%\.haologprobtokenwidget`. One small registry entry for
   its notifications stays behind and does nothing: `HKCU\Software\Classes\AppUserModelId\HaoLogProbTokenWidget`.

## What it reads

HaoLogProb Token Widget reads only what your tools hand you: Claude Code's status line feed, Codex's own session logs, and
Antigravity's `agy usage` command. It never reads a login, token or cookie, and makes no network
requests of its own; `agy` goes online to ask Google for your quota.

| Tool | Where the numbers come from |
|---|---|
| Claude Code | Its status line feed, after you click **Connect** in Settings. Claude Code passes `rate_limits` (5-hour, weekly and, if you have one, spend limit) to its status line command on each update; a small relay copies only those numbers to `~\.haologprobtokenwidget\claude-statusline.json`, then runs your previous status line unchanged. Pro and Max plans only. |
| Codex | The rate-limit snapshots Codex writes into its own session logs, `~/.codex/sessions` (or `$CODEX_HOME/sessions`). |
| Antigravity | `agy usage --json`, Google's documented command (reports 0 tokens, 0 turns). Needs agy v1.5.22+. Tracks Antigravity's own models; Settings → *Also track its Claude and GPT models* adds that group too. |

Numbers update when you use the tools. A reading older than 15 minutes shows as *stale*, with when it was last seen.

It never sends a prompt to any model and never runs a CLI in prompt mode.

## The one setting it changes

It changes one setting in Claude Code, only when you click Connect, and Disconnect puts it back exactly.

What Connect changes: `statusLine.command` in `~/.claude/settings.json` becomes
`<path to HaoLogProbTokenWidget.exe> --claude-statusline`. Everything else in that file stays as it was, including your status
line's `padding` and `refreshInterval`. Your previous status line is saved first, in `~\.haologprobtokenwidget\statusline-previous.json`, and keeps
running: the relay passes it the same input and shows its output. Before the first change, a copy of the file is kept as
`settings.json.haologprobtokenwidget-backup`. If you or another tool later replace the status line, HaoLogProb Token Widget shows
*Not connected* and leaves it alone.

## Alerts

* **80 %** (editable): the tab slides out with an amber edge and stays until you open the panel.
* **95 %** (editable): red edge plus one Windows notification.
* When a limit you had warned on resets: one notification.

Each alert fires once per tool, window and reset period. Mute any tool in Settings.

## Build

Requires the .NET 10 SDK and Visual Studio 2022 C++ build tools (for Native AOT).

```powershell
dotnet test
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
.\publish\HaoLogProbTokenWidget.exe
```

`tools\package.ps1` builds the release zip into `dist\`, with the license and third-party notices. Release
downloads are built by GitHub from this repository ([build.yml](.github/workflows/build.yml)).

Debug flags: `--open` (start with the panel open), `--fake-states` (fake readings, one state per tool, stored under
`%TEMP%\HaoLogProbTokenWidget-fake`; Connect there edits a test file, never your real Claude settings),
`--fake-states --fake-alert warn|crit|reset`.

`dotnet run --project tools\TokenWidget.Shots -- docs\images` redraws this page's images from the app's own windows, with
example numbers.

`tools\TokenWidget.Probe` prints one source live: `dotnet run --project tools\TokenWidget.Probe -- claude|codex|antigravity`.

## Notes

* Safety latch: if `agy usage` ever reports used tokens or a model turn, the widget stops calling agy for the rest of
  the session and shows "agy usage reported model activity — stopped".
* Settings, cache and alert history live in `%APPDATA%\HaoLogProbTokenWidget\`. The two files the relay shares with the widget
  live in `~\.haologprobtokenwidget\`, beside `~\.claude`, because Claude Code can run under a host that gives it a private copy
  of `%APPDATA%`.

## Support

HaoLogProb Token Widget is free. If it saves you a surprise limit, you can support its development at
[Buy Me a Coffee](https://buymeacoffee.com/haologprob).

<p align="center">
  <a href="https://buymeacoffee.com/haologprob"><img src="docs/images/support.png" width="299" alt="Buy HaoLogProb a coffee"></a>
</p>

## License

Copyright (C) 2026 HaoLogProb. HaoLogProb Token Widget is free software under the GNU General Public License v3.0: you may use,
study, share and change it, and anything you distribute that is built on it must stay under the same license. See
[LICENSE](LICENSE). Bug reports and ideas are welcome; see [CONTRIBUTING.md](CONTRIBUTING.md).

## Credits

Made by HaoLogProb, with support and contributions from CC.

---

Not affiliated with or endorsed by Anthropic, OpenAI or Google. Product names are trademarks of their owners.
