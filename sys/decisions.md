# 决策记录

做出决策时当场追加，编号递增，旧条目不改编号。推翻旧决策时在旧条目标题后加
“（已被 D-n 替代）”。格式与记录范围见 `~/agent-system/RULE.md` 第 2 节。
文中 §n 指 [project-notes.md](project-notes.md) 的章节。

<!-- 模板（复制后去掉行首 4 个空格）：
    ### D-1 标题（YYYY-MM-DD，用户决定 | agent 选择）

    - 背景：
    - 选项：A …… / B ……
    - 选择：
    - 理由：
    - 影响：
-->

### D-1 接入 agent-system，不设敏感词拦截（2026-11-27，用户决定）

- 背景：项目首次执行 `/adopt`，没有旧笔记；`/adopt` 第四节第 3 步询问是否建 `.git/privacy-patterns`。
- 选项：A 提供真实用户名、主机名等，写入 `privacy-patterns` / B 跳过
- 选择：B，不建 `privacy-patterns`。
- 理由：用户说不需要拦截。
- 影响：pre-commit 钩子已链接，但没有自定义拦截词；入库文件里仍按 RULE.md 第 6 节用占位符。想拦截时再输入 `/adopt` 补建。
