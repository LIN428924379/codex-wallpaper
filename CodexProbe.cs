using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace CodexWallpaper
{
    // Diagnostic entry point (--probe): captures the Codex window at its native opacity, reports
    // the dominant colours and writes the capture to disk, so a colour-key guess can be checked
    // against the real pixels instead of being guessed from a blended screenshot.
    internal static class CodexProbe
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        private const uint RenderFullContent = 0x00000002;

        // Captures the composited desktop. Unlike PrintWindow this includes the desktop behind
        // translucent windows, so it is the only way to see what a layered Codex actually looks like.
        // Verifies whether a scene frame can be captured by lifting the window for a moment.
        internal static string FreezeTest(string outputPath)
        {
            IntPtr scene = NativeWindows.FindSceneWindow();
            if (scene == IntPtr.Zero)
                return "no-scene-window";

            NativeWindows.Bounds bounds;
            if (!NativeWindows.GetWindowBounds(scene, out bounds) || bounds.Width < 8 || bounds.Height < 8)
                return "no-window-rect";

            NativeWindows.SetTemporaryTopMost(scene, true);
            try
            {
                System.Threading.Thread.Sleep(150);
                using (var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
                {
                    using (var graphics = Graphics.FromImage(bitmap))
                        graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, new Size(bounds.Width, bounds.Height));
                    bitmap.Save(outputPath, ImageFormat.Png);
                    int colors = CountBitmapColors(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height), 2);
                    return "ok " + bitmap.Width + "x" + bitmap.Height + " colors=" + colors;
                }
            }
            finally
            {
                NativeWindows.SetTemporaryTopMost(scene, false);
            }
        }

        // Grabs the scene window's current frame. If PrintWindow can read a D3D surface here, pausing
        // can show this still frame instead of hiding the wallpaper entirely.
        internal static string GrabScene(string outputPath)
        {
            IntPtr scene = NativeWindows.FindSceneWindow();
            if (scene == IntPtr.Zero)
                return "no-scene-window";

            NativeWindows.Bounds bounds;
            if (!NativeWindows.GetWindowBounds(scene, out bounds) || bounds.Width < 8 || bounds.Height < 8)
                return "no-window-rect";

            using (var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    IntPtr hdc = graphics.GetHdc();
                    bool ok;
                    try { ok = PrintWindow(scene, hdc, RenderFullContent); }
                    finally { graphics.ReleaseHdc(hdc); }
                    if (!ok)
                        return "printwindow-failed";
                }
                bitmap.Save(outputPath, ImageFormat.Png);
                int colors = CountBitmapColors(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height), 2);
                return "ok " + bitmap.Width + "x" + bitmap.Height + " colors=" + colors +
                    " title=" + NativeWindows.GetWindowTitle(scene);
            }
        }

        internal static void CaptureScreen(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Rectangle bounds = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            using (var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                    graphics.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size);
                bitmap.Save(path, ImageFormat.Png);
            }
        }

        internal static void Run(string outputDirectory)
        {
            Directory.CreateDirectory(outputDirectory);
            var report = new StringBuilder();

            bool seen;
            IntPtr hwnd = NativeWindows.FindVisibleCodexWindow(out seen);
            report.AppendLine("codexWindowSeen=" + seen);
            if (hwnd != IntPtr.Zero)
            {
                report.Append(NativeWindows.DescribeOpacity(hwnd));
                report.AppendLine(NativeWindows.DescribeMenu(hwnd));
            }

            NativeWindows.Bounds bounds;
            int cornerDiameter;
            if (hwnd == IntPtr.Zero || !NativeWindows.TryGetBackdropBounds(hwnd, out bounds, out cornerDiameter))
            {
                IntPtr any = NativeWindows.FindAnyCodexWindow();
                if (any != IntPtr.Zero)
                    report.Append(NativeWindows.DescribeMainWindow(any));
                report.AppendLine("result=no-capturable-window");
                File.WriteAllText(Path.Combine(outputDirectory, "probe.txt"), report.ToString());
                return;
            }

            report.AppendLine(String.Format(CultureInfo.InvariantCulture, "size={0}x{1} corner={2}",
                bounds.Width, bounds.Height, cornerDiameter));

            using (var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    IntPtr hdc = graphics.GetHdc();
                    try
                    {
                        var stopwatch = Stopwatch.StartNew();
                        if (!PrintWindow(hwnd, hdc, RenderFullContent))
                            report.AppendLine("printWindow=false");
                        stopwatch.Stop();
                        report.AppendLine("printWindowMs=" + stopwatch.ElapsedMilliseconds);
                    }
                    finally { graphics.ReleaseHdc(hdc); }
                }

                string imagePath = Path.Combine(outputDirectory, "codex-native.png");
                bitmap.Save(imagePath, ImageFormat.Png);
                report.AppendLine("capture=" + imagePath);
                AppendHistogram(bitmap, report);

                // Same patch of pixels as the runtime check, but taken from Codex's own rendering so
                // the number does not move when the wallpaper strength changes.
                int sampleWidth = Math.Min(360, bitmap.Width);
                int sampleHeight = Math.Min(270, bitmap.Height);
                int nativeX = (bitmap.Width - sampleWidth) / 2;
                int nativeY = (bitmap.Height - sampleHeight) / 2;
                report.AppendLine("nativeCentralColors=" + CountBitmapColors(bitmap,
                    new Rectangle(nativeX, nativeY, sampleWidth, sampleHeight)));

                // Wider patch: a picture fills most of the content area, so sampling a large region
                // averages out flat corners and makes sparse artwork far easier to tell from a UI.
                int wideX = bitmap.Width * 22 / 100;
                int wideY = bitmap.Height * 22 / 100;
                var wideRegion = new Rectangle(wideX, wideY, bitmap.Width * 56 / 100, bitmap.Height * 56 / 100);
                report.AppendLine("nativeWideColors=" + CountBitmapColors(bitmap, wideRegion));
                report.AppendLine("nativeWideColorsSampled=" + CountBitmapColors(bitmap, wideRegion, 2));
            }

            // Sample the middle of the window, which is where an image preview actually appears.
            int centerX = bounds.Left + bounds.Width / 2;
            int centerY = bounds.Top + bounds.Height / 2;
            var region = new Rectangle(centerX - 180, centerY - 135, 360, 270);
            report.AppendLine("centralColors=" + CountColors(region));

            File.WriteAllText(Path.Combine(outputDirectory, "probe.txt"), report.ToString());
        }

        // Lists every Codex window and its menu bar, used to decide how an image preview can be
        // detected without inspecting pixels.
        internal static void DumpMenus(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string[] lines = NativeWindows.DescribeCodexMenus();
            var report = new StringBuilder();
            report.AppendLine("codexWindows=" + lines.Length);
            foreach (string line in lines)
                report.AppendLine(line);
            File.WriteAllText(path, report.ToString());
        }

        // Reads the same centre patch straight from Codex's own rendering. Because PrintWindow
        // ignores the window's alpha, the result stays put when the wallpaper strength changes,
        // which is what stops the detector from feeding back into its own input.
        internal static int MeasureNativeColors(IntPtr hwnd, int width, int height)
        {
            if (captureBuffer == null || captureWidth != width || captureHeight != height)
            {
                if (captureBuffer != null)
                    captureBuffer.Dispose();
                captureBuffer = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                captureWidth = width;
                captureHeight = height;
            }

            using (var graphics = Graphics.FromImage(captureBuffer))
            {
                IntPtr hdc = graphics.GetHdc();
                try
                {
                    if (!PrintWindow(hwnd, hdc, RenderFullContent))
                        return -1;
                }
                finally { graphics.ReleaseHdc(hdc); }
            }

            // The middle 56% of the window holds the whole content area. Sampling a large patch
            // averages out flat corners, which is what made sparse artwork slip under the old
            // small-sample threshold. Every other pixel is enough and cuts the cost by four.
            int x = captureWidth * 22 / 100;
            int y = captureHeight * 22 / 100;
            int width2 = captureWidth * 56 / 100;
            int height2 = captureHeight * 56 / 100;
            int colors = CountBitmapColors(captureBuffer, new Rectangle(x, y, width2, height2), 2);

            // Reported per ten thousand sampled pixels, not as a raw count: going full screen doubles
            // the sampled area and would otherwise double the count and fake an image preview.
            long sampled = (long)Math.Max(1, width2 / 2) * Math.Max(1, height2 / 2);
            return (int)(colors * 10000L / Math.Max(1, sampled));
        }

        // Per-thread so the background sampler and the --probe path never share a locked bitmap.
        [ThreadStatic] private static Bitmap captureBuffer;
        [ThreadStatic] private static int captureWidth;
        [ThreadStatic] private static int captureHeight;

        // Counts distinct colours inside a screen region. A flat UI collapses into a few dozen
        // shades; a photo or illustration spreads over thousands. Used to tell the two apart.
        internal static int CountColors(Rectangle region)
        {
            using (var bitmap = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                    graphics.CopyFromScreen(region.X, region.Y, 0, 0, region.Size);
                return CountBitmapColors(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
            }
        }

        private static int CountBitmapColors(Bitmap bitmap, Rectangle region, int step)
        {
            var colors = new HashSet<int>();
            BitmapData data = bitmap.LockBits(region, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                int length = Math.Abs(stride) * data.Height;
                var buffer = new byte[length];
                Marshal.Copy(data.Scan0, buffer, 0, length);
                for (int y = 0; y < data.Height; y += step)
                {
                    int row = y * stride;
                    for (int x = 0; x < data.Width; x += step)
                    {
                        int offset = row + x * 4;
                        colors.Add((buffer[offset + 2] << 16) | (buffer[offset + 1] << 8) | buffer[offset]);
                    }
                }
            }
            finally { bitmap.UnlockBits(data); }
            return colors.Count;
        }

        private static int CountBitmapColors(Bitmap bitmap, Rectangle region)
        {
            return CountBitmapColors(bitmap, region, 1);
        }

        private static void AppendHistogram(Bitmap bitmap, StringBuilder report)
        {
            var counts = new Dictionary<int, int>();
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                int length = Math.Abs(stride) * bitmap.Height;
                var buffer = new byte[length];
                Marshal.Copy(data.Scan0, buffer, 0, length);

                int total = 0;
                for (int y = 0; y < bitmap.Height; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < bitmap.Width; x++)
                    {
                        int offset = row + x * 4;
                        // Store as 0xRRGGBB regardless of the BGRA byte order in memory.
                        int color = (buffer[offset + 2] << 16) | (buffer[offset + 1] << 8) | buffer[offset];
                        int count;
                        counts.TryGetValue(color, out count);
                        counts[color] = count + 1;
                        total++;
                    }
                }

                report.AppendLine("pixels=" + total);
                report.AppendLine("distinctColors=" + counts.Count);

                var sorted = new List<KeyValuePair<int, int>>(counts);
                sorted.Sort(delegate(KeyValuePair<int, int> left, KeyValuePair<int, int> right)
                {
                    return right.Value.CompareTo(left.Value);
                });

                int shown = Math.Min(12, sorted.Count);
                for (int i = 0; i < shown; i++)
                {
                    int color = sorted[i].Key;
                    double percent = 100.0 * sorted[i].Value / total;
                    report.AppendLine(String.Format(CultureInfo.InvariantCulture, "  #{0:X2}{1:X2}{2:X2}  {3:0.00}%  ({4} px)",
                        (color >> 16) & 0xFF, (color >> 8) & 0xFF, color & 0xFF, percent, sorted[i].Value));
                }
            }
            finally { bitmap.UnlockBits(data); }
        }
    }
}
