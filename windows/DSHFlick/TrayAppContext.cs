using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DSHFlick
{
    /// <summary>
    /// Owns the notification-area icon, the quick panel, polling and the managed
    /// lifecycle. All mutable state is touched on the WinForms UI thread only.
    /// </summary>
    internal sealed class TrayAppContext : ApplicationContext
    {
        private readonly bool _managed;
        private readonly PanelForm _panel;
        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu;
        private readonly DshDiscovery _discovery = new DshDiscovery();

        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly System.Windows.Forms.Timer _dismissTimer;
        private readonly System.Windows.Forms.Timer _resolutionTimer;
        private readonly System.Windows.Forms.Timer _noticeTimer;
        private System.Windows.Forms.Timer _startupPanelTimer;

        private ConnectionPhase _phase = ConnectionPhase.Connecting;
        private DshConnection _connection;
        private string _errorText = "";
        private bool _bridgeReady;
        private bool _loadingRecent;
        private bool _autoOpenApprovals = true;

        private bool _pollBusy;
        private bool _discoveryBusy;
        private bool _bridgeBusy;
        private bool _approvalsBusy;
        private DateTime _nextDiscoveryUtc = DateTime.MinValue;

        private List<RecentItem> _recent = new List<RecentItem>();
        private List<ApprovalItem> _approvals = new List<ApprovalItem>();
        private readonly HashSet<string> _answering = new HashSet<string>();
        private readonly Dictionary<string, bool> _decisions = new Dictionary<string, bool>();
        private readonly HashSet<string> _autoOpenedIds = new HashSet<string>();

        private string _notice;
        private NoticeKind _noticeKind = NoticeKind.Progress;
        private DateTime _resolutionStartedUtc;
        private DateTime _dismissDeadlineUtc = DateTime.MaxValue;
        private bool _pointerWasInside;
        private DateTime _lastToggleUtc = DateTime.MinValue;
        private int _lastTrayBadge = -1;
        private bool _exiting;
        private bool _hotkeyRegistered;
        private const int HotkeyId = 1;
        private const int DismissDelaySeconds = 1;

        public TrayAppContext(bool managed, bool showPanelOnStart)
        {
            _managed = managed;

            _panel = new PanelForm();
            _panel.OpenDesktopRequested += OnOpenDesktopRequested;
            _panel.NewSessionRequested += () => _ = RunSafeAsync(NewSessionAsync);
            _panel.OpenRecentRequested += id => _ = RunSafeAsync(() => OpenRecentAsync(id));
            _panel.ApprovalAnswerRequested += (item, allow) => _ = AnswerApprovalAsync(item, allow);
            _panel.ApprovalDetailsRequested += item => _ = RunSafeAsync(() => OpenRecentAsync(item.SessionId));
            _panel.ReconnectRequested += OnReconnectRequested;
            _panel.AboutRequested += ShowAbout;
            _panel.HideRequested += ExitApplication;
            _panel.ToggleHotkey += TogglePanel;

            _tray = new NotifyIcon
            {
                Icon = TrayIcons.Get(0),
                Text = NativeText.ShortenForTray(NativeText.TooltipConnecting, 63),
                Visible = true,
            };
            _menu = new ContextMenuStrip();
            _menu.Opening += (sender, args) => RebuildMenu();
            _tray.ContextMenuStrip = _menu;
            _tray.MouseClick += OnTrayMouseClick;

            _pollTimer = new System.Windows.Forms.Timer { Interval = 200 };
            _pollTimer.Tick += (sender, args) => OnPollTick();
            _dismissTimer = new System.Windows.Forms.Timer { Interval = 100 };
            _dismissTimer.Tick += OnDismissTimerTick;
            _resolutionTimer = new System.Windows.Forms.Timer { Interval = 150 };
            _resolutionTimer.Tick += OnResolutionTimerTick;
            _noticeTimer = new System.Windows.Forms.Timer();
            _noticeTimer.Tick += OnNoticeTimerTick;

            RegisterHotkey();

            RebuildMenu();
            UpdateUi();

            _pollTimer.Start();
            _dismissTimer.Start();

            if (_managed) StartWatchdogs();
            if (showPanelOnStart)
            {
                _startupPanelTimer = new System.Windows.Forms.Timer { Interval = 1800 };
                _startupPanelTimer.Tick += (sender, args) =>
                {
                    _startupPanelTimer.Stop();
                    _startupPanelTimer.Dispose();
                    _startupPanelTimer = null;
                    ShowPanel(false);
                };
                _startupPanelTimer.Start();
            }
        }

        // ─── Lifecycle ───────────────────────────────────────────────────

        private void RegisterHotkey()
        {
            try
            {
                _hotkeyRegistered = NativeMethods.RegisterHotKey(
                    _panel.Handle,
                    HotkeyId,
                    NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT,
                    (uint)Keys.D);
                if (!_hotkeyRegistered) Log("could not register Ctrl+Alt+D; another app may already own it");
            }
            catch (Exception error)
            {
                Log("could not register Ctrl+Alt+D: " + error.Message);
            }
        }

        private void StartWatchdogs()
        {
            var stdinThread = new Thread(() =>
            {
                try
                {
                    using (var stdin = Console.OpenStandardInput())
                    {
                        var buffer = new byte[128];
                        while (stdin.Read(buffer, 0, buffer.Length) > 0)
                        {
                            // Reserved for future one-line commands.
                        }
                    }
                }
                catch
                {
                    // EOF / closed pipe / no stdin all mean the host is gone.
                }
                PostToUi(ExitApplication);
            })
            {
                IsBackground = true,
                Name = "dshflick-stdin-watchdog",
            };
            stdinThread.Start();

            int parentPid;
            if (!int.TryParse(Environment.GetEnvironmentVariable("DSH_FLICK_PARENT_PID"), out parentPid) || parentPid <= 0)
            {
                return;
            }
            var parentThread = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        using (var parent = Process.GetProcessById(parentPid))
                        {
                            if (parent.HasExited) break;
                        }
                    }
                    catch
                    {
                        break;
                    }
                    Thread.Sleep(2000);
                }
                PostToUi(ExitApplication);
            })
            {
                IsBackground = true,
                Name = "dshflick-parent-watchdog",
            };
            parentThread.Start();
        }

        private void PostToUi(Action action)
        {
            if (_exiting || _panel.IsDisposed) return;
            try
            {
                if (_panel.InvokeRequired) _panel.BeginInvoke(action);
                else action();
            }
            catch
            {
                // The window is already shutting down.
            }
        }

        private void ExitApplication()
        {
            if (_exiting) return;
            _exiting = true;
            try { _pollTimer.Stop(); } catch { }
            try { _dismissTimer.Stop(); } catch { }
            try { _resolutionTimer.Stop(); } catch { }
            try { _noticeTimer.Stop(); } catch { }
            try { _startupPanelTimer?.Stop(); } catch { }
            try { _tray.Visible = false; } catch { }
            try { _panel.HidePanel(); } catch { }
            try
            {
                if (_hotkeyRegistered)
                {
                    NativeMethods.UnregisterHotKey(_panel.Handle, HotkeyId);
                    _hotkeyRegistered = false;
                }
            }
            catch { }
            try { ExitThread(); } catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _exiting = true;
                try { _pollTimer.Dispose(); } catch { }
                try { _dismissTimer.Dispose(); } catch { }
                try { _resolutionTimer.Dispose(); } catch { }
                try { _noticeTimer.Dispose(); } catch { }
                try { _startupPanelTimer?.Dispose(); } catch { }
                try
                {
                    _tray.Visible = false;
                    _tray.Dispose();
                }
                catch { }
                try { _menu.Dispose(); } catch { }
                try { _panel.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }

        // ─── Tray / menu ─────────────────────────────────────────────────

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) TogglePanel();
        }

        private void RebuildMenu()
        {
            _menu.Items.Clear();
            _menu.Items.Add(new ToolStripMenuItem(NativeText.MenuOpenDesktop, null, (sender, args) => OnOpenDesktopRequested()));
            _menu.Items.Add(new ToolStripMenuItem(NativeText.MenuNewSession, null, (sender, args) => _ = RunSafeAsync(NewSessionAsync))
            {
                Enabled = CanUseBridgeNow(),
            });

            var recentMenu = new ToolStripMenuItem(NativeText.MenuRecentSessions);
            if (_recent.Count == 0)
            {
                recentMenu.DropDownItems.Add(new ToolStripMenuItem(NativeText.MenuNoRecentSessions) { Enabled = false });
                recentMenu.Enabled = false;
            }
            else
            {
                foreach (var item in _recent)
                {
                    var captured = item;
                    var entry = new ToolStripMenuItem(
                        string.IsNullOrWhiteSpace(captured.Title) ? NativeText.UntitledSession : captured.Title,
                        null,
                        (sender, args) => _ = RunSafeAsync(() => OpenRecentAsync(captured.Id)));
                    if (!string.IsNullOrWhiteSpace(captured.Detail)) entry.ToolTipText = captured.Detail;
                    recentMenu.DropDownItems.Add(entry);
                }
            }
            _menu.Items.Add(recentMenu);

            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(new ToolStripMenuItem(NativeText.Reconnect, null, (sender, args) => OnReconnectRequested()));
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(new ToolStripMenuItem(NativeText.MenuAbout, null, (sender, args) => ShowAbout()));
            _menu.Items.Add(new ToolStripMenuItem(_managed ? NativeText.MenuHideIcon : NativeText.MenuQuit, null, (sender, args) => ExitApplication()));
        }

        private bool CanUseBridgeNow()
        {
            return _phase == ConnectionPhase.Connected && _bridgeReady;
        }

        // ─── State snapshot / rendering ──────────────────────────────────

        private PanelViewState BuildState()
        {
            var state = new PanelViewState
            {
                Phase = _phase,
                Managed = _managed,
                BridgeReady = _phase == ConnectionPhase.Connected && _bridgeReady,
                LoadingRecent = _phase == ConnectionPhase.Connected && _loadingRecent,
                Notice = _notice,
                NoticeKind = _noticeKind,
                Approvals = new List<ApprovalItem>(_approvals),
                Recent = new List<RecentItem>(_recent),
            };
            if (_phase == ConnectionPhase.Connecting)
            {
                state.StatusLabel = NativeText.Connecting;
                state.StatusDetail = NativeText.Discovering;
            }
            else if (_phase == ConnectionPhase.Connected && _connection != null)
            {
                state.StatusLabel = NativeText.Connected;
                state.StatusDetail = "127.0.0.1:" + _connection.Port;
            }
            else
            {
                state.StatusLabel = NativeText.Offline;
                state.StatusDetail = string.IsNullOrEmpty(_errorText) ? NativeText.Offline : _errorText;
            }
            return state;
        }

        private void UpdateUi()
        {
            if (_exiting || _panel.IsDisposed) return;
            var state = BuildState();
            _panel.SetModel(state);
            UpdateTray(state);
        }

        private void UpdateTray(PanelViewState state)
        {
            if (_exiting) return;
            try
            {
                var count = state.Approvals.Count;
                if (_lastTrayBadge != count)
                {
                    _tray.Icon = TrayIcons.Get(count);
                    _lastTrayBadge = count;
                }
                string text;
                if (state.Phase == ConnectionPhase.Connecting) text = NativeText.TooltipConnecting;
                else if (state.Phase == ConnectionPhase.Connected && _connection != null) text = NativeText.TooltipConnected(_connection.Port);
                else text = NativeText.TooltipOffline(string.IsNullOrEmpty(_errorText) ? NativeText.Offline : _errorText);
                if (count > 0) text += " " + NativeText.PendingApprovalsTooltip(count);
                _tray.Text = NativeText.ShortenForTray(text, 63);
            }
            catch (Exception error)
            {
                Log("tray update failed: " + error.Message);
            }
        }

        // ─── Polling / connection state machine ──────────────────────────

        private void OnPollTick()
        {
            if (_pollTimer.Interval != 1200) _pollTimer.Interval = 1200;
            KickPoll();
        }

        private void KickPoll()
        {
            if (_exiting || _pollBusy) return;
            _pollBusy = true;
            _ = PollSafeAsync();
        }

        private async Task PollSafeAsync()
        {
            try
            {
                await PollAsync().ConfigureAwait(true);
            }
            catch (Exception error)
            {
                Log("poll failed: " + error.Message);
            }
            finally
            {
                _pollBusy = false;
            }
        }

        private async Task PollAsync()
        {
            if (_phase != ConnectionPhase.Connected)
            {
                if (_discoveryBusy) return;
                if (DateTime.UtcNow < _nextDiscoveryUtc) return;
                await DiscoverNowAsync().ConfigureAwait(true);
                return;
            }
            if (_connection == null) return;
            if (!_bridgeReady)
            {
                if (!_bridgeBusy) await RefreshBridgeAsync().ConfigureAwait(true);
                if (_bridgeReady && !_approvalsBusy) await RefreshApprovalsAsync().ConfigureAwait(true);
                return;
            }
            if (!_approvalsBusy) await RefreshApprovalsAsync().ConfigureAwait(true);
        }

        private async Task DiscoverNowAsync()
        {
            if (_discoveryBusy || _exiting) return;
            _discoveryBusy = true;
            try
            {
                DshConnection connection;
                try
                {
                    connection = await Task.Run(() => _discovery.DiscoverAsync()).ConfigureAwait(true);
                }
                catch (DiscoveryException error)
                {
                    if (_exiting) return;
                    _phase = ConnectionPhase.Offline;
                    _connection = null;
                    _errorText = NativeText.DiscoveryErrorText(error);
                    _bridgeReady = false;
                    _loadingRecent = false;
                    _recent = new List<RecentItem>();
                    _approvals = new List<ApprovalItem>();
                    _answering.Clear();
                    _decisions.Clear();
                    _resolutionTimer.Stop();
                    _notice = null;
                    _noticeTimer.Stop();
                    _nextDiscoveryUtc = DateTime.UtcNow.AddSeconds(3);
                    Log("discovery: " + error.Code);
                    UpdateUi();
                    return;
                }

                if (_exiting) return;
                _connection = connection;
                _phase = ConnectionPhase.Connected;
                _errorText = "";
                _nextDiscoveryUtc = DateTime.MinValue;
                _bridgeReady = false;
                _loadingRecent = true;
                Log("connected to 127.0.0.1:" + connection.Port);
                UpdateUi();
                if (!_bridgeBusy) await RefreshBridgeAsync().ConfigureAwait(true);
                if (_bridgeReady && !_approvalsBusy) await RefreshApprovalsAsync().ConfigureAwait(true);
            }
            catch (Exception error)
            {
                if (_exiting) return;
                Log("discovery failed: " + error.Message);
                _phase = ConnectionPhase.Offline;
                _connection = null;
                _errorText = NativeText.T("连接失败", "Connection failed");
                _bridgeReady = false;
                _loadingRecent = false;
                _nextDiscoveryUtc = DateTime.UtcNow.AddSeconds(3);
                UpdateUi();
            }
            finally
            {
                _discoveryBusy = false;
            }
        }

        private void MarkConnectionStale()
        {
            if (_phase == ConnectionPhase.Connecting && _connection == null) return;
            Log("bridge/connection became stale; rediscovering");
            _phase = ConnectionPhase.Connecting;
            _connection = null;
            _bridgeReady = false;
            _loadingRecent = false;
            _recent = new List<RecentItem>();
            _approvals = new List<ApprovalItem>();
            _answering.Clear();
            _decisions.Clear();
            _resolutionTimer.Stop();
            _notice = null;
            _noticeTimer.Stop();
            _errorText = "";
            _nextDiscoveryUtc = DateTime.MinValue;
            UpdateUi();
        }

        private async Task RefreshBridgeAsync()
        {
            if (_bridgeBusy || _connection == null || _phase != ConnectionPhase.Connected) return;
            _bridgeBusy = true;
            var connection = _connection;
            _loadingRecent = true;
            UpdateUi();
            try
            {
                var api = new BridgeClient(connection);
                var ping = await api.PingAsync().ConfigureAwait(true);
                if (!ReferenceEquals(connection, _connection) || _phase != ConnectionPhase.Connected) return;
                _bridgeReady = ping.Ok;
                _autoOpenApprovals = ping.AutoOpenApprovals;
                var recent = ping.Ok ? await api.RecentAsync(5).ConfigureAwait(true) : new List<RecentItem>();
                if (!ReferenceEquals(connection, _connection) || _phase != ConnectionPhase.Connected) return;
                _recent = recent ?? new List<RecentItem>();
                _loadingRecent = false;
                UpdateUi();
            }
            catch (BridgeException error)
            {
                if (!ReferenceEquals(connection, _connection)) return;
                _loadingRecent = false;
                if (error.StatusCode == 404)
                {
                    // The page bridge is not registered yet; stay connected and retry.
                    _bridgeReady = false;
                    _recent = new List<RecentItem>();
                    UpdateUi();
                }
                else
                {
                    Log("bridge refresh failed: " + error.Message);
                    MarkConnectionStale();
                }
            }
            catch (Exception error)
            {
                if (!ReferenceEquals(connection, _connection)) return;
                _loadingRecent = false;
                Log("bridge refresh failed: " + error.Message);
                MarkConnectionStale();
            }
            finally
            {
                _bridgeBusy = false;
            }
        }

        private async Task RefreshApprovalsAsync()
        {
            if (_approvalsBusy || _connection == null || !_bridgeReady) return;
            _approvalsBusy = true;
            var connection = _connection;
            try
            {
                var result = await new BridgeClient(connection).ApprovalsAsync().ConfigureAwait(true);
                if (!ReferenceEquals(connection, _connection) || !_bridgeReady) return;
                ApplyApprovals(result);
            }
            catch (BridgeException error)
            {
                if (!ReferenceEquals(connection, _connection)) return;
                if (error.StatusCode == 404)
                {
                    _bridgeReady = false;
                    UpdateUi();
                }
                else
                {
                    Log("approval refresh failed: " + error.Message);
                    MarkConnectionStale();
                }
            }
            catch (Exception error)
            {
                Log("approval refresh failed: " + error.Message);
            }
            finally
            {
                _approvalsBusy = false;
            }
        }

        private void ApplyApprovals(ApprovalsResult result)
        {
            if (result == null) return;
            var items = result.Items ?? new List<ApprovalItem>();
            var allIds = new HashSet<string>(items.Select(item => item.Id));
            var previousIds = new HashSet<string>(_approvals.Select(item => item.Id));
            var visible = items.Where(item => !_answering.Contains(item.Id)).ToList();
            var visibleIds = new HashSet<string>(visible.Select(item => item.Id));
            var newIds = new HashSet<string>(visibleIds);
            newIds.ExceptWith(previousIds);

            var finished = _answering.Where(id => !allIds.Contains(id)).ToList();
            bool? lastAllow = null;
            foreach (var id in finished)
            {
                bool decision;
                if (_decisions.TryGetValue(id, out decision)) lastAllow = decision;
                _decisions.Remove(id);
                _answering.Remove(id);
            }

            _approvals = visible;
            _autoOpenApprovals = result.AutoOpen;
            if (items.Count == 0) _autoOpenedIds.Clear();
            _answering.IntersectWith(allIds);

            if (finished.Count > 0 && _answering.Count == 0 && lastAllow.HasValue)
            {
                _resolutionTimer.Stop();
                ShowNotice(
                    NoticeKind.Success,
                    lastAllow.Value ? NativeText.ApprovalAllowed : NativeText.ApprovalRejected,
                    2500);
                ScheduleDismiss();
            }

            var shouldAutoOpen = _autoOpenApprovals
                && newIds.Count > 0
                && !_panel.Visible
                && !newIds.IsSubsetOf(_autoOpenedIds)
                && !DshDesktop.HasVisibleWindow();
            if (shouldAutoOpen)
            {
                _autoOpenedIds.UnionWith(visibleIds);
                UpdateUi();
                ShowPanel(false);
            }
            else
            {
                UpdateUi();
            }
        }

        // ─── Approvals / notices ─────────────────────────────────────────

        private async Task AnswerApprovalAsync(ApprovalItem item, bool allow)
        {
            if (item == null || _answering.Contains(item.Id)) return;
            if (_connection == null || !_bridgeReady)
            {
                ShowBridgeUnavailableAlert();
                return;
            }

            _answering.Add(item.Id);
            _decisions[item.Id] = allow;
            _approvals.RemoveAll(a => a.Id == item.Id);
            _noticeKind = NoticeKind.Progress;
            _notice = allow ? NativeText.ApprovalAllowing : NativeText.ApprovalRejecting;
            _noticeTimer.Stop();
            ScheduleDismiss();
            StartResolutionPolling();
            UpdateUi();

            var connection = _connection;
            try
            {
                await new BridgeClient(connection).AnswerApprovalAsync(
                    item.Key,
                    allow ? "allowed-once" : "rejected",
                    item.ClientId).ConfigureAwait(true);
            }
            catch (BridgeException error)
            {
                if (!ReferenceEquals(connection, _connection)) return;
                _answering.Remove(item.Id);
                _decisions.Remove(item.Id);
                if (error.StatusCode == 409)
                {
                    ShowNotice(NoticeKind.Progress, NativeText.ApprovalStale, 2500);
                }
                else if (error.StatusCode == 401 || error.StatusCode == 403)
                {
                    MarkConnectionStale();
                    return;
                }
                else
                {
                    ShowNotice(NoticeKind.Error, NativeText.ApprovalSubmitFailed, 4000);
                }
                if (!_approvalsBusy) await RefreshApprovalsAsync().ConfigureAwait(true);
            }
            catch (Exception error)
            {
                Log("answer approval failed: " + error.Message);
                _answering.Remove(item.Id);
                _decisions.Remove(item.Id);
                ShowNotice(NoticeKind.Error, NativeText.ApprovalSubmitFailed, 4000);
                if (!_approvalsBusy) await RefreshApprovalsAsync().ConfigureAwait(true);
            }
        }

        private void StartResolutionPolling()
        {
            _resolutionStartedUtc = DateTime.UtcNow;
            _resolutionTimer.Stop();
            _resolutionTimer.Start();
        }

        private void OnResolutionTimerTick(object sender, EventArgs e)
        {
            if (_exiting) return;
            if (_answering.Count == 0 || (DateTime.UtcNow - _resolutionStartedUtc).TotalSeconds > 4)
            {
                _resolutionTimer.Stop();
                if (_answering.Count > 0)
                {
                    _answering.Clear();
                    _decisions.Clear();
                    ShowNotice(NoticeKind.Error, NativeText.ApprovalUnconfirmed, 4000);
                    ScheduleDismiss();
                    if (!_approvalsBusy) _ = RefreshApprovalsAsync();
                }
                return;
            }
            if (!_approvalsBusy) _ = RefreshApprovalsAsync();
        }

        private void ShowNotice(NoticeKind kind, string text, int autoHideMs = 0)
        {
            _noticeKind = kind;
            _notice = text;
            _noticeTimer.Stop();
            if (autoHideMs > 0)
            {
                _noticeTimer.Interval = autoHideMs;
                _noticeTimer.Start();
            }
            UpdateUi();
        }

        private void OnNoticeTimerTick(object sender, EventArgs e)
        {
            _noticeTimer.Stop();
            _notice = null;
            UpdateUi();
        }

        // ─── Dismiss / show / hide ───────────────────────────────────────

        private void ScheduleDismiss()
        {
            _dismissDeadlineUtc = DateTime.UtcNow.AddSeconds(DismissDelaySeconds);
            if (!_dismissTimer.Enabled) _dismissTimer.Start();
        }

        private void OnDismissTimerTick(object sender, EventArgs e)
        {
            if (_exiting) return;
            if (!_panel.Visible)
            {
                _dismissDeadlineUtc = DateTime.MaxValue;
                _pointerWasInside = false;
                return;
            }
            var inside = _panel.Bounds.Contains(Cursor.Position);
            if (inside)
            {
                if (!_pointerWasInside)
                {
                    _pointerWasInside = true;
                    _dismissDeadlineUtc = DateTime.MaxValue;
                }
                return;
            }
            if (_pointerWasInside)
            {
                _pointerWasInside = false;
                // Moving off an idle panel closes it immediately. A pending
                // approval keeps the panel visible until it is answered.
                if (_approvals.Count == 0 && _answering.Count == 0)
                {
                    HidePanel();
                }
                else
                {
                    _dismissDeadlineUtc = DateTime.MaxValue;
                }
                return;
            }
            if (_dismissDeadlineUtc == DateTime.MaxValue || DateTime.UtcNow < _dismissDeadlineUtc) return;
            if (_approvals.Count == 0 && _answering.Count == 0)
            {
                HidePanel();
            }
            else
            {
                _dismissDeadlineUtc = DateTime.MaxValue;
            }
        }

        private void TogglePanel()
        {
            if (_exiting) return;
            var now = DateTime.UtcNow;
            if ((now - _lastToggleUtc).TotalMilliseconds < 250) return;
            _lastToggleUtc = now;
            if (_panel.Visible) HidePanel();
            else ShowPanel(true);
        }

        private void ShowPanel(bool anchorAtPointer)
        {
            if (_exiting || _panel.Visible) return;
            FlickTheme.Refresh();

            if (_phase == ConnectionPhase.Connected && _connection != null &&
                (DateTime.UtcNow - _connection.DiscoveredAtUtc).TotalSeconds > 30 && !_discoveryBusy)
            {
                _ = DiscoverNowAsync();
            }

            var screen = Screen.FromPoint(Cursor.Position);
            var working = screen.WorkingArea;
            _panel.SetMaxHeight(Math.Min(FlickLayout.MaxHeight, Math.Max(400, working.Height - 16)));
            UpdateUi();

            var x = working.Right - _panel.Width - 10;
            var y = working.Bottom - _panel.Height - 10;
            if (x < working.Left) x = working.Left;
            if (y < working.Top) y = working.Top;
            _panel.ShowAt(new Point(x, y));

            _pointerWasInside = _panel.Bounds.Contains(Cursor.Position);
            _dismissDeadlineUtc = _pointerWasInside
                ? DateTime.MaxValue
                : DateTime.UtcNow.AddSeconds(DismissDelaySeconds);
            if (!_dismissTimer.Enabled) _dismissTimer.Start();
            KickPoll();
        }

        private void HidePanel()
        {
            _panel.HidePanel();
            _dismissDeadlineUtc = DateTime.MaxValue;
            _pointerWasInside = false;
        }

        // ─── User actions ────────────────────────────────────────────────

        private void OnOpenDesktopRequested()
        {
            DshDesktop.ActivateOrLaunch();
            HidePanel();
        }

        private async Task NewSessionAsync()
        {
            DshDesktop.ActivateOrLaunch();
            if (_connection == null || !_bridgeReady)
            {
                ShowBridgeUnavailableAlert();
                return;
            }
            var connection = _connection;
            try
            {
                await new BridgeClient(connection).SendActionAsync("new-session").ConfigureAwait(true);
                if (ReferenceEquals(connection, _connection)) HidePanel();
            }
            catch (BridgeException error)
            {
                if (error.StatusCode == 401 || error.StatusCode == 403) MarkConnectionStale();
                else ShowError(error.Message);
            }
        }

        private async Task OpenRecentAsync(string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId)) return;
            DshDesktop.ActivateOrLaunch();
            if (_connection == null || !_bridgeReady)
            {
                ShowBridgeUnavailableAlert();
                return;
            }
            var connection = _connection;
            try
            {
                await new BridgeClient(connection).SendActionAsync("open-session", sessionId).ConfigureAwait(true);
                if (ReferenceEquals(connection, _connection)) HidePanel();
            }
            catch (BridgeException error)
            {
                if (error.StatusCode == 401 || error.StatusCode == 403) MarkConnectionStale();
                else ShowError(error.Message);
            }
        }

        private async Task RunSafeAsync(Func<Task> action)
        {
            try
            {
                await action().ConfigureAwait(true);
            }
            catch (Exception error)
            {
                Log("action failed: " + error.Message);
                ShowError(error.Message);
            }
        }

        private void OnReconnectRequested()
        {
            _phase = ConnectionPhase.Connecting;
            _connection = null;
            _errorText = "";
            _bridgeReady = false;
            _loadingRecent = false;
            _recent = new List<RecentItem>();
            _approvals = new List<ApprovalItem>();
            _answering.Clear();
            _decisions.Clear();
            _resolutionTimer.Stop();
            _notice = null;
            _noticeTimer.Stop();
            _nextDiscoveryUtc = DateTime.MinValue;
            UpdateUi();
            if (!_panel.Visible) ShowPanel(false);
            KickPoll();
        }

        private void ShowAbout()
        {
            var state = BuildState();
            var version = typeof(TrayAppContext).Assembly.GetName().Version;
            var caption = "DSH Flick " + version.Major + "." + version.Minor + "." + version.Build;
            MessageBox.Show(
                _panel,
                NativeText.AboutBody(_managed, state.StatusLabel, state.StatusDetail, _bridgeReady),
                caption,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void ShowBridgeUnavailableAlert()
        {
            MessageBox.Show(
                _panel,
                NativeText.BridgeNotReadyBody,
                NativeText.BridgeNotReadyTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private void ShowError(string detail)
        {
            MessageBox.Show(
                _panel,
                detail ?? "",
                NativeText.ActionFailedTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private static void Log(string message)
        {
            try { Console.Error.WriteLine("[DSHFlick] " + message); } catch { }
        }
    }
}
