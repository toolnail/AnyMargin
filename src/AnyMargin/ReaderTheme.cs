using System;
using System.Runtime.InteropServices;

namespace AnyMargin
{
    internal static class ReaderTheme
    {
        private static readonly double[] Columns = { .14, .27, .40, .53, .66, .79, .90 };
        private static readonly int[] Rows = { 18, 38, 59 };
        private const uint InvalidColor = 0xffffffff;
        [DllImport("user32")] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32")] private static extern uint GetPixel(IntPtr dc, int x, int y);

        internal static bool? Sample(ReaderWindow reader)
        {
            if (reader?.IsForeground != true || Native.IsIconic(reader.Handle) ||
                !Native.GetVisibleBounds(reader.Handle, out var bounds)) return null;

            double scale = Math.Max(96, Native.GetDpiForWindow(reader.Handle)) / 96d;
            if (bounds.Width < 240 * scale || bounds.Height < 135 * scale) return null;
            var dc = GetDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return null;
            try
            {
                int dark = 0, light = 0;
                foreach (int offset in Rows)
                {
                    int y = bounds.Top + (int)Math.Round(offset * scale);
                    foreach (double proportion in Columns)
                    {
                        int x = bounds.Left + (int)Math.Round(bounds.Width * proportion);
                        IntPtr surface = Native.WindowFromPoint(new Native.Point { X = x, Y = y });
                        if (Native.GetAncestor(surface, 2) != reader.Handle) continue;
                        int vote = ChromeVote(GetPixel(dc, x, y));
                        int weight = offset == Rows[0] ? 1 : 2; // The toolbar matters more than system title-bar chrome.
                        if (vote < 0) dark += weight;
                        if (vote > 0) light += weight;
                    }
                }
                return reader.IsForeground ? Decide(dark, light) : null;
            }
            finally { ReleaseDC(IntPtr.Zero, dc); }
        }

        internal static int ChromeVote(uint color)
        {
            if (color == InvalidColor) return 0;
            int red = (int)(color & 255), green = (int)((color >> 8) & 255), blue = (int)((color >> 16) & 255);
            int max = Math.Max(red, Math.Max(green, blue));
            int min = Math.Min(red, Math.Min(green, blue));
            if (max - min > 75) return 0; // Avoid counting accent-colored commands as theme chrome.
            int brightness = (red * 2 + green * 6 + blue) / 9;
            if (brightness <= 91) return -1;
            if (brightness >= 162) return 1;
            return 0;
        }

        internal static bool? Decide(int dark, int light)
        {
            if (dark + light < 10 || Math.Max(dark, light) * 5 < (dark + light) * 3) return null;
            return dark > light;
        }
    }
}
