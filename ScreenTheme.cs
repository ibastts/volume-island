using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VolumeIsland
{
    public enum Element { Auto, Water, Wind, Fire, Lightning, Earth, Light, Dark, Aurora, Sakura, Cosmos, Dunes, Grove, Lighthouse }

    internal static class ScreenTheme
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);

        [DllImport("gdi32.dll")]
        private static extern int SetStretchBltMode(IntPtr dc, int mode);

        [DllImport("gdi32.dll")]
        private static extern bool StretchBlt(IntPtr dest, int x, int y, int width, int height,
            IntPtr src, int srcX, int srcY, int srcWidth, int srcHeight, uint operation);

        // Take one sparse sample of the primary display, away from the OSD and taskbar.
        public static Element Sample()
        {
            const int cols = 16, rows = 10;
            IntPtr screen = GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) return Element.Water;
            try
            {
                Rectangle bounds = Screen.PrimaryScreen.Bounds;
                bounds.Inflate(-bounds.Width / 10, -bounds.Height / 10);
                using (var colors = new Bitmap(cols, rows))
                {
                    using (Graphics g = Graphics.FromImage(colors))
                    {
                        IntPtr dest = g.GetHdc();
                        try
                        {
                            SetStretchBltMode(dest, 3); // COLORONCOLOR, nearest samples
                            if (!StretchBlt(dest, 0, 0, cols, rows, screen, bounds.X, bounds.Y,
                                bounds.Width, bounds.Height, 0x00CC0020)) return Element.Water;
                        }
                        finally { g.ReleaseHdc(dest); }
                    }
                    return Choose(colors);
                }
            }
            catch (ExternalException) { return Element.Water; }
            finally { ReleaseDC(IntPtr.Zero, screen); }
        }

        internal static Element Choose(Bitmap colors)
        {
            int count = colors.Width * colors.Height;
            int dark = 0, light = 0;
            long brightness = 0;
            var votes = new int[Enum.GetValues(typeof(Element)).Length];
            for (int y = 0; y < colors.Height; y++)
            for (int x = 0; x < colors.Width; x++)
            {
                Color c = colors.GetPixel(x, y);
                int value = Math.Max(c.R, Math.Max(c.G, c.B));
                int chroma = value - Math.Min(c.R, Math.Min(c.G, c.B));
                int luma = (3 * c.R + 6 * c.G + c.B) / 10;
                brightness += luma;

                // Don't mistake vivid blues for black or yellow for a white background.
                if (value < 52 || (luma < 74 && chroma < 34)) { dark++; continue; }
                if (luma >= 216 && chroma < 48) { light++; continue; }
                // Slate skies are less saturated than the other colored themes.
                if (chroma < 12) continue;

                double hue = c.GetHue();
                Element tone;
                if (hue >= 190 && hue < 232 && chroma <= 60 && luma >= 74) tone = Element.Lighthouse;
                else if (chroma < 24) continue;
                else if (hue >= 40 && hue < 68 && value >= 180 && chroma >= 85) tone = Element.Dunes;
                else if (hue >= 88 && hue < 138 && value >= 142) tone = Element.Grove;
                else if ((hue >= 308 && hue < 343) || (hue >= 343 && c.B > 125 && c.B > c.G)) tone = Element.Sakura;
                else if (hue < 14 || hue >= 343) tone = Element.Fire;
                else if (hue < 43 && value >= 200 && chroma >= 155) tone = Element.Fire;
                else if (hue < 78 || (hue < 138 && value < 142)) tone = Element.Earth;
                else if (hue < 158) tone = Element.Wind;
                else if (hue < 180 && c.G >= 90) tone = Element.Aurora;
                else if (hue >= 223 && hue < 264 && value >= 132 && (c.R >= 35 || c.G >= 35)) tone = Element.Cosmos;
                else if (hue < 257) tone = Element.Water;
                else tone = Element.Lightning;
                votes[(int)tone]++;
            }

            if (light * 2 >= count) return Element.Light;
            if (dark * 2 >= count) return Element.Dark;

            // Ignore isolated HUD accents. Use the strongest remaining family of hues.
            int best = 0;
            for (int i = 1; i < votes.Length; i++)
                if (votes[i] > votes[best]) best = i;
            if (votes[best] * 5 >= count) return (Element)best;
            if (brightness >= 214 * count) return Element.Light;
            return brightness < 88 * count ? Element.Dark : Element.Wind;
        }
    }
}
