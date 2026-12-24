using System;
using System.Globalization;

namespace DSHFlick
{
    /// <summary>Small hand-written English / Simplified Chinese strings for the tray UI.</summary>
    public static class NativeText
    {
        public static readonly bool IsChinese = DetectChinese();

        private static bool DetectChinese()
        {
            var overrideLanguage = Environment.GetEnvironmentVariable("DSH_FLICK_LANGUAGE");
            if (!string.IsNullOrWhiteSpace(overrideLanguage))
            {
                return overrideLanguage.Trim().StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            }
            try
            {
                var name = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                if (string.Equals(name, "zh", StringComparison.OrdinalIgnoreCase)) return true;
                return CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static string T(string chinese, string english)
        {
            return IsChinese ? chinese : english;
        }

        public static string Connecting { get { return T("连接中", "Connecting"); } }
        public static string Connected { get { return T("已连接", "Connected"); } }
        public static string Offline { get { return T("未连接", "Offline"); } }
        public static string Discovering { get { return T("正在发现本地服务…", "Discovering local service…"); } }
        public static string OpenApp { get { return T("打开 DeepSeek Harness", "Open DeepSeek Harness"); } }
        public static string NewSession { get { return T("新建会话", "New session"); } }
        public static string RecentSessions { get { return T("最近会话", "Recent sessions"); } }
        public static string NoRecentSessions { get { return T("暂无最近会话", "No recent sessions"); } }
        public static string PendingApprovals { get { return T("待审批", "Approvals"); } }
        public static string AllowOnce { get { return T("允许一次", "Allow once"); } }
        public static string Reject { get { return T("拒绝", "Reject"); } }
        public static string ViewDetails { get { return T("查看详情", "View details"); } }
        public static string SubagentTag { get { return T("子代理", "Subagent"); } }
        public static string ApprovalToolFallback { get { return T("工具", "Tool"); } }
        public static string ApprovalSubmitFailed { get { return T("审批提交失败", "Could not submit approval"); } }
        public static string ApprovalStale
        {
            get { return T("这条审批已经结束，列表已刷新。", "This approval is no longer pending. The list has been refreshed."); }
        }
        public static string ApprovalAllowing { get { return T("正在允许…", "Allowing…"); } }
        public static string ApprovalRejecting { get { return T("正在拒绝…", "Rejecting…"); } }
        public static string ApprovalAllowed
        {
            get { return T("已允许一次，DeepSeek Harness 会继续运行。", "Allowed once. DeepSeek Harness can continue."); }
        }
        public static string ApprovalRejected
        {
            get { return T("已拒绝，DeepSeek Harness 已收到。", "Rejected. DeepSeek Harness has been informed."); }
        }
        public static string ApprovalUnconfirmed
        {
            get { return T("没有收到 DSH 的确认，正在重新读取审批状态…", "DSH did not confirm in time. Reloading the approval state…"); }
        }
        public static string ApprovalFallback(string tool)
        {
            var name = (tool ?? "").Trim();
            if (name.Length == 0) return T("有工具请求权限", "A tool requests permission");
            return T("工具“" + name + "”请求权限", "Tool “" + name + "” requests permission");
        }
        public static string ApprovalFrom(string session) { return T("来自：" + session, "From: " + session); }
        public static string PendingApprovalsTooltip(int count)
        {
            return T("· " + count + " 个待审批", "· " + count + " pending approval" + (count == 1 ? "" : "s"));
        }
        public static string RefreshHelp { get { return T("刷新连接和最近会话", "Refresh connection and recent sessions"); } }
        public static string Refresh { get { return T("刷新", "Refresh"); } }
        public static string Reconnect { get { return T("重新连接", "Reconnect"); } }
        public static string About { get { return T("关于", "About"); } }
        public static string HideIcon { get { return T("隐藏图标", "Hide icon"); } }
        public static string Quit { get { return T("退出", "Quit"); } }
        public static string UntitledSession { get { return T("未命名会话", "Untitled session"); } }
        public static string RecentSession { get { return T("最近会话", "Recent session"); } }
        public static string WaitingForConnection { get { return T("等待连接 DeepSeek Harness…", "Waiting for DeepSeek Harness…"); } }
        public static string BridgeUnavailableHint
        {
            get
            {
                return T(
                    "DSH 插件桥接未连接；最近会话和新会话暂不可用，可直接在 DSH 主窗口中操作。",
                    "The DSH plugin bridge is not connected. Recent sessions and new sessions are unavailable; use the DSH window instead.");
            }
        }
        public static string BridgeNotReadyTitle { get { return T("DSH 插件桥接尚未连接", "DSH plugin bridge is not ready"); } }
        public static string BridgeNotReadyBody
        {
            get
            {
                return T(
                    "托盘图标已经连上了 DeepSeek Harness，但插件页面桥接还没有就绪。请稍等片刻后重试，或直接打开 DSH 主窗口操作。",
                    "The tray icon is connected to DeepSeek Harness, but the plugin page bridge is not ready yet. Try again in a moment, or use the DSH window.");
            }
        }
        public static string ActionFailedTitle { get { return T("操作失败", "Action failed"); } }
        public static string Ok { get { return T("好", "OK"); } }
        public static string Loading { get { return T("加载中…", "Loading…"); } }
        public static string LoadingRecent { get { return T("正在读取最近会话…", "Loading recent sessions…"); } }
        public static string MenuAbout { get { return T("关于 DSH Flick", "About DSH Flick"); } }
        public static string MenuHideIcon { get { return T("隐藏图标", "Hide icon"); } }
        public static string MenuQuit { get { return T("退出 DSH Flick", "Quit DSH Flick"); } }
        public static string MenuNewSession { get { return T("新建会话", "New session"); } }
        public static string MenuOpenDesktop { get { return T("打开 DeepSeek Harness 主窗口", "Open DeepSeek Harness"); } }
        public static string MenuRecentSessions { get { return T("最近会话", "Recent sessions"); } }
        public static string MenuNoRecentSessions { get { return T("暂无最近会话", "No recent sessions"); } }
        public static string ModePlugin { get { return T("由 DSH 插件托管", "Managed by the DSH plugin"); } }
        public static string ModeStandalone { get { return T("独立运行", "Standalone"); } }
        public static string BridgeConnected { get { return T("已连接", "Connected"); } }
        public static string BridgeDisconnected { get { return T("未连接", "Not connected"); } }

        public static string TooltipConnecting { get { return T("DeepSeek Harness · 正在连接", "DeepSeek Harness · connecting"); } }
        public static string TooltipConnected(int port)
        {
            return T("DeepSeek Harness · 已连接（端口 " + port + "）", "DeepSeek Harness · connected (port " + port + ")");
        }
        public static string TooltipOffline(string reason)
        {
            return T("DeepSeek Harness · " + reason, "DeepSeek Harness · " + reason);
        }

        public static string AboutBody(bool managed, string statusLabel, string statusDetail, bool bridgeReady)
        {
            var mode = managed ? ModePlugin : ModeStandalone;
            var bridge = bridgeReady ? BridgeConnected : BridgeDisconnected;
            if (IsChinese)
            {
                return "DeepSeek Harness 的 Windows 托盘快捷入口。\n\n"
                    + "模式：" + mode + "\n"
                    + "状态：" + statusLabel + " · " + statusDetail + "\n"
                    + "桥接：" + bridge + "\n\n"
                    + "快捷键：Ctrl+Alt+D 显示 / 隐藏面板\n"
                    + "插件模式下，退出 DeepSeek Harness 会同时结束本图标。";
            }
            return "A Windows system tray shortcut for DeepSeek Harness.\n\n"
                + "Mode: " + mode + "\n"
                + "Status: " + statusLabel + " · " + statusDetail + "\n"
                + "Bridge: " + bridge + "\n\n"
                + "Shortcut: Ctrl+Alt+D toggles the panel.\n"
                + "In plugin mode, quitting DeepSeek Harness also removes this icon.";
        }

        public static string DiscoveryErrorText(DiscoveryException error)
        {
            if (error == null) return T("连接失败", "Connection failed");
            switch (error.Code)
            {
                case "desktop-not-running":
                    return T("DeepSeek Harness 未运行", "DeepSeek Harness is not running");
                case "no-auth-cookie":
                    return T("未找到登录态，请先打开一次 DeepSeek Harness 主窗口", "No login was found. Open the DeepSeek Harness window once, then try again.");
                case "cookie-database-unreadable":
                    return T("无法读取 DSH 登录态", "Could not read the DSH login state");
                case "web-server-not-found":
                    return T("未找到 DeepSeek Harness 本地服务，请打开一次主窗口", "The DeepSeek Harness local service was not found. Open its window once.");
                case "server-unreachable":
                    return T("无法连接 DSH 服务（端口 " + error.Port + "）", "Could not connect to DSH (port " + error.Port + ")");
                case "not-dsh-server":
                    return T("端口 " + error.Port + " 不是 DeepSeek Harness 服务", "Port " + error.Port + " is not a DeepSeek Harness service");
                case "timed-out":
                    return T("连接 DeepSeek Harness 超时", "Connecting to DeepSeek Harness timed out");
                default:
                    return T("连接失败", "Connection failed");
            }
        }

        public static string ShortenForTray(string text, int max = 63)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Replace("\r", " ").Replace("\n", " ");
            if (text.Length <= max) return text;
            return text.Substring(0, max - 1).TrimEnd() + "…";
        }

        public static string RelativeTime(DateTime? utc)
        {
            if (!utc.HasValue) return "";
            var elapsed = DateTime.UtcNow - utc.Value;
            if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
            if (elapsed.TotalSeconds < 45) return T("刚刚", "just now");
            if (elapsed.TotalMinutes < 60)
            {
                var mins = Math.Max(1, (int)Math.Round(elapsed.TotalMinutes));
                return T(mins + " 分钟前", mins + "m ago");
            }
            if (elapsed.TotalHours < 24)
            {
                var hours = Math.Max(1, (int)Math.Round(elapsed.TotalHours));
                return T(hours + " 小时前", hours + "h ago");
            }
            var days = Math.Max(1, (int)Math.Round(elapsed.TotalDays));
            return T(days + " 天前", days + "d ago");
        }
    }
}
