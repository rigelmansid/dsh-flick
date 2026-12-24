using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DSHFlick
{
    /// <summary>
    /// Borderless, topmost, non-activating popup that hangs near the Windows
    /// notification area. It deliberately does not take foreground focus; the
    /// app the user is working in stays active while they click Allow/Reject.
    /// </summary>
    internal sealed class PanelForm : Form
    {
        private readonly PanelCanvas _canvas;

        public event Action OpenDesktopRequested;
        public event Action NewSessionRequested;
        public event Action<string> OpenRecentRequested;
        public event Action<ApprovalItem, bool> ApprovalAnswerRequested;
        public event Action<ApprovalItem> ApprovalDetailsRequested;
        public event Action ReconnectRequested;
        public event Action AboutRequested;
        public event Action HideRequested;
        public event Action ToggleHotkey;

        public PanelForm()
        {
            Text = "DSH Flick";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = FlickTheme.Current.WindowBg;
            ClientSize = new Size(FlickLayout.DefaultWidth, FlickLayout.MinHeight);

            var callbacks = new PanelCallbacks
            {
                OpenDesktop = () => { var h = OpenDesktopRequested; if (h != null) h(); },
                NewSession = () => { var h = NewSessionRequested; if (h != null) h(); },
                OpenRecent = id => { var h = OpenRecentRequested; if (h != null) h(id); },
                AnswerApproval = (item, allow) => { var h = ApprovalAnswerRequested; if (h != null) h(item, allow); },
                ApprovalDetails = item => { var h = ApprovalDetailsRequested; if (h != null) h(item); },
                Reconnect = () => { var h = ReconnectRequested; if (h != null) h(); },
                About = () => { var h = AboutRequested; if (h != null) h(); },
                Hide = () => { var h = HideRequested; if (h != null) h(); },
            };
            _canvas = new PanelCanvas(callbacks)
            {
                Dock = DockStyle.Fill,
            };
            Controls.Add(_canvas);
            ApplyRoundedRegion();

            // Create the window handle now: hotkey registration and the context's
            // cross-thread BeginInvoke both need it before the first Show.
            var handle = Handle;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        public void SetModel(PanelViewState state)
        {
            if (IsDisposed) return;
            _canvas.SetModel(state);
            ApplyCanvasHeight();
        }

        public void SetMaxHeight(int maxHeight)
        {
            _canvas.MaxHeight = Math.Min(FlickLayout.MaxHeight, Math.Max(400, maxHeight));
            ApplyCanvasHeight();
        }

        private void ApplyCanvasHeight()
        {
            var layout = _canvas.CurrentLayout;
            if (layout == null) return;
            var desiredHeight = layout.Height;
            if (ClientSize.Height == desiredHeight) return;
            var bottom = Bottom;
            var right = Right;
            ClientSize = new Size(FlickLayout.DefaultWidth, desiredHeight);
            if (Visible)
            {
                Location = new Point(right - Width, bottom - Height);
            }
            ApplyRoundedRegion();
        }

        public void ShowAt(Point location)
        {
            Location = location;
            Show();
            try
            {
                NativeMethods.SetWindowPos(
                    Handle,
                    NativeMethods.HWND_TOPMOST,
                    location.X,
                    location.Y,
                    Width,
                    Height,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            }
            catch
            {
                // Show() has already made the window visible.
            }
        }

        public void HidePanel()
        {
            if (Visible) Hide();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRoundedRegion();
        }

        private void ApplyRoundedRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (var path = FlickDraw.RoundRect(new RectangleF(0, 0, Width, Height), 12f))
            {
                var old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                var h = ToggleHotkey;
                if (h != null) h();
                return;
            }
            base.WndProc(ref m);
        }
    }
}
