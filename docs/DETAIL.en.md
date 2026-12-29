**Approve DeepSeek Harness permissions from any window — on macOS and Windows.**

DSH Flick is a menu bar and system tray companion for DeepSeek Harness (DSH). When DSH asks for a
permission while its window is out of sight, the request appears in the macOS menu bar or the
Windows system tray, and one click answers it. The same panel opens DSH, starts a session, and
jumps to recent sessions.

![DSH Flick native panel and recent sessions](preview.svg)

## Platforms

| | macOS | Windows 10 / 11 |
| --- | --- | --- |
| Companion | Menu bar app (Swift) | System tray app (C# WinForms) |
| Build | Universal, Apple Silicon + Intel | x64 |
| Toggle the panel | Click the icon or **⌥⌘D** | Click the tray icon or **Ctrl+Alt+D** |
| Standalone app | optional (macOS only) | — |

Both companions share one Host plugin, page half and loopback bridge.

## Features

- **Approvals** — Reject / Allow once / View details for pending requests, a red count badge,
  auto-open when DSH isn't visible (on by default), and auto-dismiss after 1 s with hover pause;
  moving the pointer off an idle panel closes it immediately
- **Sessions** — open DeepSeek Harness, start a new session, and jump to the five most recent
  top-level sessions
- **Quick panel** — never activates DSH or takes keyboard focus; right-click menu; Hide icon until
  the next DSH start
- **Privacy** — loopback only, reads DSH's login state read-only, no additional permissions, no
  telemetry

## Requirements

- DeepSeek Harness desktop `0.4.0-rc.1` or later in the `0.4.x` line, signed in at least once
- macOS 14 or later, or Windows 10 / 11 x64 (Windows: .NET Framework 4.8)
- No administrator privileges; no Accessibility, Input Monitoring or Screen Recording permission

## Install

```bash
dsh plugin --profile desktop add dsh-flick
```

Then enable **DSH Flick** in the **Plugins** panel in the DSH main window and restart DSH once.
You can also install a downloaded `dsh-flick-<version>.tgz` (Plugins → Add plugin) or the GitHub
repository.

Full documentation: <https://github.com/rigelmansid/dsh-flick> ·
[Windows guide](https://github.com/rigelmansid/dsh-flick/blob/main/README.WINDOWS.md)
