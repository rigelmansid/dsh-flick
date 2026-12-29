**不管在哪个窗口，轻点一下就批准 DeepSeek Harness 的权限请求 —— macOS 和 Windows 都可以。**

DSH Flick 是 DeepSeek Harness（DSH）的菜单栏 / 系统托盘伴侣。DSH 窗口不在眼前时，权限请求会出现在 macOS 菜单栏或 Windows 系统托盘，点一下就能处理。同一个面板还能打开 DSH、新建会话，以及跳转最近会话。

![DSH Flick 原生小面板与最近会话](preview.svg)

## 平台

| | macOS | Windows 10 / 11 |
| --- | --- | --- |
| 伴侣 | 菜单栏应用（Swift） | 系统托盘应用（C# WinForms） |
| 构建 | Universal，Apple Silicon + Intel | x64 |
| 开关面板 | 点击图标或 **⌥⌘D** | 点击托盘图标或 **Ctrl+Alt+D** |
| 独立版 | 可选（仅 macOS） | — |

两个伴侣共用同一个 Host 插件、页面侧与回环桥。

## 功能

- **审批** —— 待审批卡片提供「拒绝 / 允许一次 / 查看详情」，图标带红色数量角标；DSH 不可见时自动弹出（默认开启），答完 1 秒后自动收起，鼠标悬停时暂停计时，没有待审批时鼠标移开即收起
- **会话** —— 打开 DeepSeek Harness、新建会话、跳转最近 5 个顶层会话
- **快捷面板** —— 不激活 DSH，不抢键盘焦点；右键菜单；「隐藏图标」只对本次 DSH 运行有效
- **隐私** —— 只走回环地址，DSH 登录态只读，不需要额外权限，没有遥测

## 系统要求

- DeepSeek Harness 桌面版 `0.4.x`（最低 `0.4.0-rc.1`），并且至少登录过一次
- macOS 14 或更高版本，或 Windows 10 / 11 x64（Windows 需要 .NET Framework 4.8）
- 不需要管理员权限，也不需要辅助功能、输入监控或屏幕录制权限

## 安装

```bash
dsh plugin --profile desktop add dsh-flick
```

然后在 DSH 主窗口左侧栏的「**插件**」页面启用 **DSH Flick**，并重启一次 DSH。
也可以安装下载的 `dsh-flick-<版本>.tgz`（插件 → 添加插件），或从 GitHub 仓库安装。

完整说明：<https://github.com/rigelmansid/dsh-flick/blob/main/README.zh-CN.md> ·
[Windows 10 使用说明](https://github.com/rigelmansid/dsh-flick/blob/main/README.WINDOWS.md)
