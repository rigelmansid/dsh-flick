<div align="center">

<img src="docs/images/icon.png" width="128" alt="DSH Flick 图标">

# DSH Flick

**不管在哪个窗口，轻点一下就批准 DeepSeek Harness 的权限请求 —— macOS 和 Windows 都可以。**

一个轻量的菜单栏 / 系统托盘小工具，配合 DeepSeek Harness（DSH）使用。DSH 窗口不在眼前时，它的权限请求会出现在 macOS 菜单栏或 Windows 系统托盘，点一下就能处理。同一个面板还能打开 DSH、新建会话，以及跳转最近会话。

[![macOS 14+](https://img.shields.io/badge/macOS-14%2B-black?logo=apple)](#安装)
[![Universal](https://img.shields.io/badge/Apple%20Silicon%20%2B%20Intel-universal-black)](#安装)
[![Windows 10/11 x64](https://img.shields.io/badge/Windows-10%2F11%20x64-0078D4?logo=windows&logoColor=white)](README.WINDOWS.md)
[![DSH plugin](https://img.shields.io/badge/DSH-%E2%89%A5%200.2.2--rc.5-1f6feb)](#安装)
[![Release](https://img.shields.io/github/v/release/rigelmansid/dsh-flick)](https://github.com/rigelmansid/dsh-flick/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue)](LICENSE)

[English](README.md) · **简体中文**

</div>

<p align="center">
  <img src="docs/preview.svg" width="560" alt="DSH Flick 面板示意：连接状态、打开与新建会话按钮、最近会话">
</p>

<p align="center"><sub>macOS 菜单栏里的面板示意。Windows 托盘面板提供同样的操作。</sub></p>

> 非官方个人项目，与 DeepSeek 官方无关。图标为原创，不包含 DeepSeek 官方图形资产；详见[商标与致谢](#商标与致谢)。

---

## 一个伴侣，两个平台

同一份 DSH 插件包同时包含两个原生伴侣：macOS 的 Swift 菜单栏应用，和 Windows 的 C# WinForms 系统托盘应用。它们共用 Host 插件、页面侧与回环桥。

| | **macOS** | **Windows 10 / 11** |
| --- | --- | --- |
| 伴侣 | 菜单栏应用（Swift） | 系统托盘应用（C# WinForms） |
| 构建 | Universal，Apple Silicon + Intel | x64 |
| 开关面板 | 点击图标或 **⌥⌘D** | 点击托盘图标或 **Ctrl+Alt+D** |
| 审批、最近会话、新建会话、打开 DSH | ✅ | ✅ |
| 待审批角标、自动弹出、自动收起、悬停暂停 | ✅ | ✅ |
| 右键菜单 | ✅ | ✅ |
| 独立版 | ✅ 可选（见下文「独立版（仅 macOS）」） | — |

每个伴侣都按所在平台的方式工作：macOS 版常驻菜单栏，用随浅色 / 深色菜单栏变化的模板图标；Windows 版常驻通知区域，托盘提示里显示连接状态和待审批数量。

> **Windows 状态。** Windows 伴侣是 0.3.0 新增的。它的核心逻辑已有自动测试，可执行文件也已交叉编译；但 WinForms 界面（托盘图标、面板、热键、窗口检测）尚未在 Windows 10 实机上验证。完整验证范围见 [Windows 10 使用说明](README.WINDOWS.md)。

---

## 为什么是 DSH Flick

- **在哪都能批。** DSH 窗口最小化了、在别的桌面（Space）、或者被全屏应用挡住，新的权限请求都会出现在菜单栏 / 托盘面板里，写明来自哪个会话、要什么权限。直接点「**拒绝**」或「**允许一次**」，或者点「**查看详情**」跳到那个会话。不用切窗口，agent 就能接着干活。
- **刻意做得很轻。** 只有一个原生小面板：打开 DSH、新建会话、最近 5 个会话、待审批。macOS 不显示 Dock 图标，Windows 不占任务栏窗口；没有第三方依赖，也不需要辅助功能权限。
- **跟 DSH 同进同退。** 插件模式下，DSH 打开时由插件拉起，DSH 退出时它也退出。不加登录项，不留后台进程。
- **只用本机。** 只访问 `127.0.0.1`，DSH 的登录态只读不写。

---

## 功能

### 审批

- 每条审批写明会话标题、请求的权限，并提供「**拒绝 / 允许一次 / 查看详情**」；面板里没有「始终允许」，其他选择请用「查看详情」
- 回传走的是 DSH 输入框用的同一个 `PendingApproval.answer()`，所以菜单栏或托盘面板和主窗口对「还有哪些待审批」的判断始终一致
- 多个会话同时等待时纵向堆叠，面板增高到上限后内部滚动
- 有待审批时图标上一直显示红色数量角标
- 插件设置「**审批自动弹出**」默认开启：DSH 不可见时，新请求会自动弹出面板。关掉后只保留角标
- 审批面板不会激活应用或抢走键盘焦点；有审批时它一直停留到你点击决定。点击后等待 1 秒，
  没有新的待审批就自动收起，有新的则继续保留。没有待审批时手动打开，也会在 1 秒后无新审批时自动收起；
  鼠标停在面板上时不收起，鼠标移开后若没有待审批就立即收起；有待审批时仍保持显示直到处理

### 会话

- **打开 DeepSeek Harness**：把主窗口带到前台，没开就启动它
- **新建会话**：在当前或最近的工作区新建会话并打开
- **最近会话**：最近 5 个顶层会话，点一下跳转

### 菜单栏与系统托盘

- **macOS**：原创单色模板图标，自动适配浅色 / 深色菜单栏，离线时变暗。全局热键 **⌥⌘D**：在任何应用里显示 / 收起面板，用 Carbon `RegisterEventHotKey` 实现，不需要辅助功能或输入监控权限
- **Windows**：托盘图标带待审批数量角标，提示里显示连接状态和待审批数量。全局热键 **Ctrl+Alt+D** 开关面板，用 Win32 `RegisterHotKey` 实现；面板在指针所在屏幕的右下角弹出
- **两者**：右键菜单里有打开、新建会话、最近会话、重新连接、关于、隐藏图标。「**隐藏图标**」只在本次 DSH 运行期间隐藏，下次 DSH 启动时恢复

---

## 安装

macOS 和 Windows 都通过 DSH 插件运行；macOS 另有可选的独立版，Windows 只有插件模式。

### 系统要求

- DeepSeek Harness 桌面版 `0.4.x`（最低 `0.4.0-rc.1`），并且至少登录过一次
- macOS 14 或更高版本（Universal：Apple Silicon + Intel），或 Windows 10 / 11 x64
- 仅 Windows：.NET Framework 4.8（当前 Windows 10 自带；更早的版本请先安装）
- 不需要管理员权限，也不需要辅助功能、输入监控或屏幕录制权限

### 作为 DSH 插件安装（macOS 和 Windows）

从 npm 安装：

```bash
dsh plugin --profile desktop add dsh-flick
```

从 GitHub 安装：

```bash
dsh plugin --profile desktop add "git+https://github.com/rigelmansid/dsh-flick.git"
```

也可以从 [Releases](https://github.com/rigelmansid/dsh-flick/releases/latest) 下载 `dsh-flick-<版本>.tgz`，作为本地包安装 —— 在 DSH 里用「**插件 → 添加插件**」，或者按路径安装：

```bash
dsh plugin --profile desktop add /path/to/dsh-flick-<版本>.tgz
```

然后：

1. 在 DSH 主窗口左侧栏打开「**插件**」页面，启用 **DSH Flick**。
2. 重启一次 DSH。
3. DSH 运行时，图标就会出现在菜单栏（macOS）或通知区域（Windows）。

> 启用、禁用和移除都在左侧栏的「**插件**」页面操作。「**设置 → 内置插件**」只是只读清单，能看到状态，但没有开关。

macOS 上，如果插件启动时独立版已经在运行，插件拉起的那份会立即退出（同一时间只运行一份）。改用插件模式前，先退出独立版。Windows 没有独立版。

从本地目录安装是链接安装：DSH 链接到该目录，移动或删除目录会让插件失效。用发行版 `.tgz` 或 npm 包可以避免。

### 独立版（仅 macOS）

独立版是单独的 460×660 面板，内嵌已登录的 DSH Web 界面。它没有原生审批卡片；审批请在嵌入的页面里处理。

从 [Releases](https://github.com/rigelmansid/dsh-flick/releases/latest) 下载 `DSHFlick-<版本>-macos-universal.zip`，
解压后把 `DSH Flick.app` 放进 `~/Applications`。也可以从源码构建并安装：

```bash
git clone https://github.com/rigelmansid/dsh-flick.git
cd dsh-flick
./scripts/build.sh              # -> dist/DSH Flick.app
./scripts/install.sh --launch   # 复制到 ~/Applications 并打开
```

应用是 **ad-hoc 签名，没有公证**。用浏览器下载的副本首次打开会被拦下：按住 Control 点按应用，选「**打开**」；
或者到「**系统设置 → 隐私与安全性**」里允许。自己构建的副本可以直接打开。

`install.sh` 不需要 `sudo`，只写入你的用户目录。右键菜单里的「**开机自启**」会添加
`~/Library/LaunchAgents/com.rigelmansid.dshflick.plist`，关掉时删除。

### 卸载

- **插件（macOS 和 Windows）**：在 DSH 的「插件」页面移除。
- **独立版（macOS）**：`./scripts/install.sh --uninstall` 会退出应用、移除开机自启项、删除 `~/Applications/DSH Flick.app`。

两者都不会碰 DeepSeek Harness 本身。

---

## 怎么用

### 快捷面板（插件模式）

| 操作 | 作用 |
| --- | --- |
| 点击图标，或 **⌥⌘D**（macOS）/ **Ctrl+Alt+D**（Windows） | 显示或收起面板 |
| 「**打开 DeepSeek Harness**」 | 把主窗口带到前台，没开就启动它 |
| 「**新建会话**」 | 在当前或最近的工作区新建会话并打开 |
| 最近会话 | 跳到最近 5 个顶层会话之一 |
| 待审批 | 「**拒绝**」「**允许一次**」，或「**查看详情**」打开该会话 |
| 「**重新连接**」 | 重新发现 DSH 并刷新面板 |
| 「**隐藏图标**」 | 结束本次 DSH 运行期间的伴侣进程；下次 DSH 启动时恢复 |
| 右键 | 打开、新建会话、最近会话、重新连接、关于、隐藏 |

Windows 上，托盘提示里还会显示连接状态和待审批数量。

### 独立版（macOS）

| 操作 | 作用 |
| --- | --- |
| 点击图标 / **⌥⌘D** | 显示或收起内嵌 DSH 面板；点面板外或按 `Esc` 收起 |
| 「**新建对话**」（面板头部，或右键菜单 `⌘N`） | 在 Web 界面里点击新建对话入口 |
| 重新加载 | 重新加载内嵌页面 |
| 「**打开 DeepSeek Harness**」 | 激活或启动桌面端 |
| 「**重新连接**」 | 重新发现服务和登录态 |
| 「**开机自启**」 | 添加或移除登录项 |
| 「**退出**」（`⌘Q`） | 退出 DSH Flick |

DSH 没在运行时，面板会提供「**启动 DeepSeek Harness**」按钮，并最多等待约 45 秒直到连上。

---

## 设置

| 设置 | 默认 | 效果 |
| --- | --- | --- |
| 「**审批自动弹出**」（`autoOpenApprovals`） | 开启 | DSH 不可见时，新审批自动弹出面板。关掉后只显示红色角标 |

两个平台共用这个设置。

---

## 工作原理

DSH Flick 不修改 DeepSeek Harness，也不实现自己的聊天协议。它找到 DSH 桌面端的本机 Web 服务，复用它的登录态。

1. **随 DSH 启动。** Host 侧（`plugin/index.js`）按当前平台启动原生伴侣 —— macOS 上是
   `resources/DSH Flick.app --managed --native-menu`，Windows 上是
   `resources/win-x64/DSHFlick.exe --managed --native-menu` —— 并保持一个 stdin 管道。管道关闭或 DSH
   宿主进程消失时，伴侣自动退出；所以 DSH 退出、插件被禁用或崩溃后，图标都会消失。
2. **找到服务。** DSH 在 `127.0.0.1` 的随机端口上提供 Web 界面。伴侣列出本机监听端口
   （macOS 用 `lsof`，必要时回退 `netstat`；Windows 用 `GetActiveTcpListeners()`），对每个端口发一次不带 cookie 的
   `GET /`。DSH 会回 `401 dsh web authentication required`，据此认出它。
3. **签发会话 cookie。** DSH `0.2.2-rc.3` 起，浏览器会话的签名密钥保存在 `~/.dsh/.credentials.yaml`
   （Windows 上是 `%USERPROFILE%\.dsh\.credentials.yaml`）。DSH Flick **只读**这个密钥，按 DSH 自己的格式签一个
   绑定 `127.0.0.1:<端口>` 的 cookie（HMAC-SHA256，29 天，低于服务端 30 天的上限）。更早的 DSH
   把 cookie 存在 Electron 的 Cookies SQLite 里，这条路径在 macOS 上仍然支持，同样只读。
4. **验证。** 带 cookie 的请求必须返回 `200`，且页面包含 `__DSH_BOOT__`，避免误连到别的本地服务。
5. **使用。** 两个平台的插件模式下，原生面板都通过本机回环桥和插件通信，由插件的页面侧在 DSH 里执行动作。
   macOS 独立版把 cookie 注入 `WKWebView` 后加载页面。

每次发现都会重新签一个 cookie，所以 cookie 过期、DSH 重启后换端口，都不需要任何设置。

<details>
<summary><b>插件桥接路由</b></summary>

| 路由 | 用途 |
| --- | --- |
| `GET /dsh-flick/api/ping` | 桥接健康检查与页面心跳 |
| `GET /dsh-flick/api/recent?limit=5` | 通过 `ctx.sessionQuery` 读取最近会话 |
| `POST /dsh-flick/api/action` | 排队 `new-session` / `open-session` |
| `GET /dsh-flick/api/pending` | 页面长轮询待执行的命令 |
| `POST /dsh-flick/api/ack` | 页面回报命令已执行 |
| `POST /dsh-flick/api/approvals/sync` | 页面同步当前待审批 |
| `GET /dsh-flick/api/approvals` | 待审批列表与自动弹出设置 |
| `POST /dsh-flick/api/approval-answer` | 为页面排队一次允许 / 拒绝 |

页面侧调用 `ctx.uiWorkspace.startSession()` / `openSession(id)`，并同步
`ctx.uiSession.sessionStatus.pendingInteraction`。它用长轮询（每个请求最多等待 20 秒）获取
`/pending`，这样即使 DSH 窗口已隐藏、Chromium 节流了定时器，菜单栏或托盘里提交的审批仍能送达。监听只在回环地址上；连接服务可用时，请求会用 DSH 的浏览器凭证校验。

插件在 macOS 上以 `resources/DSH Flick.app --managed --native-menu` 启动应用，在 Windows 上以
`resources/win-x64/DSHFlick.exe --managed --native-menu` 启动托盘程序，并保持一个 stdin 管道。管道关闭或 DSH 宿主进程消失时，伴侣自动退出。
</details>

---

## 隐私与安全

- **只走回环地址。** 只访问 `127.0.0.1`，没有统计，不连其他主机。
- **登录态只读。** `~/.dsh/.credentials.yaml`（Windows：`%USERPROFILE%\.dsh\.credentials.yaml`）和旧版的 Cookies 数据库都以只读方式打开，DSH Flick 从不写入、修改或删除 DSH 的凭证。
- **不改 DSH。** 不注入、不打补丁；移除 DSH Flick 后 DSH 和原来一样。
- **输出里没有密钥。** 日志和 macOS 的 `--discover` 只输出端口、cookie 名称和过期时间，从不输出密钥或 cookie 值。
- **不需要额外权限。** 不需要辅助功能、输入监控或屏幕录制权限。macOS 版是 `LSUIElement`，不显示 Dock 图标；Windows 版不占任务栏窗口。两者都不需要管理员权限。

---

## 常见问题

<details>
<summary><b>插件模式下没有出现图标</b></summary>

- 确认插件已在左侧栏「插件」页面启用（不是「设置 → 内置插件」），然后重启一次 DSH。
- macOS：独立版在运行时，插件拉起的那份会让出。退出独立版后重启 DSH。
- Windows：图标可能在通知区域的折叠区里，点击时钟旁的箭头显示隐藏的图标。
- 如果点过「隐藏图标」，下次 DSH 启动时会恢复。
</details>

<details>
<summary><b>面板里没出现审批</b></summary>

- 审批需要 DSH `0.4.x`（最低 `0.4.0-rc.1`）。
- 关闭了自动弹出时，新请求只会加红色角标，点图标才能看到。
- 和 DSH 一样，每个会话同时只显示一条待审批。
- 审批状态来自打开的 DSH 页面；如果页面或窗口被关闭，重新打开该会话。
</details>

<details>
<summary><b>能在面板里选「始终允许」吗？</b></summary>

不能。面板只提供「允许一次」和「拒绝」。其他选择请点「查看详情」到主窗口处理。
</details>

<details>
<summary><b>提示 DSH 未运行，或找不到登录态</b></summary>

打开一次 DeepSeek Harness 主窗口（需要的话重新登录），然后点「重新连接」。如果桌面端在运行但 Web 服务还没开始监听，稍等片刻再重新连接。
</details>

<details>
<summary><b>热键没反应</b></summary>

这个组合键被别的应用占用了。改用点击菜单栏 / 托盘图标，或者退出占用它的应用。macOS 用 **⌥⌘D**，Windows 用 **Ctrl+Alt+D**；热键目前还不能自定义。
</details>

<details>
<summary><b>macOS 提示无法打开应用</b></summary>

应用是 ad-hoc 签名、没有公证。按住 Control 点按选「打开」，或在「系统设置 → 隐私与安全性」里允许。
确认来源可信的话，也可以运行 `xattr -dr com.apple.quarantine "DSH Flick.app"`。自己构建则不会遇到这个提示。
</details>

<details>
<summary><b>Windows 提示 SmartScreen 警告，或要求安装 .NET Framework</b></summary>

Windows 伴侣是本仓库构建的、没有数字签名的 `DSHFlick.exe`，SmartScreen 或杀毒软件可能给出警告；介意的话可以用 `scripts/build-windows.ps1` 自行构建。
更早的 Windows 10 版本需要安装 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48)，当前 Windows 10 自带。没有安装程序。
</details>

<details>
<summary><b>支持 DSH CLI、远程 DSH 或 Linux 吗？</b></summary>

不支持。DSH Flick 依赖 DSH 桌面端的本机 Web 服务，纯 CLI 或远程 DSH 不支持。Linux 没有伴侣程序；Windows 仅支持 x64。
</details>

---

## 已知限制

- **只支持桌面版 DSH。** 依赖 Electron 桌面端的本机 Web 服务，纯 CLI 或远程部署的 DSH 不支持。
- **依赖 DSH 的内部实现。** 登录态和插件桥接依赖 DSH 保存签名密钥的方式，以及 `uiWorkspace` / `uiSession` 接口。
  DSH 大改后可能需要跟着更新；桥接不可用时，面板退化为「打开 + 状态」。
- **审批镜像页面。** 最近会话来自 `ctx.sessionQuery`；审批镜像打开的 DSH 页面，每个会话一条。DSH 页面关闭时审批会消失。
- **热键固定。** macOS 用 `⌥⌘D`，Windows 用 `Ctrl+Alt+D`，目前都不能改。
- **签名与更新。** macOS 应用是 ad-hoc 签名、没有公证；Windows 伴侣没有数字签名。两者都没有安装程序和自动更新。
- **Windows** 只有插件模式，且仅支持 x64。它的 WinForms 界面尚未在 Windows 10 实机上验证；核心逻辑有测试覆盖，可执行文件已交叉编译。
- **本地目录安装是链接。** 从本地目录安装插件时，DSH 链接到该目录，移动或删除目录会让插件失效。用发行版 `.tgz` 可以避免。

---

## 开发

macOS 伴侣是用 `swiftc` 编译的纯 Swift；Windows 伴侣是面向 .NET Framework 4.8 的 C#。
macOS 有 Command Line Tools 就够了（`xcode-select --install`），不用 Xcode，也不用 SwiftPM。
Windows 需要 .NET SDK 8 或更新版本。

```bash
# macOS 伴侣 -> dist/DSH Flick.app
./scripts/build.sh
./scripts/build.sh --debug
./scripts/build.sh --universal

# 把 macOS 伴侣放进插件包
./scripts/build-plugin.sh
./scripts/build-plugin.sh --universal

# Windows 伴侣 -> plugin/resources/win-x64/   （需要 .NET SDK）
./scripts/build-windows.sh                        # macOS / Linux / Git Bash
powershell -ExecutionPolicy Bypass -File .\scripts\build-windows.ps1   # Windows

# Windows 核心测试
dotnet run --project windows/tests/DSHFlick.Tests.csproj -c Release

./scripts/run-dev.sh              # 调试构建并启动 macOS 版
./scripts/make-icons.sh           # 重新生成 macOS 菜单栏和应用图标（需要 Pillow）

# 插件发行包 -> dist/dsh-flick-<版本>.tgz   （需要 Node.js / npm）
npm pack --pack-destination dist
```

<details>
<summary><b>命令行诊断（macOS）</b></summary>

macOS 可执行文件内置了诊断模式：

```bash
APP="./dist/DSH Flick.app/Contents/MacOS/DSHFlick"
"$APP" --discover                   # 找到 DSH 端口并签发 cookie（不输出密钥）
"$APP" --probe /tmp/dsh-probe.png   # 无头加载 Web 界面，导出 DOM 摘要并截图
"$APP" --bridge-check               # 插件桥接状态
"$APP" --bridge-recent              # 最近会话（JSON）
"$APP" --bridge-action new-session  # 或：open-session <sessionId>
"$APP" --bridge-approvals           # 待审批（JSON）
"$APP" --bridge-answer <key> rejected <clientId>
```

Windows 可执行文件接受 `--version` 和 `--managed`；入口在 `windows/DSHFlick/Program.cs`。
</details>

<details>
<summary><b>目录结构</b></summary>

```text
Sources/DSHFlick/   macOS Swift 应用：菜单栏界面、独立版 WebView 面板、插件模式原生面板、
                    桥接客户端、热键、托管生命周期、诊断
windows/DSHFlick/   Windows C# WinForms 托盘应用（.NET Framework 4.8，x64）
windows/tests/      Windows 核心测试：凭据解析、cookie、发现、桥接
plugin/             DSH 插件：宿主侧（index.js）、页面侧（client.js）、多语言、resources/ 里的伴侣
Resources/          macOS 应用和菜单栏模板图标
docs/, assets/      README 配图、插件详情页、180px 市场图标
scripts/            构建、插件打包、安装、图标生成
```
</details>

<details>
<summary><b>macOS Info.plist 关键字段</b></summary>

| Key | 值 |
| --- | --- |
| `CFBundleIdentifier` | `com.rigelmansid.dshflick`（也是开机自启的 Label） |
| `CFBundleExecutable` | `DSHFlick` |
| `LSUIElement` | `true`，只在菜单栏显示 |
| `LSMinimumSystemVersion` | `14.0` |
| `NSAppTransportSecurity.NSAllowsLocalNetworking` | `true`，用于加载 `http://127.0.0.1` |
</details>

---

## 商标与致谢

DSH Flick 是非官方的个人工具，与 DeepSeek 官方没有任何关联。应用图标和菜单栏图标均为原创（蓝色圆角方块、三条白色横线、绿色状态点），
不包含 DeepSeek 官方图形资产。**DeepSeek 与 DeepSeek Harness 是 DeepSeek 的商标。**
感谢 DSH 团队提供的本机 Web 界面和插件体系，让这个工具成为可能。

## 许可

[MIT](LICENSE)
