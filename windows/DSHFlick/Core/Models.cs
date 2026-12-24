using System;
using System.Collections.Generic;
using System.Globalization;

namespace DSHFlick
{
    public enum ConnectionPhase
    {
        Connecting,
        Connected,
        Offline,
    }

    public enum NoticeKind
    {
        Progress,
        Success,
        Error,
    }

    /// <summary>
    /// A live loopback connection to the DSH web server. The cookie is signed
    /// for the exact 127.0.0.1:port authority and never leaves this machine.
    /// </summary>
    public sealed class DshConnection
    {
        public int Port;
        public string CookieName;
        public string CookieValue;
        public DateTime CookieExpiresAtUtc;
        public DateTime DiscoveredAtUtc;

        public string Authority
        {
            get { return "127.0.0.1:" + Port.ToString(CultureInfo.InvariantCulture); }
        }
    }

    /// <summary>A discovery failure with a short, non-sensitive diagnostic code.</summary>
    public sealed class DiscoveryException : Exception
    {
        public string Code { get; private set; }
        public int? Port { get; private set; }

        public DiscoveryException(string code, int? port = null)
            : base(code)
        {
            Code = code;
            Port = port;
        }
    }

    /// <summary>A bridge HTTP/response failure. StatusCode is null for a transport failure.</summary>
    public sealed class BridgeException : Exception
    {
        public int? StatusCode { get; private set; }

        public BridgeException(string message, int? statusCode = null)
            : base(message)
        {
            StatusCode = statusCode;
        }
    }

    public sealed class BridgePing
    {
        public bool Ok;
        public string Version;
        public string Language;
        public bool ClientReady;
        public bool AutoOpenApprovals = true;
        public int ApprovalCount;
        public string LastAckAction;
        public double? LastAckAt;

        public static BridgePing FromJson(Dictionary<string, object> json)
        {
            var ping = new BridgePing();
            ping.Ok = MiniJson.GetBool(json, "ok");
            ping.Version = MiniJson.GetString(json, "version");
            ping.Language = MiniJson.GetString(json, "language");
            ping.ClientReady = MiniJson.GetBool(json, "clientReady");
            ping.AutoOpenApprovals = MiniJson.GetBool(json, "autoOpenApprovals", true);
            var count = MiniJson.GetNumber(json, "approvalCount");
            if (count.HasValue && count.Value >= 0 && count.Value < int.MaxValue) ping.ApprovalCount = (int)count.Value;
            ping.LastAckAction = MiniJson.GetString(json, "lastAckAction");
            ping.LastAckAt = MiniJson.GetNumber(json, "lastAckAt");
            return ping;
        }
    }

    public sealed class ApprovalsResult
    {
        public List<ApprovalItem> Items = new List<ApprovalItem>();
        public bool AutoOpen = true;
    }

    public sealed class ApprovalItem
    {
        public string Key;
        public string ClientId;
        public string SessionId;
        public string SessionTitle;
        public string Cwd;
        public string ToolName;
        public string Reason;
        public Dictionary<string, string> DisplayReason;
        public bool IsSubagent;
        public long? CreatedAtMs;
        public long? FirstSeenAtMs;

        public string Id
        {
            get { return (ClientId ?? "local") + ":" + Key; }
        }

        public static ApprovalItem FromJson(Dictionary<string, object> json)
        {
            if (json == null) return null;
            var key = MiniJson.GetString(json, "key");
            var sessionId = MiniJson.GetString(json, "sessionId");
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(sessionId)) return null;
            var item = new ApprovalItem
            {
                Key = key,
                ClientId = MiniJson.GetString(json, "clientId"),
                SessionId = sessionId,
                SessionTitle = MiniJson.GetString(json, "sessionTitle"),
                Cwd = MiniJson.GetString(json, "cwd"),
                ToolName = MiniJson.GetString(json, "toolName"),
                Reason = MiniJson.GetString(json, "reason"),
                IsSubagent = MiniJson.GetBool(json, "isSubagent"),
            };

            object rawDisplay;
            if (json.TryGetValue("displayReason", out rawDisplay))
            {
                var map = rawDisplay as Dictionary<string, object>;
                if (map != null)
                {
                    var display = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var pair in map)
                    {
                        var text = pair.Value as string;
                        if (!string.IsNullOrEmpty(text)) display[pair.Key] = text;
                    }
                    if (display.Count > 0) item.DisplayReason = display;
                }
            }

            item.CreatedAtMs = AsUnixMs(MiniJson.GetNumber(json, "createdAt"));
            item.FirstSeenAtMs = AsUnixMs(MiniJson.GetNumber(json, "firstSeenAt"));
            return item;
        }

        /// <summary>
        /// "DisplayReason" is keyed by locale. Prefer the app language, then English,
        /// then any provided translation; fall back to the raw reason line.
        /// </summary>
        public string DetailText()
        {
            if (DisplayReason != null && DisplayReason.Count > 0)
            {
                if (NativeText.IsChinese)
                {
                    var zh = PreferredDisplay("zh");
                    if (!string.IsNullOrEmpty(zh)) return zh;
                }
                else
                {
                    var en = PreferredDisplay("en");
                    if (!string.IsNullOrEmpty(en)) return en;
                }
                var english = PreferredDisplay("en");
                if (!string.IsNullOrEmpty(english)) return english;
                foreach (var pair in DisplayReason)
                {
                    if (!string.IsNullOrEmpty(pair.Value)) return pair.Value;
                }
            }
            if (!string.IsNullOrWhiteSpace(Reason)) return Reason.Trim();
            return NativeText.ApprovalFallback(ToolName);
        }

        private string PreferredDisplay(string prefix)
        {
            string best = null;
            string fallback = null;
            foreach (var pair in DisplayReason)
            {
                if (string.IsNullOrEmpty(pair.Value)) continue;
                if (pair.Key.Equals(prefix, StringComparison.OrdinalIgnoreCase)) return pair.Value;
                if (pair.Key.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase) ||
                    pair.Key.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase))
                {
                    if (fallback == null) fallback = pair.Value;
                }
            }
            return best ?? fallback;
        }

        public string DisplayTitle()
        {
            if (!string.IsNullOrWhiteSpace(SessionTitle)) return SessionTitle.Trim();
            if (!string.IsNullOrWhiteSpace(Cwd))
            {
                var trimmed = Cwd.TrimEnd('/', '\\');
                var slash = trimmed.LastIndexOfAny(new[] { '/', '\\' });
                var name = slash >= 0 ? trimmed.Substring(slash + 1) : trimmed;
                if (!string.IsNullOrWhiteSpace(name)) return name;
            }
            return NativeText.UntitledSession;
        }

        public string ToolLabel()
        {
            if (!string.IsNullOrWhiteSpace(ToolName)) return ToolName.Trim();
            return NativeText.ApprovalToolFallback;
        }

        public DateTime? FirstSeenUtc
        {
            get { return UnixMsToUtc(FirstSeenAtMs ?? CreatedAtMs); }
        }

        private static long? AsUnixMs(double? value)
        {
            if (!value.HasValue || double.IsNaN(value.Value) || double.IsInfinity(value.Value) || value.Value <= 0) return null;
            // DSH uses millisecond epoch. Accept seconds too (the macOS app does).
            var ms = value.Value > 10000000000d ? value.Value : value.Value * 1000d;
            if (ms < 0 || ms > 32503680000000d) return null;
            return (long)ms;
        }

        private static DateTime? UnixMsToUtc(long? ms)
        {
            if (!ms.HasValue || ms.Value <= 0) return null;
            try
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(ms.Value).UtcDateTime;
            }
            catch
            {
                return null;
            }
        }
    }

    public sealed class RecentItem
    {
        public string Id;
        public string Title;
        public string Detail;
        public long? CreatedAtMs;

        public static RecentItem FromJson(Dictionary<string, object> json)
        {
            if (json == null) return null;
            var id = MiniJson.GetString(json, "id");
            if (string.IsNullOrEmpty(id)) return null;
            var item = new RecentItem
            {
                Id = id,
                Title = MiniJson.GetString(json, "title"),
                Detail = MiniJson.GetString(json, "detail"),
            };
            var created = MiniJson.GetNumber(json, "createdAt");
            if (created.HasValue && !double.IsNaN(created.Value) && !double.IsInfinity(created.Value) && created.Value > 0)
            {
                var ms = created.Value > 10000000000d ? created.Value : created.Value * 1000d;
                if (ms > 0 && ms < 32503680000000d) item.CreatedAtMs = (long)ms;
            }
            return item;
        }
    }

    /// <summary>Immutable snapshot consumed by the custom-drawn panel.</summary>
    public sealed class PanelViewState
    {
        public ConnectionPhase Phase = ConnectionPhase.Connecting;
        public string StatusLabel = "";
        public string StatusDetail = "";
        public bool BridgeReady;
        public bool LoadingRecent;
        public bool Managed;
        public string Notice;
        public NoticeKind NoticeKind;
        public List<ApprovalItem> Approvals = new List<ApprovalItem>();
        public List<RecentItem> Recent = new List<RecentItem>();

        public bool CanUseBridge
        {
            get { return Phase == ConnectionPhase.Connected && BridgeReady; }
        }

        public PanelViewState Clone()
        {
            return new PanelViewState
            {
                Phase = Phase,
                StatusLabel = StatusLabel,
                StatusDetail = StatusDetail,
                BridgeReady = BridgeReady,
                LoadingRecent = LoadingRecent,
                Managed = Managed,
                Notice = Notice,
                NoticeKind = NoticeKind,
                Approvals = new List<ApprovalItem>(Approvals),
                Recent = new List<RecentItem>(Recent),
            };
        }
    }
}
