using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace DSHFlick
{
    /// <summary>
    /// Owns the original DSH Flick artwork for the taskbar notification area and
    /// draws the red pending-count badge. The ICO is embedded so the executable
    /// remains a single file.
    /// </summary>
    internal static class TrayIcons
    {
        private const string ResourceName = "DSHFlick.Assets.DSHFlick.ico";
        private static readonly Dictionary<int, Icon> Cache = new Dictionary<int, Icon>();
        private static byte[] _icoBytes;

        private static byte[] IcoBytes
        {
            get
            {
                if (_icoBytes != null) return _icoBytes;
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
                {
                    if (stream == null) return null;
                    using (var copy = new MemoryStream())
                    {
                        stream.CopyTo(copy);
                        _icoBytes = copy.ToArray();
                    }
                }
                return _icoBytes;
            }
        }

        public static Bitmap GetBaseBitmap(int size)
        {
            var bytes = IcoBytes;
            if (bytes != null)
            {
                try
                {
                    using (var stream = new MemoryStream(bytes))
                    using (var icon = new Icon(stream, size, size))
                    {
                        return icon.ToBitmap();
                    }
                }
                catch
                {
                    // Fall through to the system icon.
                }
            }
            using (var fallback = new Icon(SystemIcons.Application, size, size))
            {
                return fallback.ToBitmap();
            }
        }

        public static Icon Get(int count)
        {
            if (count < 0) count = 0;
            if (count > 999) count = 999;
            lock (Cache)
            {
                Icon cached;
                if (Cache.TryGetValue(count, out cached)) return cached;
                var icon = Build(count);
                Cache[count] = icon;
                return icon;
            }
        }

        private static Icon Build(int count)
        {
            var size = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    using (var baseBitmap = GetBaseBitmap(size))
                    {
                        g.DrawImage(baseBitmap, new Rectangle(0, 0, size, size));
                    }

                    if (count > 0)
                    {
                        var diameter = Math.Max(8f, size * 0.56f);
                        var badge = new RectangleF(size - diameter + 1f, -1f, diameter, diameter);
                        using (var fill = new SolidBrush(Color.FromArgb(238, 38, 42)))
                        using (var border = new Pen(Color.White, Math.Max(1f, size * 0.06f)))
                        {
                            g.FillEllipse(fill, badge);
                            g.DrawEllipse(border, badge);
                        }
                        var label = count > 9 ? "9+" : count.ToString();
                        using (var font = new Font("Segoe UI", Math.Max(6f, diameter * 0.56f), FontStyle.Bold, GraphicsUnit.Pixel))
                        using (var white = new SolidBrush(Color.White))
                        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        {
                            g.DrawString(label, font, white, badge, format);
                        }
                    }
                }

                var hIcon = bitmap.GetHicon();
                try
                {
                    using (var temporary = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temporary.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }
    }
}
