using System;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace CodexWallpaper
{
    internal sealed class BackdropShade : IDisposable
    {
        private readonly HwndSource window;
        private readonly Grid surface = new Grid();
        private const double MaximumTransparency = 44;
        private byte appliedShade;

        internal IntPtr Handle { get { return window.Handle; } }

        internal BackdropShade()
        {
            var parameters = new HwndSourceParameters("Codex Wallpaper Shade", 640, 360)
            {
                WindowStyle = unchecked((int)0x80000000),
                ExtendedWindowStyle = 0x080000A0,
                UsesPerPixelOpacity = true
            };
            window = new HwndSource(parameters) { RootVisual = surface };
        }

        internal static byte ForegroundOpacity(double strength)
        {
            double transparency = Math.Min(strength, WallpaperSettings.DefaultStrength) +
                (MaximumTransparency - WallpaperSettings.DefaultStrength) * HighStrengthRatio(strength);
            return (byte)Math.Round(255 * (1 - transparency / 100));
        }

        private static double HighStrengthRatio(double strength)
        {
            return Math.Max(0, Math.Min(1, (strength - WallpaperSettings.DefaultStrength) /
                (WallpaperSettings.MaximumStrength - WallpaperSettings.DefaultStrength)));
        }

        internal void SetStrength(double strength)
        {
            byte alpha = (byte)Math.Round(255 * strength);
            if (alpha == appliedShade)
                return;
            var brush = new SolidColorBrush(Color.FromArgb(alpha, 0, 0, 0));
            brush.Freeze();
            surface.Background = brush;
            appliedShade = alpha;
        }

        public void Dispose() { window.Dispose(); }
    }
}
