using System;
using System.Drawing;
using System.Windows.Forms;

namespace DSHFlick
{
    /// <summary>Pure geometry for the custom-drawn panel.</summary>
    internal sealed class FlickLayout
    {
        public const int DefaultWidth = 360;
        public const int TopPad = 16;
        public const int HeaderHeight = 40;
        public const int ButtonHeight = 36;
        public const int CardHeight = 118;
        public const int CardGap = 8;
        public const int RecentRowHeight = 44;
        public const int RecentRowGap = 2;
        public const int RecentListHeight = 188;
        public const int NoticeHeight = 28;
        public const int ApprovalHeaderHeight = 18;
        public const int FooterHeight = 20;
        public const int MinHeight = 430;
        public const int MaxHeight = 760;

        public int Width;
        public int Height;
        public Rectangle OpenButton;
        public Rectangle NewButton;
        public Rectangle NoticeRect;
        public Rectangle ApprovalHeaderRect;
        public Rectangle ApprovalListRect;
        public Rectangle RecentHeaderRect;
        public Rectangle RecentRefreshRect;
        public Rectangle RecentListRect;
        public Rectangle FooterRect;
        public Rectangle ReconnectRect;
        public Rectangle AboutRect;
        public Rectangle HideRect;
        public int ApprovalContentHeight;
        public int RecentContentHeight;
        public bool HasApprovals;
        public bool HasNotice;

        public int ApprovalScrollMax
        {
            get { return Math.Max(0, ApprovalContentHeight - ApprovalListRect.Height); }
        }

        public int RecentScrollMax
        {
            get { return Math.Max(0, RecentContentHeight - RecentListRect.Height); }
        }

        public Rectangle ApprovalCardRect(int index, int scroll)
        {
            return new Rectangle(
                ApprovalListRect.Left,
                ApprovalListRect.Top + index * (CardHeight + CardGap) - scroll,
                ApprovalListRect.Width,
                CardHeight);
        }

        public Rectangle RecentRowRect(int index, int scroll)
        {
            return new Rectangle(
                RecentListRect.Left,
                RecentListRect.Top + index * (RecentRowHeight + RecentRowGap) - scroll,
                RecentListRect.Width,
                RecentRowHeight);
        }

        public static FlickLayout Build(PanelViewState state, int width, int maxHeight)
        {
            if (state == null) state = new PanelViewState();
            var layout = new FlickLayout { Width = width };
            var pad = TopPad;
            var contentWidth = width - pad * 2;
            var heightCap = Math.Min(MaxHeight, Math.Max(400, maxHeight));

            var y = TopPad + HeaderHeight + 10;
            layout.OpenButton = new Rectangle(pad, y, contentWidth, ButtonHeight);
            y += ButtonHeight + 8;
            layout.NewButton = new Rectangle(pad, y, contentWidth, ButtonHeight);
            y += ButtonHeight + 12;

            layout.HasNotice = !string.IsNullOrWhiteSpace(state.Notice);
            layout.HasApprovals = state.Approvals != null && state.Approvals.Count > 0;

            // Recent header + gap + list + gap + footer + bottom padding.
            var recentBlockHeight = 18 + 4 + RecentListHeight + 10 + FooterHeight + 14;

            if (layout.HasNotice)
            {
                layout.NoticeRect = new Rectangle(pad, y, contentWidth, NoticeHeight);
                y += NoticeHeight;
            }

            if (layout.HasApprovals)
            {
                if (layout.HasNotice) y += 6;
                layout.ApprovalHeaderRect = new Rectangle(pad, y, contentWidth, ApprovalHeaderHeight);
                y += ApprovalHeaderHeight + 6;

                var count = state.Approvals.Count;
                layout.ApprovalContentHeight = count * CardHeight + Math.Max(0, count - 1) * CardGap;
                var listTop = y;
                var maxList = heightCap - listTop - 12 - recentBlockHeight;
                if (maxList < CardHeight) maxList = CardHeight;
                var listHeight = Math.Min(layout.ApprovalContentHeight, maxList);
                layout.ApprovalListRect = new Rectangle(pad, listTop, contentWidth, listHeight);
                y += listHeight;
            }

            if (layout.HasNotice || layout.HasApprovals) y += 12;

            layout.RecentHeaderRect = new Rectangle(pad, y, contentWidth, ApprovalHeaderHeight);
            y += ApprovalHeaderHeight + 4;
            layout.RecentListRect = new Rectangle(pad, y, contentWidth, RecentListHeight);
            y += RecentListHeight;
            y += 10;
            layout.FooterRect = new Rectangle(pad, y, contentWidth, FooterHeight);
            y += FooterHeight + 14;
            layout.Height = Math.Max(MinHeight, Math.Min(heightCap, y));

            var footerY = layout.FooterRect.Top;
            layout.ReconnectRect = new Rectangle(pad, footerY, FlickFonts.TextWidth(NativeText.Reconnect, FlickFonts.Link) + 10, FooterHeight);
            layout.AboutRect = new Rectangle(
                layout.ReconnectRect.Right + 8,
                footerY,
                FlickFonts.TextWidth(NativeText.About, FlickFonts.Link) + 10,
                FooterHeight);
            var hideText = state.Managed ? NativeText.HideIcon : NativeText.Quit;
            var hideWidth = FlickFonts.TextWidth(hideText, FlickFonts.Link) + 10;
            layout.HideRect = new Rectangle(width - pad - hideWidth, footerY, hideWidth, FooterHeight);

            var refreshWidth = FlickFonts.TextWidth(NativeText.Refresh, FlickFonts.Link) + 10;
            layout.RecentRefreshRect = new Rectangle(width - pad - refreshWidth, layout.RecentHeaderRect.Top, refreshWidth, ApprovalHeaderHeight);

            if (state.Recent == null || state.Recent.Count == 0)
            {
                layout.RecentContentHeight = 0;
            }
            else
            {
                layout.RecentContentHeight = state.Recent.Count * RecentRowHeight
                    + Math.Max(0, state.Recent.Count - 1) * RecentRowGap;
            }
            return layout;
        }
    }
}
