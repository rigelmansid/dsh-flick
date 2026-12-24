using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DSHFlick
{
    internal sealed class PanelCallbacks
    {
        public Action OpenDesktop;
        public Action NewSession;
        public Action Reconnect;
        public Action About;
        public Action Hide;
        public Action<string> OpenRecent;
        public Action<ApprovalItem, bool> AnswerApproval;
        public Action<ApprovalItem> ApprovalDetails;
    }

    /// <summary>
    /// Custom-drawn, non-activating quick panel. Everything is painted by hand
    /// so it can look like the macOS SwiftUI panel without pulling in a UI
    /// framework. All clickable regions are stored in <see cref="_hits"/>.
    /// </summary>
    internal sealed class PanelCanvas : Control
    {
        private sealed class Hit
        {
            public Rectangle Rect;
            public Rectangle? Clip;
            public Action Run;
        }

        private readonly PanelCallbacks _callbacks;
        private readonly List<Hit> _hits = new List<Hit>();
        private PanelViewState _state = new PanelViewState();
        private FlickLayout _layout;
        private int _approvalScroll;
        private int _recentScroll;
        private int _hoverIndex = -1;
        private int _pressedIndex = -1;
        private int _maxHeight = FlickLayout.MaxHeight;

        public PanelCanvas(PanelCallbacks callbacks)
        {
            _callbacks = callbacks;
            SetStyle(ControlStyles.UserPaint
                | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = Color.FromArgb(250, 251, 253);
        }

        public int MaxHeight
        {
            get { return _maxHeight; }
            set
            {
                if (value == _maxHeight) return;
                _maxHeight = value;
                RebuildLayout();
            }
        }

        public FlickLayout CurrentLayout
        {
            get { return _layout; }
        }

        public void SetModel(PanelViewState state)
        {
            // A poll can arrive between mouse-down and mouse-up. Cancel the pending
            // press rather than letting its index point at a different hit region.
            _pressedIndex = -1;
            Capture = false;
            _state = state ?? new PanelViewState();
            RebuildLayout();
        }

        private void RebuildLayout()
        {
            if (Width <= 0) return;
            _layout = FlickLayout.Build(_state, Math.Max(300, Width), _maxHeight);
            _approvalScroll = Clamp(_approvalScroll, 0, _layout.ApprovalScrollMax);
            _recentScroll = Clamp(_recentScroll, 0, _layout.RecentScrollMax);
            RebuildHits();
            UpdateHoverFromPointer();
            Invalidate();
        }

        private static int Clamp(int value, int low, int high)
        {
            if (value < low) return low;
            if (value > high) return high;
            return value;
        }

        private Rectangle RejectButtonRect(Rectangle card)
        {
            var width = Math.Max(56, FlickFonts.TextWidth(NativeText.Reject, FlickFonts.SmallBold) + 18);
            return new Rectangle(card.Left + 8, card.Bottom - 8 - 24, width, 24);
        }

        private Rectangle AllowButtonRect(Rectangle card)
        {
            var width = Math.Max(76, FlickFonts.TextWidth(NativeText.AllowOnce, FlickFonts.SmallBold) + 18);
            var reject = RejectButtonRect(card);
            return new Rectangle(reject.Right + 6, reject.Top, width, 24);
        }

        private string DetailsLabel
        {
            get { return NativeText.ViewDetails + " ↗"; }
        }

        private Rectangle DetailsButtonRect(Rectangle card)
        {
            var width = FlickFonts.TextWidth(DetailsLabel, FlickFonts.Small) + 12;
            return new Rectangle(card.Right - 8 - width, card.Bottom - 8 - 24, width, 24);
        }

        private void RebuildHits()
        {
            _hits.Clear();
            if (_layout == null) return;

            AddHit(_layout.OpenButton, _callbacks.OpenDesktop);
            if (_state.CanUseBridge) AddHit(_layout.NewButton, _callbacks.NewSession);

            AddHit(_layout.RecentRefreshRect, _callbacks.Reconnect);
            AddHit(_layout.ReconnectRect, _callbacks.Reconnect);
            AddHit(_layout.AboutRect, _callbacks.About);
            AddHit(_layout.HideRect, _callbacks.Hide);

            if (_layout.HasApprovals)
            {
                for (var i = 0; i < _state.Approvals.Count; i++)
                {
                    var item = _state.Approvals[i];
                    var card = _layout.ApprovalCardRect(i, _approvalScroll);
                    if (!card.IntersectsWith(_layout.ApprovalListRect)) continue;

                    var reject = RejectButtonRect(card);
                    var allow = AllowButtonRect(card);
                    var details = DetailsButtonRect(card);
                    AddHit(reject, () => InvokeAnswer(item, false), _layout.ApprovalListRect);
                    AddHit(allow, () => InvokeAnswer(item, true), _layout.ApprovalListRect);
                    AddHit(details, () => _callbacks.ApprovalDetails?.Invoke(item), _layout.ApprovalListRect);
                }
            }

            if (_state.CanUseBridge && !_state.LoadingRecent && _state.Recent != null)
            {
                for (var i = 0; i < _state.Recent.Count; i++)
                {
                    var item = _state.Recent[i];
                    var row = _layout.RecentRowRect(i, _recentScroll);
                    if (!row.IntersectsWith(_layout.RecentListRect)) continue;
                    AddHit(row, () => _callbacks.OpenRecent?.Invoke(item.Id), _layout.RecentListRect);
                }
            }
        }

        private void InvokeAnswer(ApprovalItem item, bool allow)
        {
            var callback = _callbacks.AnswerApproval;
            if (callback != null) callback(item, allow);
        }

        private void AddHit(Rectangle rect, Action action, Rectangle? clip = null)
        {
            if (action == null) return;
            _hits.Add(new Hit { Rect = rect, Clip = clip, Run = action });
        }

        private int HitIndexAt(Point point)
        {
            for (var i = _hits.Count - 1; i >= 0; i--)
            {
                var hit = _hits[i];
                if (!hit.Rect.Contains(point)) continue;
                if (hit.Clip.HasValue && !hit.Clip.Value.Contains(point)) continue;
                return i;
            }
            return -1;
        }

        private void UpdateHoverFromPointer()
        {
            if (IsDisposed) return;
            try
            {
                var point = PointToClient(Cursor.Position);
                _hoverIndex = ClientRectangle.Contains(point) ? HitIndexAt(point) : -1;
            }
            catch
            {
                _hoverIndex = -1;
            }
        }

        private bool IsHot(Rectangle rect)
        {
            if (_hoverIndex < 0 || _hoverIndex >= _hits.Count) return false;
            return _hits[_hoverIndex].Rect.Equals(rect);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_layout != null) RebuildLayout();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var hit = HitIndexAt(e.Location);
            if (hit != _hoverIndex)
            {
                _hoverIndex = hit;
                Invalidate();
            }
            Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                Invalidate();
            }
            Cursor = Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _pressedIndex = HitIndexAt(e.Location);
            if (_pressedIndex >= 0) Capture = true;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            var pressed = _pressedIndex;
            _pressedIndex = -1;
            Capture = false;
            if (pressed < 0 || pressed >= _hits.Count) return;
            if (HitIndexAt(e.Location) != pressed) return;
            var action = _hits[pressed].Run;
            _hoverIndex = HitIndexAt(e.Location);
            Invalidate();
            if (action == null) return;
            try
            {
                action();
            }
            catch (Exception error)
            {
                Log("panel action failed: " + error);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_layout == null || e.Delta == 0) return;
            var point = PointToClient(Cursor.Position);
            var amount = Math.Sign(e.Delta) * 48;
            if (_layout.ApprovalScrollMax > 0 && _layout.ApprovalListRect.Contains(point))
            {
                _approvalScroll = Clamp(_approvalScroll - amount, 0, _layout.ApprovalScrollMax);
                RebuildHits();
                UpdateHoverFromPointer();
                Invalidate();
                return;
            }
            if (_layout.RecentScrollMax > 0 && _layout.RecentListRect.Contains(point))
            {
                _recentScroll = Clamp(_recentScroll - amount, 0, _layout.RecentScrollMax);
                RebuildHits();
                UpdateHoverFromPointer();
                Invalidate();
            }
        }

        // ─── Painting ────────────────────────────────────────────────────

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // OnPaint fills the entire surface; doing it here as well causes flicker.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var theme = FlickTheme.Current;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(theme.WindowBg);
            if (_layout == null) return;

            try
            {
                using (var border = new Pen(theme.Border, 1f))
                using (var outline = FlickDraw.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 12f))
                {
                    g.DrawPath(border, outline);
                }

                DrawHeader(g, theme);
                DrawButton(g, theme, _layout.OpenButton, NativeText.OpenApp, true, true, IsHot(_layout.OpenButton));
                DrawButton(g, theme, _layout.NewButton, NativeText.NewSession, false, _state.CanUseBridge, IsHot(_layout.NewButton));

                if (_layout.HasNotice) DrawNotice(g, theme);
                if (_layout.HasApprovals) DrawApprovals(g, theme);
                DrawRecent(g, theme);
                DrawFooter(g, theme);
            }
            catch (Exception error)
            {
                Log("panel paint failed: " + error);
            }
        }

        private void DrawHeader(Graphics g, FlickTheme t)
        {
            try
            {
                using (var icon = TrayIcons.GetBaseBitmap(22))
                {
                    g.DrawImage(icon, FlickLayout.TopPad, 15, 22, 22);
                }
            }
            catch
            {
                // Keep the text usable even if the artwork cannot be decoded.
            }

            var label = _state.StatusLabel ?? "";
            var labelWidth = FlickFonts.TextWidth(label, FlickFonts.Small);
            var right = Width - FlickLayout.TopPad;
            var statusX = right - labelWidth;
            var dotX = statusX - 4 - 7;
            var dotColor = t.Red;
            if (_state.Phase == ConnectionPhase.Connected) dotColor = t.Green;
            else if (_state.Phase == ConnectionPhase.Connecting) dotColor = t.Orange;
            using (var dot = new SolidBrush(dotColor))
            {
                g.FillEllipse(dot, dotX, 21, 7, 7);
            }
            TextRenderer.DrawText(
                g,
                label,
                FlickFonts.Small,
                new Rectangle(statusX, 15, Math.Max(1, labelWidth + 1), 19),
                t.Secondary,
                FlickFonts.SingleLine | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            var titleX = FlickLayout.TopPad + 30;
            var width = Math.Max(40, dotX - titleX - 8);
            var titleRect = new Rectangle(titleX, 13, width, 21);
            TextRenderer.DrawText(g, "DeepSeek Harness", FlickFonts.Title, titleRect, t.Text, FlickFonts.Ellipsis);
            var subtitleRect = new Rectangle(titleX, 33, width, 18);
            TextRenderer.DrawText(g, _state.StatusDetail ?? "", FlickFonts.Small, subtitleRect, t.Secondary, FlickFonts.Ellipsis);
        }

        private void DrawButton(Graphics g, FlickTheme t, Rectangle rect, string text, bool primary, bool enabled, bool hover)
        {
            var bg = primary ? t.Accent : t.SecondaryButtonBg;
            var border = primary ? Color.Transparent : t.SecondaryButtonBorder;
            var fg = primary ? t.AccentText : t.Text;
            if (!enabled)
            {
                bg = t.SecondaryButtonBg;
                border = t.Border;
                fg = t.Muted;
            }
            else if (hover)
            {
                bg = primary ? t.AccentHover : t.SecondaryButtonHover;
            }
            FlickDraw.FillRoundRect(g, rect, 8f, bg);
            if (border != Color.Transparent) FlickDraw.StrokeRoundRect(g, new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 1f), 8f, border);
            TextRenderer.DrawText(
                g,
                text,
                FlickFonts.Button,
                rect,
                fg,
                FlickFonts.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void DrawNotice(Graphics g, FlickTheme t)
        {
            var rect = _layout.NoticeRect;
            FlickDraw.FillRoundRect(g, rect, 6f, t.NoticeBg(_state.NoticeKind));
            var color = t.NoticeText(_state.NoticeKind);
            using (var dot = new SolidBrush(color))
            {
                g.FillEllipse(dot, rect.Left + 8, rect.Top + (rect.Height - 7) / 2f, 7, 7);
            }
            var textRect = new Rectangle(rect.Left + 20, rect.Top, rect.Width - 28, rect.Height);
            TextRenderer.DrawText(g, _state.Notice ?? "", FlickFonts.Small, textRect, color, FlickFonts.Ellipsis);
        }

        private void DrawApprovals(Graphics g, FlickTheme t)
        {
            var header = _layout.ApprovalHeaderRect;
            TextRenderer.DrawText(g, NativeText.PendingApprovals, FlickFonts.Section, new Rectangle(header.Left, header.Top, header.Width, header.Height), t.Secondary, FlickFonts.Ellipsis);
            var countText = _state.Approvals.Count.ToString();
            var countWidth = FlickFonts.TextWidth(countText, FlickFonts.Badge) + 12;
            var pill = new Rectangle(header.Left + FlickFonts.TextWidth(NativeText.PendingApprovals, FlickFonts.Section) + 7, header.Top + 1, countWidth, 16);
            FlickDraw.FillRoundRect(g, pill, 8f, t.Orange);
            TextRenderer.DrawText(
                g,
                countText,
                FlickFonts.Badge,
                pill,
                Color.White,
                FlickFonts.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            var list = _layout.ApprovalListRect;
            if (list.Height <= 0) return;
            var saved = g.Save();
            g.SetClip(list);
            try
            {
                for (var i = 0; i < _state.Approvals.Count; i++)
                {
                    var card = _layout.ApprovalCardRect(i, _approvalScroll);
                    if (card.Bottom <= list.Top || card.Top >= list.Bottom) continue;
                    DrawApprovalCard(g, t, card, _state.Approvals[i]);
                }
            }
            finally
            {
                g.Restore(saved);
            }
            DrawScrollbar(g, t, list, _layout.ApprovalContentHeight, _approvalScroll, _layout.ApprovalScrollMax);
        }

        private void DrawApprovalCard(Graphics g, FlickTheme t, Rectangle card, ApprovalItem item)
        {
            FlickDraw.FillRoundRect(g, card, 8f, t.ApprovalBg);
            FlickDraw.StrokeRoundRect(g, new RectangleF(card.X + 0.5f, card.Y + 0.5f, card.Width - 1f, card.Height - 1f), 8f, t.ApprovalBorder);

            var left = card.Left + 8;
            var right = card.Right - 8;
            var title = NativeText.ApprovalFrom(item.DisplayTitle());
            if (item.IsSubagent) title += " · " + NativeText.SubagentTag;
            var time = NativeText.RelativeTime(item.FirstSeenUtc);
            var timeWidth = string.IsNullOrEmpty(time) ? 0 : FlickFonts.TextWidth(time, FlickFonts.Tiny);
            var maxToolWidth = Math.Max(46, Math.Min(120, (card.Width - 80) / 2));
            var tool = FlickFonts.FitSingleLine(item.ToolLabel(), FlickFonts.Tiny, maxToolWidth);
            var toolWidth = FlickFonts.TextWidth(tool, FlickFonts.Tiny) + 12;
            var rightUsed = toolWidth + (timeWidth > 0 ? timeWidth + 6 : 0);
            var titleRect = new Rectangle(left, card.Top + 7, Math.Max(30, right - left - rightUsed - 8), 18);
            TextRenderer.DrawText(g, title, FlickFonts.SmallBold, titleRect, t.Text, FlickFonts.Ellipsis);

            var pill = new Rectangle(right - (timeWidth > 0 ? timeWidth + 6 : 0) - toolWidth, card.Top + 7, toolWidth, 16);
            using (var toolBg = new SolidBrush(Color.FromArgb(28, t.Secondary)))
            using (var path = FlickDraw.RoundRect(pill, 8f))
            {
                g.FillPath(toolBg, path);
            }
            TextRenderer.DrawText(
                g,
                tool,
                FlickFonts.Tiny,
                pill,
                t.Secondary,
                FlickFonts.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (timeWidth > 0)
            {
                var timeRect = new Rectangle(right - timeWidth, card.Top + 7, timeWidth, 16);
                TextRenderer.DrawText(g, time, FlickFonts.Tiny, timeRect, t.Muted, FlickFonts.SingleLine | TextFormatFlags.Right | TextFormatFlags.NoPadding);
            }

            var lineHeight = FlickFonts.LineHeight(FlickFonts.Body);
            var detailsHeight = Math.Max(lineHeight * 2, Math.Min(lineHeight * 3, FlickLayout.CardHeight - 7 - 18 - 3 - 8 - 24 - 4));
            var detailsRect = new Rectangle(left, card.Top + 28, card.Width - 16, detailsHeight);
            var detail = FlickFonts.FitMultiline(item.DetailText(), FlickFonts.Body, detailsRect.Width, detailsHeight);
            TextRenderer.DrawText(
                g,
                detail,
                FlickFonts.Body,
                detailsRect,
                t.Text,
                FlickFonts.BaseFlags | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

            DrawSmallButton(g, t, RejectButtonRect(card), NativeText.Reject, false, IsHot(RejectButtonRect(card)));
            DrawSmallButton(g, t, AllowButtonRect(card), NativeText.AllowOnce, true, IsHot(AllowButtonRect(card)));
            var detailsButton = DetailsButtonRect(card);
            TextRenderer.DrawText(
                g,
                DetailsLabel,
                FlickFonts.Small,
                detailsButton,
                IsHot(detailsButton) ? t.Accent : t.Secondary,
                FlickFonts.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void DrawSmallButton(Graphics g, FlickTheme t, Rectangle rect, string text, bool accent, bool hover)
        {
            var bg = accent ? t.Accent : t.SecondaryButtonBg;
            var border = accent ? Color.Transparent : t.SecondaryButtonBorder;
            var fg = accent ? t.AccentText : t.Text;
            if (hover) bg = accent ? t.AccentHover : t.SecondaryButtonHover;
            FlickDraw.FillRoundRect(g, rect, 6f, bg);
            if (border != Color.Transparent) FlickDraw.StrokeRoundRect(g, new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 1f), 6f, border);
            TextRenderer.DrawText(
                g,
                text,
                FlickFonts.SmallBold,
                rect,
                fg,
                FlickFonts.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void DrawRecent(Graphics g, FlickTheme t)
        {
            var header = _layout.RecentHeaderRect;
            TextRenderer.DrawText(g, NativeText.RecentSessions, FlickFonts.Section, header, t.Secondary, FlickFonts.Ellipsis);
            var refresh = _layout.RecentRefreshRect;
            TextRenderer.DrawText(
                g,
                NativeText.Refresh,
                FlickFonts.Small,
                refresh,
                IsHot(refresh) ? t.Accent : t.Secondary,
                FlickFonts.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            var list = _layout.RecentListRect;
            if (_state.LoadingRecent)
            {
                DrawHint(g, t, list, NativeText.LoadingRecent);
                return;
            }
            if (!_state.CanUseBridge)
            {
                DrawHint(g, t, list, _state.Phase == ConnectionPhase.Connected ? NativeText.BridgeUnavailableHint : NativeText.WaitingForConnection);
                return;
            }
            if (_state.Recent == null || _state.Recent.Count == 0)
            {
                DrawHint(g, t, list, NativeText.NoRecentSessions);
                return;
            }

            var saved = g.Save();
            g.SetClip(list);
            try
            {
                for (var i = 0; i < _state.Recent.Count; i++)
                {
                    var row = _layout.RecentRowRect(i, _recentScroll);
                    if (row.Bottom <= list.Top || row.Top >= list.Bottom) continue;
                    DrawRecentRow(g, t, row, _state.Recent[i], IsHot(row));
                }
            }
            finally
            {
                g.Restore(saved);
            }
            DrawScrollbar(g, t, list, _layout.RecentContentHeight, _recentScroll, _layout.RecentScrollMax);
        }

        private void DrawHint(Graphics g, FlickTheme t, Rectangle list, string message)
        {
            var rect = new Rectangle(list.Left + 2, list.Top + 6, list.Width - 4, list.Height - 8);
            var text = FlickFonts.FitMultiline(message, FlickFonts.Small, rect.Width, Math.Max(20, rect.Height));
            TextRenderer.DrawText(
                g,
                text,
                FlickFonts.Small,
                rect,
                t.Secondary,
                FlickFonts.BaseFlags | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        }

        private void DrawRecentRow(Graphics g, FlickTheme t, Rectangle row, RecentItem item, bool hover)
        {
            FlickDraw.FillRoundRect(g, row, 6f, hover ? t.RowHover : t.RowBg);
            var title = string.IsNullOrWhiteSpace(item.Title) ? NativeText.UntitledSession : item.Title.Trim();
            var titleRect = new Rectangle(row.Left + 8, row.Top + 4, row.Width - 8 - 26, 18);
            TextRenderer.DrawText(g, title, FlickFonts.Body, titleRect, t.Text, FlickFonts.Ellipsis);

            var subtitle = string.IsNullOrWhiteSpace(item.Detail) ? NativeText.RecentSession : item.Detail.Trim();
            var relative = NativeText.RelativeTime(item.CreatedAtMs.HasValue
                ? (DateTime?)DateTimeOffset.FromUnixTimeMilliseconds(item.CreatedAtMs.Value).UtcDateTime
                : null);
            if (!string.IsNullOrEmpty(relative)) subtitle += " · " + relative;
            var subtitleRect = new Rectangle(row.Left + 8, row.Top + 22, row.Width - 8 - 26, 17);
            TextRenderer.DrawText(g, subtitle, FlickFonts.Small, subtitleRect, t.Secondary, FlickFonts.Ellipsis);

            var chevron = new Rectangle(row.Right - 24, row.Top, 18, row.Height);
            TextRenderer.DrawText(
                g,
                "›",
                FlickFonts.Chevron,
                chevron,
                t.Muted,
                FlickFonts.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void DrawScrollbar(Graphics g, FlickTheme t, Rectangle viewport, int contentHeight, int scroll, int maxScroll)
        {
            if (maxScroll <= 0) return;
            var trackX = viewport.Right - 3;
            var trackTop = viewport.Top + 2;
            var trackHeight = viewport.Height - 4;
            if (trackHeight <= 0) return;
            var thumbHeight = Math.Max(20, (int)Math.Round(trackHeight * Math.Max(0.1, (double)viewport.Height / Math.Max(1, contentHeight))));
            if (thumbHeight > trackHeight) thumbHeight = trackHeight;
            var thumbY = trackTop + (int)Math.Round((trackHeight - thumbHeight) * Math.Min(1.0, (double)scroll / maxScroll));
            using (var track = new SolidBrush(Color.FromArgb(28, t.Text)))
            using (var thumb = new SolidBrush(Color.FromArgb(78, t.Text)))
            {
                g.FillRectangle(track, trackX, trackTop, 3, trackHeight);
                g.FillRectangle(thumb, trackX, thumbY, 3, thumbHeight);
            }
        }

        private void DrawFooter(Graphics g, FlickTheme t)
        {
            DrawLink(g, t, _layout.ReconnectRect, NativeText.Reconnect);
            DrawLink(g, t, _layout.AboutRect, NativeText.About);
            DrawLink(g, t, _layout.HideRect, _state.Managed ? NativeText.HideIcon : NativeText.Quit);
        }

        private void DrawLink(Graphics g, FlickTheme t, Rectangle rect, string text)
        {
            TextRenderer.DrawText(
                g,
                text,
                FlickFonts.Link,
                rect,
                IsHot(rect) ? t.Accent : t.Secondary,
                FlickFonts.SingleLine | TextFormatFlags.VerticalCenter);
        }

        private static void Log(string message)
        {
            try { Console.Error.WriteLine("[DSHFlick] " + message); } catch { }
        }
    }
}
