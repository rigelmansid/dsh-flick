# P022_dsh-flick 项目记录

决策见 [decisions.md](decisions.md)（D-n），踩过的坑见 [pitfalls.md](pitfalls.md)（坑 n）。

## Handoff

Updated: 2026-11-27 12:40
- Task: 无，上一个工作单元：接入 agent-system 并填写项目概况
- Stopped at: `sys/` 三个文件、`private-notes.md`、`temp/`、pre-commit 钩子都已建好；项目概况已填；未提交
- Decisions: D-1
- Waiting on user: 下一项任务；是否提交这次接入的改动（`.gitignore`、`sys/`）
- Next: 1. 按用户指示开始新任务
- Don't repeat: 不再问敏感词（用户已决定跳过，D-1）；`/simplify` 已查过，最近一次提交 `f4e2079` 无可简化代码；`verify/` 是早期 DSH Bar 的历史报告，不当作现状

## 项目概况

信息来自本地仓库和 README（2026-11-27 读取），GitHub 仓库 `rigelmansid/dsh-flick`，最新 Release 为 0.2.0（2026-11-22）。

**是什么**：DSH Flick，DeepSeek Harness（DSH）的 macOS 菜单栏伴侣，也是一个 DSH 插件。
DSH 窗口不在眼前时，权限请求出现在菜单栏面板里，一键 **Reject / Allow once / View details**；
另有打开 DSH、新建会话、最近 5 个会话。MIT 许可，非官方个人项目，与 DeepSeek 无隶属关系，图标为原创。

**给谁用**：在 macOS 14+ 上用 DSH 桌面版（审批功能需 DSH `0.2.2-rc.5` 及以上，插件声明 `>=0.2.2-rc.5 <0.3.0-0`）的人。

**两种运行方式**
- 插件模式（推荐）：随 DSH 启动、随 DSH 退出，原生小面板，支持审批。插件部分在 `plugin/`（`index.js`、`client.js`），
  经 `127.0.0.1` 回环桥与原生面板通信。
- 独立应用：460×660 面板内嵌已登录的 DSH Web UI，无审批功能。

**结构**
- `Sources/DSHFlick/`：Swift 原生菜单栏应用（`App`、`Core`、`main.swift`）
- `plugin/`：DSH 插件（含 locale、resources、详情页 `docs`）
- `scripts/`：`build.sh`、`build-plugin.sh`、`install.sh`、`run-dev.sh`、图标脚本
- `Resources/`：应用图标和菜单栏图标；`assets/`：插件市场用 180px 图标
- `docs/`：README 配图、插件详情页 `DETAIL.en.md` / `DETAIL.zh.md`
- `verify/`：早期（DSH Bar 时期）的验收报告和截图，属历史记录
- 根目录 `README.md` / `README.zh-CN.md` 是给使用者看的，不动

**工作方式**：DSH 本机服务端口随机，通过 `lsof` 找到后用只读的登录状态签 cookie 访问，不改 DSH、不写其凭据；
只连 `127.0.0.1`，无分析、无额外权限。独立应用是 ad-hoc 签名、未公证。

**不做**：不修改或打补丁 DeepSeek Harness；不提供“始终允许”，菜单栏只有 Allow once 和 Reject；
不用 Dock 图标，不要求辅助功能、输入监控、屏幕录制权限；不引入第三方依赖。

## 待办

- 暂无
