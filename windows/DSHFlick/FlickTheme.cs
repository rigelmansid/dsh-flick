using System;
using System.Drawing;
using System.Windows.Forms;

namespace DSHFlick
{
    internal static class FlickFonts
    {
        private static readonly string Family = NativeText.IsChinese ? "Microsoft YaHei UI" : "Segoe UI";

        private static Font Make(float size, FontStyle style = FontStyle.Regular)
        {
            try
            {
                return new Font(Family, size, style, GraphicsUnit.Pixel);
            }
            catch
            {
                return new Font(SystemFonts.MessageBoxFont.FontFamily, size, style, GraphicsUnit.Pixel);
            }
        }

        public static readonly Font Title = Make(13.5f, FontStyle.Bold);
        public static readonly Font Section = Make(11f, FontStyle.Bold);
        public static readonly Font Body = Make(10.5f);
        public static readonly Font Button = Make(11.5f, FontStyle.Bold);
        public static readonly Font Small = Make(9.5f);
        public static readonly Font SmallBold = Make(10f, FontStyle.Bold);
        public static readonly Font Tiny = Make(8.5f);
        public static readonly Font TinyBold = Make(8.5f, FontStyle.Bold);
        public static readonly Font Link = Make(10.5f);
        public static readonly Font Badge = Make(9f, FontStyle.Bold);
        public static readonly Font Chevron = Make(13f);

        public const TextFormatFlags BaseFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        public const TextFormatFlags SingleLine = BaseFlags | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        public const TextFormatFlags Ellipsis = SingleLine | TextFormatFlags.EndEllipsis;

        public static int TextWidth(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), SingleLine).Width;
        }

        public static int LineHeight(Font font)
        {
            return Math.Max(1, TextRenderer.MeasureText("Ag", font, new Size(int.MaxValue, int.MaxValue), BaseFlags).Height);
        }

        public static string FitSingleLine(string text, Font font, int width)
        {
            if (string.IsNullOrEmpty(text) || TextWidth(text, font) <= width) return text ?? "";
            var low = 0;
            var high = text.Length;
            while (low < high)
            {
                var mid = (low + high + 1) / 2;
                var candidate = text.Substring(0, mid).TrimEnd() + "…";
                if (TextWidth(candidate, font) <= width) low = mid;
                else high = mid - 1;
            }
            return low <= 0 ? "…" : text.Substring(0, low).TrimEnd() + "…";
        }

        public static int MeasureWrappedHeight(string text, Font font, int width, int maxHeight)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return TextRenderer.MeasureText(
                text,
                font,
                new Size(width, maxHeight),
                BaseFlags | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
        }

        /// <summary>Clips a paragraph to a line budget and appends an ellipsis when needed.</summary>
        public static string FitMultiline(string text, Font font, int width, int maxHeight)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var flags = BaseFlags | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
            var size = TextRenderer.MeasureText(text, font, new Size(width, int.MaxValue), flags);
            if (size.Height <= maxHeight) return text;
            var low = 0;
            var high = text.Length;
            while (low < high)
            {
                var mid = (low + high + 1) / 2;
                var candidate = text.Substring(0, mid).TrimEnd() + "…";
                var candidateSize = TextRenderer.MeasureText(candidate, font, new Size(width, int.MaxValue), flags);
                if (candidateSize.Height <= maxHeight) low = mid;
                else high = mid - 1;
            }
            if (low <= 0) return "…";
            return text.Substring(0, low).TrimEnd() + "…";
        }
    }

    internal sealed class FlickTheme
    {
        public Color WindowBg;
        public Color Text;
        public Color Secondary;
        public Color Muted;
        public Color Border;
        public Color Accent;
        public Color AccentHover;
        public Color AccentText;
        public Color SecondaryButtonBg;
        public Color SecondaryButtonBorder;
        public Color SecondaryButtonHover;
        public Color RowBg;
        public Color RowHover;
        public Color ApprovalBg;
        public Color ApprovalBorder;
        public Color Orange;
        public Color Green;
        public Color Red;
        public Color NoticeProgressBg;
        public Color NoticeSuccessBg;
        public Color NoticeErrorBg;

        public static FlickTheme Current = Detect();

        private static FlickTheme Detect()
        {
            var dark = false;
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        var value = key.GetValue("AppsUseLightTheme");
                        if (value is int && (int)value == 0) dark = true;
                    }
                }
            }
            catch
            {
                // Default to the light theme when the setting cannot be read.
            }
            return dark ? Dark() : Light();
        }

        public static FlickTheme Refresh()
        {
            Current = Detect();
            return Current;
        }

        private static FlickTheme Light()
        {
            return new FlickTheme
            {
                WindowBg = Color.FromArgb(250, 251, 253),
                Text = Color.FromArgb(24, 29, 39),
                Secondary = Color.FromArgb(92, 102, 119),
                Muted = Color.FromArgb(146, 155, 171),
                Border = Color.FromArgb(223, 228, 237),
                Accent = Color.FromArgb(31, 111, 235),
                AccentHover = Color.FromArgb(21, 91, 202),
                AccentText = Color.White,
                SecondaryButtonBg = Color.FromArgb(241, 244, 249),
                SecondaryButtonBorder = Color.FromArgb(215, 222, 234),
                SecondaryButtonHover = Color.FromArgb(230, 237, 248),
                RowBg = Color.FromArgb(243, 246, 250),
                RowHover = Color.FromArgb(235, 241, 250),
                ApprovalBg = Color.FromArgb(255, 248, 237),
                ApprovalBorder = Color.FromArgb(243, 212, 168),
                Orange = Color.FromArgb(199, 104, 8),
                Green = Color.FromArgb(22, 163, 74),
                Red = Color.FromArgb(220, 38, 38),
                NoticeProgressBg = Color.FromArgb(255, 246, 226),
                NoticeSuccessBg = Color.FromArgb(233, 251, 241),
                NoticeErrorBg = Color.FromArgb(254, 238, 238),
            };
        }

        private static FlickTheme Dark()
        {
            return new FlickTheme
            {
                WindowBg = Color.FromArgb(29, 31, 36),
                Text = Color.FromArgb(243, 244, 246),
                Secondary = Color.FromArgb(169, 178, 192),
                Muted = Color.FromArgb(113, 123, 140),
                Border = Color.FromArgb(55, 62, 74),
                Accent = Color.FromArgb(63, 132, 246),
                AccentHover = Color.FromArgb(93, 153, 255),
                AccentText = Color.White,
                SecondaryButtonBg = Color.FromArgb(41, 45, 53),
                SecondaryButtonBorder = Color.FromArgb(65, 72, 86),
                SecondaryButtonHover = Color.FromArgb(53, 60, 72),
                RowBg = Color.FromArgb(37, 41, 48),
                RowHover = Color.FromArgb(47, 53, 64),
                ApprovalBg = Color.FromArgb(51, 43, 29),
                ApprovalBorder = Color.FromArgb(110, 78, 38),
                Orange = Color.FromArgb(247, 165, 38),
                Green = Color.FromArgb(52, 211, 153),
                Red = Color.FromArgb(248, 113, 113),
                NoticeProgressBg = Color.FromArgb(64, 50, 22),
                NoticeSuccessBg = Color.FromArgb(25, 57, 46),
                NoticeErrorBg = Color.FromArgb(66, 35, 35),
            };
        }

        public Color NoticeBg(NoticeKind kind)
        {
            if (kind == NoticeKind.Success) return NoticeSuccessBg;
            if (kind == NoticeKind.Error) return NoticeErrorBg;
            return NoticeProgressBg;
        }

        public Color NoticeText(NoticeKind kind)
        {
            if (kind == NoticeKind.Success) return Green;
            if (kind == NoticeKind.Error) return Red;
            return Orange;
        }
    }
}
