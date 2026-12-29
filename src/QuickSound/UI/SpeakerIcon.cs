using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace QuickSound.UI
{
    /// <summary>The loudspeaker of Windows, in bright yellow: one to three waves, or a cross when the sound is off.</summary>
    internal static class SpeakerIcon
    {
        public static int Waves(int percent) => percent <= 0 ? 0 : percent < 34 ? 1 : percent < 67 ? 2 : 3;

        /// <param name="waves">0 to 3, or -1 for the cross.</param>
        public static void Draw(Graphics g, RectangleF area, int waves, Color color)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TranslateTransform(area.X, area.Y);
            g.ScaleTransform(area.Width / 16, area.Height / 16);
            using (var brush = new SolidBrush(color))
            using (var pen = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.FillPolygon(brush, new[] { P(0.5f, 5.5f), P(3.5f, 5.5f), P(7.5f, 2), P(7.5f, 14), P(3.5f, 10.5f), P(0.5f, 10.5f) });
                if (waves < 0)
                {
                    g.DrawLine(pen, 10, 5.7f, 14.6f, 10.3f);
                    g.DrawLine(pen, 14.6f, 5.7f, 10, 10.3f);
                }
                for (int i = 0; i < waves; i++)
                {
                    float radius = 2.6f + 2.5f * i;
                    g.DrawArc(pen, 7.3f - radius, 8 - radius, 2 * radius, 2 * radius, -42, 84);
                }
            }
            g.Restore(state);
        }

        private static PointF P(float x, float y) => new PointF(x, y);

        public static Icon Create(int size, int waves, Color color)
        {
            using (var picture = new Bitmap(size, size))
            {
                using (var g = Graphics.FromImage(picture)) Draw(g, new RectangleF(0, 0, size, size), waves, color);
                IntPtr handle = picture.GetHicon();
                try
                {
                    using (var icon = Icon.FromHandle(handle)) return (Icon)icon.Clone();
                }
                finally { DestroyIcon(handle); }
            }
        }

        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr handle);
    }
}
