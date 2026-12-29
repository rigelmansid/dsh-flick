# DSH Flick on Windows 10

> [English summary](#english-summary) · [返回中文说明](README.zh-CN.md)

DSH Flick 支持 **Windows 10 / 11 x64**。同一份 DSH 插件包同时包含 macOS 菜单栏版和
Windows 系统托盘版，功能一致：不用切回 DSH 窗口，就能查看并回答权限审批，也能打开主窗口、
新建会话和跳转最近会话。

两个平台的完整说明见 [README.zh-CN.md](README.zh-CN.md)（中文）和 [README.md](README.md)
（English）。这份文档是 Windows 的详细说明和验证记录。

## Windows 上的样子

- **系统托盘图标**：随 DeepSeek Harness 启动，DSH 退出或插件被禁用时一起退出。
  有待审批时显示红色数量角标；鼠标悬停可看到连接状态和待审批数量。
- **左键单击图标**（或按 **Ctrl+Alt+D**）：在屏幕右下角弹出原生小面板。
- **右键单击图标**：打开菜单，可打开 DeepSeek Harness、新建会话、选择最近会话、
  重新连接、查看关于、隐藏图标。
- **面板**：打开主窗口、新建会话、最近 5 个顶层会话、待审批卡片，以及连接状态。
  - 每条审批显示会话标题、工具名、请求理由，以及「**拒绝** / **允许一次** / **查看详情**」。
  - 多条审批纵向排列，超过面板高度后鼠标滚轮滚动。
  - 答完最后一条审批后，1 秒没有新审批就自动收起；鼠标停在面板上时不收起，移开后若没有待审批就立即收起。
  - 没有待审批时手动打开，也会在 1 秒后收起（鼠标停在上面则保持显示）；有待审批时保持显示直到处理。
- **审批自动弹出**：默认开启。当 DSH 主窗口不可见（被隐藏、最小化等）时，新来的权限审批会
  自动弹出面板；如果 DSH 主窗口可见，就只更新角标。可在插件设置里关闭。
- **隐藏图标**：只对本次 DSH 运行有效；下次启动 DSH 时图标会回来。
- **不需要管理员权限**，不读取屏幕、不监听键盘；全局热键使用 Win32 `RegisterHotKey`。

## 系统要求

- Windows 10 或 Windows 11，x64
- .NET Framework 4.8（Windows 10 1903 及更新版本自带；更早的 Windows 10 请先安装
  [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48)）
- DeepSeek Harness 桌面版 `0.4.x`（最低 `0.4.0-rc.1`）；已识别的凭据格式来自 DSH
  `0.2.2-rc.3+`
- 已安装并登录过一次 DSH 桌面版

插件包里的 Windows 组件是一个原生 WinForms 可执行文件（`DSHFlick.exe`），不需要另外下载
运行库；它本来就在 .NET Framework 4.8 上运行，而当前 Windows 10 自带该版本。

## 安装

把 `dist/dsh-flick-0.4.1.tgz` 复制到 Windows 上，然后任选一种方式：

1. 在 DSH 主窗口左侧栏打开「**插件**」→ 添加插件 → 选择这个 `.tgz` 包；
2. 或者在带有 `dsh` 命令的终端里运行：

   ```powershell
   dsh plugin --profile desktop add "C:\path\to\dsh-flick-0.4.1.tgz"
   ```

安装后，在 DSH 的「**插件**」页面启用 **DSH Flick**，再重启一次 DSH。Windows 通知区域
就会出现图标。以后从 Plugins 面板禁用或移除插件即可，DSH 本身不受影响。

> 也可安装仓库根目录的本地目录（`dsh plugin --profile desktop add <目录>`），但这种安装是链接，
> 移动目录会让插件失效。对外分发请使用 `.tgz`。

Windows 可能对未签名的可执行文件给出 SmartScreen 提示。构建产物来自本仓库源码；可以在
[scripts/build-windows.ps1](scripts/build-windows.ps1) 自行构建。

## 使用

| 操作 | 效果 |
| --- | --- |
| 左键单击托盘图标 / **Ctrl+Alt+D** | 显示或隐藏面板 |
| **打开 DeepSeek Harness** | 把 DSH 主窗口带到前台 |
| **新建会话** | 在 DSH 当前或最近的 workspace 新建会话 |
| 最近会话 | 跳转最近 5 个顶层会话 |
| 审批卡片 **拒绝 / 允许一次** | 直接回答该审批（等价于 DSH 输入框里的操作） |
| **查看详情** | 打开该审批所在的会话 |
| **重新连接** | 重新发现 DSH 本地服务并刷新 |
| 右键菜单 → **隐藏图标** | 结束本次运行的托盘进程；下次启动 DSH 时恢复 |

自动弹出由插件设置 `autoOpenApprovals`（设置页显示为「审批自动弹出」）控制，和 macOS 版共用。

## 限制

- Windows 上只有**插件模式**，没有 macOS 版那种独立 Web 面板应用。
- 只提供 **允许一次** 和 **拒绝**；别的审批选项请点「查看详情」回到 DSH 主窗口处理。
- 最近的审批状态来自 DSH 页面；DSH 页面关闭时审批列表可能为空。
- 最近会话依赖 DSH 的 `ctx.sessionQuery` 服务。
- 全局热键固定为 **Ctrl+Alt+D**，暂不可配置；若无法注册，可改用托盘图标。
- 与 macOS 版一样，它依赖 DSH 当前版本的本地路由和客户端服务；DSH 升级后可能需要更新插件。
- 插件包没有数字签名，也没有自动更新。

## 工作原理

Windows 与 macOS 共用同一套 Host（`plugin/index.js`）和页面半部（`plugin/client.js`），区别只在
托盘进程：

1. Host 发现当前平台是 `win32` 后，启动 `plugin/resources/win-x64/DSHFlick.exe --managed --native-menu`，
   保持 stdin 管道打开，并传入父进程 PID、DSH 语言设置以及可用的 `webServer.getOrigin()` 提示。
2. 托盘程序以只读方式读取 DSH 的 `$DSH_HOME\.credentials.yaml`（默认为 `%USERPROFILE%\.dsh\.credentials.yaml`），
   取出 `client-connection/browser-session` 的签名密钥；用 `GetActiveTcpListeners()` 找本地监听端口，
   根据 `401 dsh web authentication required` / DSH 引导页标记识别 DSH，再用 HMAC-SHA256 签出绑定了
   `127.0.0.1:<port>` 的 v1 Cookie，并通过 `GET /` 的 `__DSH_BOOT__` 标记验证。
3. 面板通过 DSH 插件的 `GET/POST /dsh-flick/api/*` 环回桥读取最近会话和审批，提交动作；页面半部
   通过 `PendingApproval.answer()` 提交决定。
4. 关闭 DSH、禁用插件或父进程退出时，stdin 管道关闭/父进程监控触发退出，通知区域图标随进程消失。

它只连接 `127.0.0.1`，不发送任何遥测，也不修改 DSH 的登录文件。凭据和 Cookie 不会写入日志。

核心实现位于：

```text
windows/DSHFlick/
  Program.cs             入口、单实例、入口诊断
  TrayAppContext.cs      状态机、轮询、自动弹出、自动收起、热键、生命周期
  PanelForm.cs           不抢焦点的顶层弹出窗口
  PanelCanvas.cs         自绘面板（GDI+ / TextRenderer）
  FlickLayout.cs         面板几何
  FlickTheme.cs          字体、浅色/深色配色
  TrayIcons.cs           托盘图标与数量角标
  DshDesktop.cs          Windows 窗口检测、用 dsh://open 唤起 DSH
  Win32.cs               RegisterHotKey / EnumWindows 等 P/Invoke
  Core/                  Cookie 签名、端口发现、JSON、bridge 客户端
```

## 从源码构建

需要 [.NET SDK](https://dotnet.microsoft.com/download) 8 或更新版本。在 Windows 上：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-windows.ps1
```

在 macOS / Linux / Git Bash 上：

```bash
./scripts/build-windows.sh
```

构建目标为 `net48` / `x64`，产物会复制到 `plugin/resources/win-x64/`。
测试 Windows 核心逻辑（凭据解析、Cookie、发现、bridge）需要 .NET SDK 8+：

```bash
dotnet run --project windows/tests/DSHFlick.Tests.csproj -c Release
```

打包插件（需要 Node.js / npm）：

```bash
npm pack --pack-destination dist
```

## 验证范围

- Windows 核心逻辑已通过自动测试：`windows/tests` 使用一个本地假 DSH 服务端验证了密钥读取、
  v1 Cookie 签名、端口发现与鉴权，以及 ping / recent / approvals / action / approval-answer 全部 bridge 方法。
- `windows/DSHFlick` 已在本机（macOS）交叉编译为 `PE32+ (GUI) x86-64` 的 `DSHFlick.exe`。
- 另外在本机对运行中的 DSH `0.3.0-rc.5` 做了 live 烟测：成功发现 `127.0.0.1:49194`，并 ping 通当时
  已安装的 DSH Flick 0.2.4 bridge（`clientReady=true`）；`plugin/index.js` 也用真实的
  `@deepseek-ai/schemastery` 加载并完成了一次带桩 `apply`。
- 当前环境没有 Windows 10 实机或虚拟机，因此**托盘图标、原生面板绘制、全局热键、win32 窗口检测、
  以及 .NET Framework 4.8 下的实际启动过程尚未实机验证**。首次在 Windows 上使用时如遇问题，
  可查看 DSH 日志中以 `[dsh-flick]` 开头的行，并带上现象反馈。

## English summary

DSH Flick 0.4.1 supports DSH desktop `0.4.0-rc.1` and later in the `0.4.x` line, and includes the
native **Windows 10 / 11 x64 system tray companion** introduced in 0.3.0. Requirements: Windows x64,
.NET Framework 4.8 (built into current Windows 10), and DSH desktop `0.4.x`. Install
`dist/dsh-flick-0.4.1.tgz` through the DSH Plugins page or
`dsh plugin --profile desktop add "C:\path\to\dsh-flick-0.4.1.tgz"`, enable **DSH Flick**, and restart DSH.

- Left-click the tray icon or press **Ctrl+Alt+D** to toggle the non-activating quick panel.
- The panel has Open DeepSeek Harness, New session, the five most recent sessions, and
  Reject / Allow once / View details for pending approvals. It mirrors the same host/client bridge as macOS.
- A new approval auto-opens the panel only while no DSH window is visible on screen. Auto-dismiss is
  one second with pointer-hover pause; moving the pointer off an idle panel closes it immediately,
  while pending approvals keep it visible.
- Right-click gives Open, New session, Recent sessions, Reconnect, About, Hide icon.
- The app is managed by the DSH plugin: it starts with DSH and exits on stdin close / parent exit.
- It is loopback-only and reads the DSH browser-session signing secret read-only.
- Build with `dotnet build windows/DSHFlick/DSHFlick.csproj -c Release` (then copy the exe and config into
  `plugin/resources/win-x64/`), or run `scripts/build-windows.ps1`. Core tests live in `windows/tests`.
- Verification: the Windows core logic and cross-compilation were tested, plus a live loopback discovery/
  bridge ping against DSH 0.3.0-rc.5 on macOS; the WinForms UI has not yet been exercised on a physical
  Windows 10 machine in this environment.
