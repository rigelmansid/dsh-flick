# DSH Flick

**Approve DeepSeek Harness permissions from any window — on macOS and Windows.**

A small menu bar / system tray companion for DeepSeek Harness. When DSH asks for a permission
while its window is out of sight, the request shows up in the macOS menu bar or the Windows
system tray, and one click answers it. The same panel opens DSH, starts a session and jumps to
recent sessions. The plugin starts the native companion with DSH and stops it when DSH quits.

Full documentation and screenshots:
<https://github.com/rigelmansid/dsh-flick>

> Unofficial personal project, not affiliated with DeepSeek. The icons are original and contain
> no DeepSeek artwork.

## Platforms

| | macOS | Windows 10 / 11 |
| --- | --- | --- |
| Companion | Menu bar app (Swift) | System tray app (C# WinForms) |
| Build | Universal (Apple Silicon + Intel) | x64 |
| Toggle the panel | Click the icon or **⌥⌘D** | Click the tray icon or **Ctrl+Alt+D** |
| Approvals, recent sessions, new session, open DSH | ✅ | ✅ |
| Pending badge, auto-open, auto-dismiss, hover pause | ✅ | ✅ |
| Standalone app | ✅ optional | — |

The two companions share the same Host plugin, page half and loopback bridge. See
[README.WINDOWS.md](../README.WINDOWS.md) for the Windows guide and verification scope.

## Requirements

- DeepSeek Harness desktop, `0.4.0-rc.1` or later in the `0.4.x` line, signed in at least once
- macOS 14 or later (universal), or Windows 10 / 11 x64
- Windows only: .NET Framework 4.8 (included in current Windows 10)
- No administrator privileges; no Accessibility, Input Monitoring or Screen Recording permission

## Install

From npm:

```bash
dsh plugin --profile desktop add dsh-flick
```

From GitHub, or from a downloaded `.tgz`:

```bash
dsh plugin --profile desktop add "git+https://github.com/rigelmansid/dsh-flick.git"
dsh plugin --profile desktop add /path/to/dsh-flick-<version>.tgz
```

Then open the **Plugins** panel in the left sidebar of the DSH main window, enable **DSH Flick**,
and restart DSH once. The icon appears in the menu bar (macOS) or notification area (Windows)
while DSH is running.

> Use the **Plugins** panel to enable, disable or remove the plugin. **Settings → Built-in
> plugins** is a read-only list: it shows the status but has no toggle.

On macOS, if the standalone `~/Applications/DSH Flick.app` is running when the plugin starts, the
plugin's copy exits at once (one instance at a time). Quit the standalone app and restart DSH to
switch to plugin mode. Windows has no standalone app.

Installing from a local folder links DSH to that folder; moving or deleting it breaks the
plugin. Use the release `.tgz` or the npm package to avoid that.

## Features

**Approvals**

- Each card shows the session title, the requested permission and
  **Reject / Allow once / View details**
- Answers go through the same `PendingApproval.answer()` the DSH composer uses, so the panel and
  the main window always agree on what's still pending
- Several sessions waiting at once stack vertically; the panel grows to a cap, then scrolls
- A red count badge stays on the icon while anything is pending
- The approval panel never activates the app or takes keyboard focus. It stays until you decide;
  one second after your answer it closes if no decisions remain, and stays open when a new
  pending request exists. Opened manually with nothing pending, it also closes after one
  second unless a new request arrives. Hovering over the panel keeps it open; moving the pointer
  off an idle panel closes it immediately, while pending approvals keep it visible

**Sessions**

- **Open DeepSeek Harness**: bring the main window forward, or launch it
- **New session**: start one in the current or most recent workspace and open it
- **Recent sessions**: the five latest top-level sessions, one click to jump

**Menu bar / system tray**

- **⌥⌘D** (macOS) or **Ctrl+Alt+D** (Windows) shows or hides the panel from any app
- The macOS template icon follows the light or dark menu bar and dims when offline; the Windows
  tray tooltip shows the connection state and pending count
- The header shows the connection state and the loopback port DSH is using
- **Hide icon** removes it for this DSH run; it returns next time DSH starts
- Right-click gives Open, New session, Recent sessions, Reconnect, About and Hide icon

## Settings

| Setting | Default | Effect |
| --- | --- | --- |
| **Auto-open approval panel** (`autoOpenApprovals`) | on | Pop the panel up for a new request while DSH isn't visible. When off, only the red badge appears |

The setting is shared by both platforms.

## Limitations

- **Allow once only.** The panel offers **Allow once** and **Reject**; use **View details** for
  anything else.
- **Mirrors DSH's own pending state.** One request per session is visible at a time, and approvals
  disappear if the DSH page is closed.
- **Recent sessions** come from `ctx.sessionQuery` and need it to be available in the profile.
- **Tied to DSH internals.** A DSH upgrade may change the client services or route forwarding; if
  the bridge is unavailable, the panel falls back to open + status.
- **A separate process.** The menu bar / tray app runs on its own; DSH only manages its lifetime.
- **Fixed hotkeys.** `⌥⌘D` and `Ctrl+Alt+D` aren't configurable.
- **Not signed or notarized.** The macOS app is ad-hoc signed and not notarized; the Windows
  companion is unsigned. Neither has an installer or auto-update.
- **Windows** is plugin mode only, x64 only. Its WinForms UI has not yet been exercised on a
  physical Windows 10 machine; the core logic is covered by tests and the exe is cross-compiled.
- **Desktop DSH only.** CLI-only or remote DSH isn't supported.

## How it works

The plugin starts `resources/DSH Flick.app --managed --native-menu` on macOS, or
`resources/win-x64/DSHFlick.exe --managed --native-menu` on Windows, and holds a stdin pipe open.
The companion exits when the pipe closes or the DSH host process disappears, so quitting DSH,
disabling the plugin or a crash removes the icon without leaving anything behind.

The companion discovers DSH's local web service and signs a browser-session cookie from DSH's
credentials (read-only). The native panel talks to the plugin over a loopback-only bridge:

| Route | Purpose |
| --- | --- |
| `GET /dsh-flick/api/ping` | bridge health and page heartbeat |
| `GET /dsh-flick/api/recent?limit=5` | recent sessions from `ctx.sessionQuery` |
| `POST /dsh-flick/api/action` | queue `new-session` / `open-session` |
| `GET /dsh-flick/api/pending` | page long-polls queued commands |
| `POST /dsh-flick/api/ack` | page reports a command ran |
| `POST /dsh-flick/api/approvals/sync` | page mirrors its pending approvals |
| `GET /dsh-flick/api/approvals` | pending approvals and the auto-open setting |
| `POST /dsh-flick/api/approval-answer` | queue an allow / reject decision for the page |

The page half long-polls `/pending` (waiting up to 20 s per request) and calls
`ctx.uiWorkspace.startSession()` or `ctx.uiWorkspace.openSession(id)`. It mirrors
`ctx.uiSession.sessionStatus.pendingInteraction` to the host and submits panel decisions through
`PendingApproval.answer()`. Requests are checked against the DSH browser credential when the
connection service is available.

It is loopback-only, sends no telemetry, and reads the DSH browser-session signing secret
read-only. Credentials and cookies are never written to the log.

## Build the bundled app

From the repository root:

```sh
./scripts/build-plugin.sh              # macOS native build -> plugin/resources/
./scripts/build-plugin.sh --universal  # arm64 + x86_64 for release
./scripts/build-windows.sh             # Windows x64 app -> plugin/resources/win-x64/
```

Windows needs the .NET SDK; macOS needs the Xcode Command Line Tools. A plugin installed from a
local folder is linked to it, so don't move or delete the checkout. `npm pack` builds the
`dsh-flick-<version>.tgz` release package.

## License

MIT
