<div align="center">

<img src="docs/images/icon.png" width="128" alt="DSH Flick icon">

# DSH Flick

**Approve DeepSeek Harness permissions from any window — on macOS and Windows.**

A small menu bar and system tray companion for DeepSeek Harness (DSH). When DSH asks for a
permission while its window is out of sight, the request appears in the macOS menu bar or the
Windows system tray, and one click answers it. The same panel opens DSH, starts a session, and
jumps to recent sessions.

[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-black?logo=apple)](#install)
[![Universal](https://img.shields.io/badge/Apple%20Silicon%20%2B%20Intel-universal-black)](#install)
[![Windows 10/11 x64](https://img.shields.io/badge/Windows-10%2F11%20x64-0078D4?logo=windows&logoColor=white)](README.WINDOWS.md)
[![DSH plugin](https://img.shields.io/badge/DSH-%E2%89%A5%200.2.2--rc.5-1f6feb)](#install)
[![Release](https://img.shields.io/github/v/release/rigelmansid/dsh-flick)](https://github.com/rigelmansid/dsh-flick/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue)](LICENSE)

**English** · [简体中文](README.zh-CN.md)

</div>

<p align="center">
  <img src="docs/preview.svg" width="560" alt="Sketch of the DSH Flick panel under the macOS menu bar: connection status, Open and New session buttons, recent sessions">
</p>

<p align="center"><sub>Sketch of the panel in the macOS menu bar. The Windows tray panel offers the same actions.</sub></p>

> Unofficial personal project, not affiliated with DeepSeek. The icons are original and contain no
> DeepSeek artwork. See [Trademarks and thanks](#trademarks-and-thanks).

---

## One companion, two platforms

The same DSH plugin package ships both native companions: a Swift menu bar app for macOS and a
C# WinForms system tray app for Windows. They share the Host plugin, the page half and the
loopback bridge.

| | **macOS** | **Windows 10 / 11** |
| --- | --- | --- |
| Companion | Menu bar app (Swift) | System tray app (C# WinForms) |
| Build | Universal, Apple Silicon + Intel | x64 |
| Toggle the panel | Click the icon or **⌥⌘D** | Click the tray icon or **Ctrl+Alt+D** |
| Approvals, recent sessions, new session, open DSH | ✅ | ✅ |
| Pending badge, auto-open, auto-dismiss, hover pause | ✅ | ✅ |
| Right-click menu | ✅ | ✅ |
| Standalone app | ✅ optional, see [below](#standalone-app-macos-only) | — |

Each companion works the way its platform expects: the macOS app lives in the menu bar with a
template icon that follows light and dark appearance, and the Windows app lives in the
notification area with a tray tooltip that shows the connection state and pending count.

> **Windows status.** The Windows companion is new in 0.3.0. Its core logic is covered by automated
> tests and the executable is cross-compiled; the WinForms UI (tray icon, panel, hotkey, window
> detection) has not yet been exercised on a physical Windows 10 machine. See the
> [Windows guide](README.WINDOWS.md) for the full verification scope.

---

## Why DSH Flick

- **Approve from wherever you are.** DSH window minimized, on another Space, or hidden behind a
  full-screen app? A new permission request appears in the menu bar / tray panel with the session
  it came from and what it wants. **Reject** or **Allow once** right there, or **View details** to
  jump to that session. You don't have to switch windows to keep an agent moving.
- **Light on purpose.** One small native panel: open DSH, start a session, the five latest
  sessions, pending approvals. No Dock icon on macOS, no taskbar window on Windows, no third-party
  dependencies, no Accessibility permission.
- **Comes and goes with DSH.** In plugin mode the DSH plugin starts it when DSH opens and it exits
  when DSH quits. No login item, no leftover background process.
- **Stays local.** It only talks to `127.0.0.1` and reads DSH's login state read-only.

---

## Features

### Approvals

- Each card shows the session title, the requested permission, and **Reject / Allow once / View details**
  (there is no "always allow" in the panel; use **View details** for other choices)
- Answers go through the same `PendingApproval.answer()` the DSH composer uses, so the menu bar or
  tray panel and the main window always agree on what's still pending
- Several sessions waiting at once stack vertically; the panel grows to a cap, then scrolls
- A red count badge stays on the icon while anything is pending
- **Auto-open approval panel** (on by default) pops the panel up when DSH isn't visible. Turn it off
  in the plugin settings to keep just the badge
- The approval panel never activates the app or takes keyboard focus. It stays on screen until you
  decide; one second after your answer it closes itself if no decisions remain (a new pending
  request keeps it open). Opened manually with nothing pending, it also closes after one second
  unless a new request arrives. Hovering over the panel keeps it open; moving the pointer off an
  idle panel closes it immediately, while pending approvals keep it visible until you decide

### Sessions

- **Open DeepSeek Harness**: bring the main window forward, or launch it
- **New session**: start one in the current or most recent workspace and open it
- **Recent sessions**: the five latest top-level sessions, one click to jump

### Menu bar and system tray

- **macOS**: an original monochrome template icon that follows the light or dark menu bar and dims
  when offline. The global hotkey **⌥⌘D** shows or hides the panel from any app, using Carbon
  `RegisterEventHotKey` (no Accessibility or Input Monitoring permission)
- **Windows**: a tray icon with a pending-count badge and a tooltip for the connection state and
  pending count. The global hotkey **Ctrl+Alt+D** toggles the panel, using Win32 `RegisterHotKey`;
  the panel opens at the bottom-right of the screen the pointer is on
- **Both**: the right-click menu has Open, New session, Recent sessions, Reconnect, About and Hide
  icon. **Hide icon** ends the companion for this DSH run; it comes back next time DSH starts

---

## Install

DSH Flick runs as a DSH plugin on macOS and Windows. macOS also has an optional standalone app;
Windows has plugin mode only.

### Requirements

- The DeepSeek Harness desktop app, `0.4.0-rc.1` or later in the `0.4.x` line, signed in at least once
- macOS 14 or later (universal: Apple Silicon + Intel), or Windows 10 / 11 x64
- Windows only: .NET Framework 4.8, included in current Windows 10 (install it on older builds)
- No administrator privileges, and no Accessibility, Input Monitoring or Screen Recording permission

### Install the plugin (macOS and Windows)

From npm:

```bash
dsh plugin --profile desktop add dsh-flick
```

From GitHub:

```bash
dsh plugin --profile desktop add "git+https://github.com/rigelmansid/dsh-flick.git"
```

Or download `dsh-flick-<version>.tgz` from
[Releases](https://github.com/rigelmansid/dsh-flick/releases/latest) and install it as a local
package — **Plugins → Add plugin** in DSH, or by path:

```bash
dsh plugin --profile desktop add /path/to/dsh-flick-<version>.tgz
```

Then:

1. Open the **Plugins** panel in the left sidebar of the DSH main window and enable **DSH Flick**.
2. Restart DSH once.
3. The icon appears in the menu bar (macOS) or notification area (Windows) while DSH is running.

> Use the **Plugins** panel to enable, disable or remove it. **Settings → Built-in plugins** is a
> read-only list: it shows the status but has no toggle.

On macOS, if the standalone app is already running when the plugin starts, the plugin's copy exits
at once (one instance at a time). Quit the standalone app before you switch to plugin mode.
Windows has no standalone app.

Installing from a local folder links DSH to that folder; moving or deleting it breaks the plugin.
Install the release `.tgz` or the npm package to avoid that.

### Standalone app (macOS only)

The standalone app is a separate 460×660 panel that embeds the signed-in DSH web UI. It does not
include the native approval cards; answer approvals in the embedded page.

Download `DSHFlick-<version>-macos-universal.zip` from
[Releases](https://github.com/rigelmansid/dsh-flick/releases/latest), unzip it, and move
`DSH Flick.app` to `~/Applications`, or build and install it from source:

```bash
git clone https://github.com/rigelmansid/dsh-flick.git
cd dsh-flick
./scripts/build.sh              # -> dist/DSH Flick.app
./scripts/install.sh --launch   # copy to ~/Applications and open it
```

The app is **ad-hoc signed and not notarized**. A copy downloaded in a browser is blocked on first
launch: Control-click it and choose **Open**, or allow it under **System Settings → Privacy &
Security**. A copy you build yourself opens normally.

`install.sh` needs no `sudo` and writes only under your home folder. **Launch at login** in the
right-click menu adds `~/Library/LaunchAgents/com.rigelmansid.dshflick.plist`; turning it off removes it.

### Uninstall

- **Plugin (macOS and Windows):** remove it in the DSH **Plugins** panel.
- **Standalone app (macOS):** `./scripts/install.sh --uninstall` quits the app, removes the login
  item and deletes `~/Applications/DSH Flick.app`.

Neither touches DeepSeek Harness itself.

---

## Using it

### Quick panel (plugin mode)

| Action | What it does |
| --- | --- |
| Click the icon, or **⌥⌘D** (macOS) / **Ctrl+Alt+D** (Windows) | Show or hide the panel |
| **Open DeepSeek Harness** | Bring the main window forward, or launch it |
| **New session** | Start a session in the current or latest workspace and open it |
| Recent sessions | Jump to one of the five latest top-level sessions |
| Pending approval | **Reject**, **Allow once**, or **View details** to open that session |
| **Reconnect** | Rediscover DSH and refresh the panel |
| **Hide icon** | End the companion for this DSH run; it returns next time DSH starts |
| Right-click | Open, new session, recent sessions, reconnect, about, hide |

On Windows, the tray tooltip also shows the connection state and the pending count.

### Standalone app (macOS)

| Action | What it does |
| --- | --- |
| Click the icon / **⌥⌘D** | Show or hide the embedded DSH panel; click outside or press `Esc` to close |
| **New chat** (panel header, or `⌘N` in the right-click menu) | Clicks the new-chat entry in the web UI |
| Reload | Reload the embedded page |
| **Open DeepSeek Harness** | Activate or launch the desktop app |
| **Reconnect** | Rediscover the service and login state |
| **Launch at login** | Add or remove the login item |
| **Quit** (`⌘Q`) | Quit DSH Flick |

When DSH isn't running, the panel offers **Launch DeepSeek Harness** and waits up to about 45 seconds
for it to come up.

---

## Settings

| Setting | Default | Effect |
| --- | --- | --- |
| **Auto-open approval panel** (`autoOpenApprovals`) | on | Pop the panel up for a new request while DSH isn't visible. When off, only the red badge appears |

The setting is shared by both platforms.

---

## How it works

DSH Flick doesn't modify DeepSeek Harness or speak its own chat protocol. It finds the DSH desktop
app's local web service and reuses its login.

1. **Start with DSH.** The Host half (`plugin/index.js`) starts the native companion for the
   current platform — `resources/DSH Flick.app --managed --native-menu` on macOS,
   `resources/win-x64/DSHFlick.exe --managed --native-menu` on Windows — and holds a stdin pipe
   open. The companion exits when the pipe closes or the DSH host process disappears, so quitting
   DSH, disabling the plugin or a crash removes the icon.
2. **Find the service.** DSH serves its web UI on a random `127.0.0.1` port. The companion lists
   local listening ports (macOS: `lsof`, falling back to `netstat`; Windows:
   `GetActiveTcpListeners()`) and sends each one a cookie-less `GET /`. DSH answers
   `401 dsh web authentication required`, which identifies it.
3. **Sign a session cookie.** Since DSH `0.2.2-rc.3`, the browser-session signing key lives in
   `~/.dsh/.credentials.yaml` (on Windows: `%USERPROFILE%\.dsh\.credentials.yaml`). DSH Flick
   reads it **read-only** and signs a cookie bound to `127.0.0.1:<port>` in DSH's own format
   (HMAC-SHA256, 29 days, under the server's 30-day cap). Older DSH versions kept the cookie in
   Electron's Cookies SQLite; that path is still supported on macOS, also read-only.
4. **Check it.** A request with the cookie must return `200` and a page containing `__DSH_BOOT__`,
   so it never attaches to some other local service.
5. **Use it.** In plugin mode on both platforms, the native panel talks to the plugin over a
   loopback bridge and the plugin's page half runs the actions inside DSH. The standalone macOS
   app loads the page in a `WKWebView` with that cookie.

A fresh cookie is signed on every discovery, so expiry and DSH's port changing on restart are
handled without any setup.

<details>
<summary><b>Plugin bridge routes</b></summary>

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

The page half calls `ctx.uiWorkspace.startSession()` / `openSession(id)` and mirrors
`ctx.uiSession.sessionStatus.pendingInteraction`. It long-polls `/pending` (holding a request for
up to 20 s) so a menu bar or tray answer still reaches a hidden DSH window whose timers Chromium has
throttled. The listener is loopback-only, and requests are checked against the DSH browser
credential when the connection service is available.

The plugin starts `resources/DSH Flick.app --managed --native-menu` on macOS or
`resources/win-x64/DSHFlick.exe --managed --native-menu` on Windows with a stdin pipe held open.
The companion exits when the pipe closes or the DSH host process disappears.
</details>

---

## Privacy and safety

- **Loopback only.** DSH Flick talks to `127.0.0.1` and nothing else. No analytics, no other hosts.
- **Read-only login state.** `~/.dsh/.credentials.yaml` (Windows:
  `%USERPROFILE%\.dsh\.credentials.yaml`) and the legacy Cookies database are opened read-only.
  DSH Flick never writes, changes or deletes DSH's credentials.
- **No changes to DSH.** Nothing is injected or patched; removing DSH Flick leaves DSH as it was.
- **No secrets in output.** Logs and the macOS `--discover` mode print the port, cookie name and
  expiry, never a key or cookie value.
- **No extra permissions.** No Accessibility, Input Monitoring or Screen Recording. On macOS the
  app is `LSUIElement` and has no Dock icon; the Windows app has no taskbar window. Neither needs
  administrator privileges.

---

## FAQ

<details>
<summary><b>The icon doesn't appear in plugin mode</b></summary>

- Make sure the plugin is enabled in the **Plugins** panel (not Settings → Built-in plugins), then
  restart DSH once.
- macOS: if the standalone app is running, the plugin's copy steps aside. Quit the standalone app
  and restart DSH.
- Windows: the tray icon may be in the notification-area overflow — click the chevron near the
  clock to show hidden icons.
- If you used **Hide icon**, it returns the next time DSH starts.
</details>

<details>
<summary><b>Approvals don't show up</b></summary>

- Approvals need DSH `0.4.0-rc.1` or later in the `0.4.x` line.
- With auto-open off, a new request only adds the red badge; click the icon to see it.
- Each session shows one pending request at a time, as DSH does.
- Approvals mirror the open DSH page. If the page or window was closed, reopen that session.
</details>

<details>
<summary><b>Can I always allow a permission from the panel?</b></summary>

No. The panel offers **Allow once** and **Reject**. For anything else, use **View details** to
answer in the main window.
</details>

<details>
<summary><b>It says DSH isn't running, or no login was found</b></summary>

Open the DeepSeek Harness main window once (sign in if asked), then choose **Reconnect**. If the
desktop app is running but its web service isn't listening yet, wait a moment and reconnect.
</details>

<details>
<summary><b>The hotkey does nothing</b></summary>

Another app has taken the shortcut. Use **⌥⌘D** on macOS or **Ctrl+Alt+D** on Windows, or click the
menu bar / tray icon instead; quitting the app that holds the shortcut also helps. The hotkey isn't
configurable yet.
</details>

<details>
<summary><b>macOS says the app can't be opened</b></summary>

The app is ad-hoc signed and not notarized. Control-click it and choose **Open**, or allow it under
**System Settings → Privacy & Security**. If you trust the copy, `xattr -dr com.apple.quarantine "DSH Flick.app"`
also works. Building it yourself avoids the prompt.
</details>

<details>
<summary><b>Windows shows a SmartScreen warning or asks for .NET Framework</b></summary>

The Windows companion is an unsigned `DSHFlick.exe` built from this repository, so SmartScreen or
antivirus software may warn; build it yourself with `scripts/build-windows.ps1` if you prefer.
On older Windows 10 builds, install [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48);
current Windows 10 builds include it. There is no installer.
</details>

<details>
<summary><b>Does it work with the DSH CLI, a remote DSH, or Linux?</b></summary>

No. DSH Flick needs the DSH desktop app's local web service, so CLI-only or remote DSH isn't
supported. Linux has no companion app; Windows is x64 only.
</details>

---

## Known limitations

- **Desktop DSH only.** It relies on the Electron app's local web service; CLI-only or remote DSH
  isn't supported.
- **Tied to DSH internals.** Login state and the plugin bridge depend on how DSH stores its signing
  key and exposes `uiWorkspace` / `uiSession`. A large DSH change may need an update; if the bridge
  is unavailable, the panel falls back to open + status.
- **Approvals mirror the page.** Recent sessions come from `ctx.sessionQuery`; approvals mirror
  the open DSH page, one per session. If the DSH page is closed, approvals disappear.
- **Fixed hotkeys.** `⌥⌘D` on macOS and `Ctrl+Alt+D` on Windows can't be changed yet.
- **Signing and updates.** The macOS app is ad-hoc signed and not notarized; the Windows companion
  is unsigned. Neither has an installer or auto-update.
- **Windows** is plugin mode only and x64 only. Its WinForms UI has not yet been exercised on a
  physical Windows 10 machine; the core logic is covered by tests and the exe is cross-compiled.
- **Local plugin installs are linked.** Installing from a local folder links DSH to it; moving or
  deleting the folder breaks the plugin. Use the release `.tgz` to avoid that.

---

## Development

The macOS companion is plain Swift compiled with `swiftc`; the Windows companion is C# targeting
.NET Framework 4.8. macOS needs the Command Line Tools (`xcode-select --install`) — Xcode and
SwiftPM aren't used. Windows needs the .NET SDK 8 or newer.

```bash
# macOS companion -> dist/DSH Flick.app
./scripts/build.sh
./scripts/build.sh --debug
./scripts/build.sh --universal

# stage the macOS companion into the plugin package
./scripts/build-plugin.sh
./scripts/build-plugin.sh --universal

# Windows companion -> plugin/resources/win-x64/   (needs the .NET SDK)
./scripts/build-windows.sh                        # macOS / Linux / Git Bash
powershell -ExecutionPolicy Bypass -File .\scripts\build-windows.ps1   # Windows

# Windows core tests
dotnet run --project windows/tests/DSHFlick.Tests.csproj -c Release

./scripts/run-dev.sh              # debug macOS build and launch
./scripts/make-icons.sh           # regenerate macOS menu bar and app icons (needs Pillow)

# plugin package -> dist/dsh-flick-<version>.tgz   (needs Node.js / npm)
npm pack --pack-destination dist
```

<details>
<summary><b>Command-line diagnostics (macOS)</b></summary>

The macOS executable has diagnostic modes:

```bash
APP="./dist/DSH Flick.app/Contents/MacOS/DSHFlick"
"$APP" --discover                   # find the DSH port and sign a cookie (prints no secrets)
"$APP" --probe /tmp/dsh-probe.png   # load the web UI headless, dump a DOM summary and screenshot
"$APP" --bridge-check               # plugin bridge status
"$APP" --bridge-recent              # recent sessions as JSON
"$APP" --bridge-action new-session  # or: open-session <sessionId>
"$APP" --bridge-approvals           # pending approvals as JSON
"$APP" --bridge-answer <key> rejected <clientId>
```

The Windows executable accepts `--version` and `--managed`; its entry point is `windows/DSHFlick/Program.cs`.
</details>

<details>
<summary><b>Project layout</b></summary>

```text
Sources/DSHFlick/   macOS Swift app: menu bar UI, standalone WebView panel, native plugin
                    panel, bridge client, hotkey, managed lifecycle, diagnostics
windows/DSHFlick/   Windows C# WinForms tray app (.NET Framework 4.8, x64)
windows/tests/      Windows core tests: credential parsing, cookie, discovery, bridge
plugin/             DSH plugin: host half (index.js), page half (client.js), locales,
                    bundled companions in resources/
Resources/          macOS app and menu bar template icons
docs/, assets/      README art, plugin detail pages, 180px market icon
scripts/            builds, plugin packaging, install, icon generation
```
</details>

<details>
<summary><b>macOS Info.plist keys</b></summary>

| Key | Value |
| --- | --- |
| `CFBundleIdentifier` | `com.rigelmansid.dshflick` (also the login item label) |
| `CFBundleExecutable` | `DSHFlick` |
| `LSUIElement` | `true`, menu bar only |
| `LSMinimumSystemVersion` | `14.0` |
| `NSAppTransportSecurity.NSAllowsLocalNetworking` | `true`, to load `http://127.0.0.1` |
</details>

---

## Trademarks and thanks

DSH Flick is an unofficial personal tool with no connection to DeepSeek. The app and menu bar icons
are original (a blue rounded square with three white lines and a green status dot) and contain no
DeepSeek artwork. **DeepSeek and DeepSeek Harness are trademarks of DeepSeek.** Thanks to the DSH
team for the local web UI and plugin system that make this possible.

## License

[MIT](LICENSE)
