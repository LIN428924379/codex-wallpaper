using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace CodexWallpaper
{
    internal static class NativeWindows
    {
        private const int ExtendedStyle = -20;
        private const int WindowStyle = -16;
        private const long ResizableFrame = 0x00040000;
        private const long MinimizeOrMaximizeBox = 0x00030000;
        private const long Layered = 0x00080000;
        private const long ToolWindow = 0x00000080;
        private const long AppWindow = 0x00040000;
        private const long NoActivate = 0x08000000;
        private const uint Alpha = 0x00000002;
        private const uint ColorKey = 0x00000001;
        private const uint CloseMessage = 0x0010;
        // Every window ScenePlayer opens is titled "Codex Wallpaper <guid>".
        private const string SceneWindowPrefix = "Codex Wallpaper ";
        // ForegroundOpacity() maps the strength range to alpha 143..235, so a recovered
        // window outside this band was made translucent by something other than this tool.
        private const int MinimumOwnedAlpha = 100;
        private const int MaximumOwnedAlpha = 240;
        private const uint PositionNoActivate = 0x0010;
        private const uint PositionShow = 0x0040;
        private const uint PositionNoOwnerZOrder = 0x0200;
        private const uint Redraw = 0x0001 | 0x0080 | 0x0400;
        private const uint ForegroundChanged = 0x0003;
        private const uint LocationChanged = 0x800B;
        private const int ExtendedFrameBounds = 9;
        private const int CloakedWindow = 14;
        private const int WindowCornerPreference = 33;

        [StructLayout(LayoutKind.Sequential)]
        internal struct Bounds
        {
            internal int Left, Top, Right, Bottom;
            internal int Width { get { return Right - Left; } }
            internal int Height { get { return Bottom - Top; } }

            internal bool Matches(Bounds other)
            {
                return Left == other.Left && Top == other.Top && Right == other.Right && Bottom == other.Bottom;
            }
        }

        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")] private static extern IntPtr GetMenu(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern int GetMenuItemCount(IntPtr menu);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetMenuString(IntPtr menu, uint item, StringBuilder text, int maxCount, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int maxCount);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Bounds bounds);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint direction);
        [DllImport("user32.dll")] private static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, uint flags);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)] private static extern IntPtr GetStyle(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] private static extern IntPtr SetStyle(IntPtr hwnd, int index, IntPtr style);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte opacity, uint flags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool GetLayeredWindowAttributes(IntPtr hwnd, out uint key, out byte opacity, out uint flags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
        [DllImport("user32.dll", SetLastError = true)] private static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out Bounds value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
        [DllImport("kernel32.dll")] private static extern void SetLastError(uint error);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        private delegate void WindowEventCallback(IntPtr hook, uint kind, IntPtr hwnd, int objectId, int childId, uint eventThread, uint time);
        private delegate bool EnumWindowCallback(IntPtr window, IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowCallback callback, IntPtr parameter);
        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WindowEventCallback callback, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);

        private static string ProcessPath(IntPtr hwnd)
        {
            uint pid;
            if (GetWindowThreadProcessId(hwnd, out pid) == 0)
                return "";
            IntPtr process = OpenProcess(0x1000, false, pid);
            if (process == IntPtr.Zero)
                return "";
            try
            {
                var path = new StringBuilder(4096);
                int length = path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref length) ? path.ToString() : "";
            }
            finally { CloseHandle(process); }
        }

        internal static bool IsCodex(IntPtr hwnd)
        {
            string path = ProcessPath(hwnd);
            string name = Path.GetFileName(path);
            return String.Equals(name, "Codex.exe", StringComparison.OrdinalIgnoreCase) ||
                (String.Equals(name, "ChatGPT.exe", StringComparison.OrdinalIgnoreCase) &&
                 (path.IndexOf("\\OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                  path.IndexOf("\\OpenAI.Codex-", StringComparison.OrdinalIgnoreCase) >= 0));
        }

        internal static bool IsCodexMainWindow(IntPtr hwnd)
        {
            Bounds bounds;
            int cornerDiameter;
            if (!TryGetBackdropBounds(hwnd, out bounds, out cornerDiameter) || GetWindow(hwnd, 4) != IntPtr.Zero)
                return false;

            // Chromium's tray menu can be a large, unowned top-level window in the same process.
            // Only follow windows with the frame controls of the resizable, normal app window.
            long style = GetStyle(hwnd, WindowStyle).ToInt64();
            long extendedStyle = GetStyle(hwnd, ExtendedStyle).ToInt64();
            bool framed = (style & ResizableFrame) != 0 && (style & MinimizeOrMaximizeBox) != 0;
            // Going full screen drops the maximise box, so accept a borderless surface that covers
            // the whole screen as well; otherwise the tool cannot reattach after a full-screen start.
            bool fullScreen = !framed && IsFullScreen(hwnd);
            return (framed || fullScreen) &&
                (extendedStyle & (ToolWindow | NoActivate)) == 0 && IsCodex(hwnd);
        }

        private static bool IsFullScreen(IntPtr hwnd)
        {
            Bounds bounds;
            if (!GetWindowRect(hwnd, out bounds))
                return false;
            const int virtualScreenWidth = 78;
            const int virtualScreenHeight = 79;
            return bounds.Width >= GetSystemMetrics(virtualScreenWidth) &&
                bounds.Height >= GetSystemMetrics(virtualScreenHeight);
        }

        internal static string FindCodexExecutable(IntPtr hwnd)
        {
            string windowPath = ProcessPath(hwnd);
            if (String.IsNullOrEmpty(windowPath))
                return null;
            string bundled = Path.Combine(Path.GetDirectoryName(windowPath), "resources", "codex.exe");
            return File.Exists(bundled) ? bundled : null;
        }

        internal static IntPtr FindVisibleCodexWindow(out bool codexWindowSeen)
        {
            IntPtr found = IntPtr.Zero;
            bool seen = false;
            EnumWindows(delegate(IntPtr window, IntPtr parameter)
            {
                if (!IsCodex(window))
                    return true;
                seen = true;
                if (!IsCodexMainWindow(window))
                    return true;
                found = window;
                return false;
            }, IntPtr.Zero);
            codexWindowSeen = seen;
            return found;
        }

        // True when the layered style on this window was put there by this tool: either a constant
        // alpha inside our own strength range, or a colour key (only the experimental mode uses one).
        // A layered window of Codex's own making matches neither, so it is left untouched.
        private static bool IsOwnedOpacity(IntPtr hwnd)
        {
            uint key;
            byte opacity;
            uint flags;
            if (!GetLayeredWindowAttributes(hwnd, out key, out opacity, out flags))
                return false;
            if ((flags & ColorKey) != 0)
                return true;
            return (flags & Alpha) != 0 && opacity > MinimumOwnedAlpha && opacity <= MaximumOwnedAlpha;
        }

        // Restores Codex windows left translucent by a previous process that was killed before
        // it could clear the layered style.
        internal static int RecoverOrphanedOpacity()
        {
            int recovered = 0;
            EnumWindows(delegate(IntPtr window, IntPtr parameter)
            {
                if (!IsCodex(window))
                    return true;
                long style = GetStyle(window, ExtendedStyle).ToInt64();
                if ((style & Layered) == 0 || !IsOwnedOpacity(window))
                    return true;

                try
                {
                    ClearOpacity(window, style);
                    recovered++;
                }
                catch (Win32Exception) { }
                return true;
            }, IntPtr.Zero);
            return recovered;
        }

        // Wallpaper Engine keeps its -playInWindow window alive when this process dies without
        // running ScenePlayer.Dispose, which leaves an orphaned scene floating over the desktop.
        // Diagnostic: returns any window belonging to Codex, capturable or not, so the probe can
        // explain exactly which structural test rejected it.
        internal static IntPtr FindAnyCodexWindow()
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr window, IntPtr parameter)
            {
                if (!IsCodex(window))
                    return true;
                var text = new StringBuilder(256);
                GetWindowText(window, text, text.Capacity);
                if (text.Length == 0)
                    return true;
                found = window;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        internal static string DescribeMainWindow(IntPtr hwnd)
        {
            var report = new StringBuilder();
            report.AppendLine("diagnose hwnd=" + hwnd);
            report.AppendLine("visible=" + IsWindowVisible(hwnd) + " iconic=" + IsIconic(hwnd));
            int cloaked;
            int hr = DwmGetWindowAttribute(hwnd, CloakedWindow, out cloaked, sizeof(int));
            report.AppendLine("cloakedHr=" + hr + " cloaked=" + cloaked);
            Bounds bounds;
            int corner;
            bool backdrop = TryGetBackdropBounds(hwnd, out bounds, out corner);
            report.AppendLine("backdrop=" + backdrop + " size=" + bounds.Width + "x" + bounds.Height + " corner=" + corner);
            long style = GetStyle(hwnd, WindowStyle).ToInt64();
            long extended = GetStyle(hwnd, ExtendedStyle).ToInt64();
            report.AppendLine("style=0x" + style.ToString("X8") + " ex=0x" + extended.ToString("X8"));
            report.AppendLine("resizable=" + ((style & ResizableFrame) != 0) + " maximizeBox=" + ((style & MinimizeOrMaximizeBox) != 0));
            report.AppendLine("toolwindow=" + ((extended & ToolWindow) != 0) + " noactivate=" + ((extended & NoActivate) != 0));
            report.AppendLine("owner=" + GetWindow(hwnd, 4) + " fullscreen=" + IsFullScreen(hwnd) + " isCodex=" + IsCodex(hwnd));
            return report.ToString();
        }

        // Finds the scene window this tool launched, so a frame can be grabbed for freezing.
        internal static IntPtr FindSceneWindow()
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr window, IntPtr parameter)
            {
                var text = new StringBuilder(256);
                if (GetWindowText(window, text, text.Capacity) > 0 &&
                    text.ToString().StartsWith(SceneWindowPrefix, StringComparison.Ordinal) &&
                    IsWindowVisible(window))
                {
                    found = window;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        // Temporarily lifts the scene window so a screen grab sees the raw wallpaper instead of the
        // blended result. Used to freeze a frame; the window drops back to its old Z order after.
        internal static bool SetTemporaryTopMost(IntPtr hwnd, bool topMost)
        {
            if (hwnd == IntPtr.Zero)
                return false;
            var after = new IntPtr(topMost ? -1 : -2); // HWND_TOPMOST / HWND_NOTOPMOST
            return SetWindowPos(hwnd, after, 0, 0, 0, 0, PositionNoActivate | 0x0001 | 0x0002);
        }

        // PrintWindow with PW_RENDERFULLCONTENT reads the DWM-redirected surface, which does include
        // a Wallpaper Engine scene once it has rendered its first frames. Verified at ~112k colours.
        internal static bool PrintWindowToDc(IntPtr hwnd, IntPtr hdc)
        {
            return PrintWindow(hwnd, hdc, 2);
        }

        internal static void SetWindowShown(IntPtr hwnd, bool shown)
        {
            if (hwnd != IntPtr.Zero)
                ShowWindow(hwnd, shown ? 5 : 0); // SW_SHOW / SW_HIDE
        }

        internal static string GetWindowTitle(IntPtr hwnd)
        {
            var text = new StringBuilder(256);
            GetWindowText(hwnd, text, text.Capacity);
            return text.ToString();
        }

        internal static bool GetWindowBounds(IntPtr hwnd, out Bounds bounds)
        {
            bounds = new Bounds();
            return GetWindowRect(hwnd, out bounds);
        }

        internal static int CloseOrphanedScenes()
        {
            var targets = new List<IntPtr>();
            EnumWindows(delegate(IntPtr window, IntPtr parameter)
            {
                var text = new StringBuilder(256);
                if (GetWindowText(window, text, text.Capacity) > 0 &&
                    text.ToString().StartsWith(SceneWindowPrefix, StringComparison.Ordinal))
                    targets.Add(window);
                return true;
            }, IntPtr.Zero);

            int closed = 0;
            foreach (IntPtr window in targets)
            {
                if (PostMessage(window, CloseMessage, IntPtr.Zero, IntPtr.Zero))
                    closed++;
            }
            return closed;
        }

        // Brings the Codex window back from the tray/minimised state so its pixels can be sampled.
        internal static int ActivateCodex()
        {
            return ShowCodexWindow(9); // SW_RESTORE
        }

        // Maximises Codex, used to reproduce the window-size change that confused the image detector.
        internal static int MaximizeCodex()
        {
            return ShowCodexWindow(3); // SW_MAXIMIZE
        }

        private static int ShowCodexWindow(int command)
        {
            int activated = 0;
            EnumWindows(delegate(IntPtr window, IntPtr parameter)
            {
                if (!IsCodex(window))
                    return true;
                var title = new StringBuilder(256);
                GetWindowText(window, title, title.Capacity);
                if (title.Length == 0)
                    return true;
                ShowWindow(window, command);
                SetForegroundWindow(window);
                activated++;
                return false;
            }, IntPtr.Zero);
            return activated;
        }

        // Enumerates every top-level Codex window regardless of visibility, so the menu can be read
        // even while the app sits minimised in the tray.
        internal static string[] DescribeCodexMenus()
        {
            var lines = new List<string>();
            EnumWindows(delegate(IntPtr window, IntPtr parameter)
            {
                if (!IsCodex(window))
                    return true;
                var title = new StringBuilder(256);
                GetWindowText(window, title, title.Capacity);
                lines.Add("hwnd=" + window + " visible=" + IsWindowVisible(window) +
                    " title='" + title + "' " + DescribeMenu(window));
                return true;
            }, IntPtr.Zero);
            return lines.ToArray();
        }

        // Codex swaps its menu bar when it switches to an image preview ("图像" appears in front of
        // "文件"). Reads the real HMENU, which costs microseconds and cannot be fooled by pixels.
        internal static string DescribeMenu(IntPtr hwnd)
        {
            IntPtr menu = GetMenu(hwnd);
            if (menu == IntPtr.Zero)
                return "menu=none";
            int count = GetMenuItemCount(menu);
            var report = new StringBuilder("menuItems=" + count);
            for (int index = 0; index < count && index < 8; index++)
            {
                var text = new StringBuilder(64);
                if (GetMenuString(menu, (uint)index, text, text.Capacity, 0x0400) > 0)
                    report.Append(" [" + index + "]" + text);
            }
            return report.ToString();
        }

        // Reports the layered state so a stuck or half-applied window can be diagnosed.
        internal static string DescribeOpacity(IntPtr hwnd)
        {
            var report = new StringBuilder();
            long style = GetStyle(hwnd, ExtendedStyle).ToInt64();
            report.AppendLine("layered=" + ((style & Layered) != 0));
            uint key;
            byte opacity;
            uint flags;
            if (GetLayeredWindowAttributes(hwnd, out key, out opacity, out flags))
                report.AppendLine(String.Format(CultureInfo.InvariantCulture,
                    "key=0x{0:X6} opacity={1} flags={2} owned={3}", key, opacity, flags, IsOwnedOpacity(hwnd)));
            else
                report.AppendLine("attributes=failed err=" + Marshal.GetLastWin32Error());
            return report.ToString();
        }

        private static void ClearOpacity(IntPtr hwnd, long style)
        {
            // Set alpha to opaque first, then remove only the bit this tool added.
            SetLastError(0);
            if (!SetLayeredWindowAttributes(hwnd, 0, 255, Alpha))
                throw new Win32Exception();
            WriteStyle(hwnd, style & ~Layered);
            RedrawWindow(hwnd, IntPtr.Zero, IntPtr.Zero, Redraw);
        }

        internal static IntPtr FindWallpaperWindow(string title)
        {
            IntPtr hwnd = FindWindow(null, title);
            string name = Path.GetFileName(ProcessPath(hwnd));
            return String.Equals(name, "wallpaper32.exe", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(name, "wallpaper64.exe", StringComparison.OrdinalIgnoreCase) ? hwnd : IntPtr.Zero;
        }

        internal static bool TryGetBackdropBounds(IntPtr hwnd, out Bounds bounds, out int cornerDiameter)
        {
            bounds = new Bounds();
            cornerDiameter = 0;
            if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd) || IsIconic(hwnd))
                return false;
            int cloaked;
            if (DwmGetWindowAttribute(hwnd, CloakedWindow, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                return false;
            if (DwmGetWindowAttribute(hwnd, ExtendedFrameBounds, out bounds, Marshal.SizeOf(typeof(Bounds))) != 0)
                return false;
            if (bounds.Width < 280 || bounds.Height < 200)
                return false;

            if (!IsZoomed(hwnd))
            {
                uint dpi = GetDpiForWindow(hwnd);
                double scale = dpi == 0 ? 1 : dpi / 96.0;
                int inset = (int)Math.Ceiling(scale);
                bounds.Left += inset;
                bounds.Top += inset;
                bounds.Right -= inset;
                bounds.Bottom -= inset;

                int preference;
                const int doNotRound = 1;
                const int roundSmall = 3;
                if (DwmGetWindowAttribute(hwnd, WindowCornerPreference, out preference, sizeof(int)) == 0 && preference != doNotRound)
                {
                    int radius = preference == roundSmall ? 4 : 8;
                    cornerDiameter = 2 * Math.Max(0, (int)Math.Ceiling(radius * scale) - inset);
                }
            }
            return true;
        }

        private static long ReadStyle(IntPtr hwnd)
        {
            SetLastError(0);
            IntPtr style = GetStyle(hwnd, ExtendedStyle);
            if (style == IntPtr.Zero && Marshal.GetLastWin32Error() != 0)
                throw new Win32Exception();
            return style.ToInt64();
        }

        private static void WriteStyle(IntPtr hwnd, long style)
        {
            SetLastError(0);
            if (SetStyle(hwnd, ExtendedStyle, new IntPtr(style)) == IntPtr.Zero && Marshal.GetLastWin32Error() != 0)
                throw new Win32Exception();
        }

        internal static void ConfigureUnderlay(IntPtr hwnd)
        {
            WriteStyle(hwnd, (ReadStyle(hwnd) | ToolWindow | NoActivate) & ~AppWindow);
        }

        internal sealed class UnderlayPlacement
        {
            private IntPtr clippedWindow;
            private int width, height, diameter;

            internal void Place(IntPtr underlay, IntPtr target, Bounds bounds, int cornerDiameter)
            {
                if (clippedWindow != underlay || width != bounds.Width || height != bounds.Height || diameter != cornerDiameter)
                {
                    IntPtr region = cornerDiameter == 0 ? CreateRectRgn(0, 0, bounds.Width, bounds.Height) :
                        CreateRoundRectRgn(0, 0, bounds.Width, bounds.Height, cornerDiameter, cornerDiameter);
                    if (region == IntPtr.Zero)
                        throw new InvalidOperationException("无法创建壁纸裁剪区域。");
                    if (SetWindowRgn(underlay, region, true) == 0)
                    {
                        DeleteObject(region);
                        throw new InvalidOperationException("无法裁剪壁纸窗口。");
                    }
                    // Windows owns the region after a successful call.
                    clippedWindow = underlay;
                    width = bounds.Width;
                    height = bounds.Height;
                    diameter = cornerDiameter;
                }

                Bounds current;
                if (IsWindowVisible(underlay) && GetWindow(underlay, 3) == target &&
                    GetWindowRect(underlay, out current) && bounds.Matches(current))
                    return;
                if (!SetWindowPos(underlay, target, bounds.Left, bounds.Top, bounds.Width, bounds.Height,
                                  PositionNoActivate | PositionNoOwnerZOrder | PositionShow))
                    throw new Win32Exception();
            }

            internal void Reset() { clippedWindow = IntPtr.Zero; }
        }

        internal static void Hide(IntPtr hwnd)
        {
            if (IsWindowVisible(hwnd))
                ShowWindow(hwnd, 0);
        }

        internal sealed class WindowEvents : IDisposable
        {
            private readonly WindowEventCallback callback;
            private readonly Action changed;
            private readonly IntPtr foregroundHook;
            private IntPtr locationHook;
            private IntPtr trackedWindow;

            internal WindowEvents(Action changed)
            {
                this.changed = changed;
                callback = Notify;
                // Out-of-context WinEvents are delivered on this thread's message loop.
                foregroundHook = SetWinEventHook(ForegroundChanged, ForegroundChanged, IntPtr.Zero, callback, 0, 0, 0);
            }

            internal void Track(IntPtr window)
            {
                if (trackedWindow == window)
                    return;
                if (locationHook != IntPtr.Zero)
                    UnhookWinEvent(locationHook);
                trackedWindow = window;
                uint pid;
                locationHook = GetWindowThreadProcessId(window, out pid) == 0 ? IntPtr.Zero :
                    SetWinEventHook(LocationChanged, LocationChanged, IntPtr.Zero, callback, pid, 0, 0);
            }

            private void Notify(IntPtr hook, uint kind, IntPtr hwnd, int objectId, int childId, uint eventThread, uint time)
            {
                if (kind == ForegroundChanged || (hwnd == trackedWindow && objectId == 0 && childId == 0))
                    changed();
            }

            public void Dispose()
            {
                Track(IntPtr.Zero);
                if (foregroundHook != IntPtr.Zero)
                    UnhookWinEvent(foregroundHook);
            }
        }

        internal sealed class WindowOpacity
        {
            private IntPtr window;
            private uint pid;
            private byte applied;

            internal bool IsAppliedTo(IntPtr target) { return window == target; }

            private void Attach(IntPtr target)
            {
                if (window == target)
                    return;
                Restore();
                long style = ReadStyle(target);
                if ((style & Layered) != 0)
                {
                    // Leftover opacity from an instance that was killed instead of exiting cleanly.
                    if (!IsOwnedOpacity(target))
                        throw new InvalidOperationException("此 Codex 窗口已使用分层样式，无法叠加壁纸。");
                    ClearOpacity(target, style);
                    style = ReadStyle(target);
                }
                GetWindowThreadProcessId(target, out pid);
                WriteStyle(target, style | Layered);
                window = target;
            }

            internal void Apply(IntPtr target, byte opacity)
            {
                if (window == target && applied == opacity)
                    return;
                Attach(target);

                if (!SetLayeredWindowAttributes(target, 0, opacity, Alpha))
                    throw new Win32Exception();
                applied = opacity;
            }

            // Experimental "text first" mode: make one background colour fully transparent instead
            // of fading the whole window, so text and icons keep their native opacity. Everything
            // painted in any other colour stays opaque, which is why this only works when Codex
            // draws its background as a flat colour.
            internal void ApplyColorKey(IntPtr target, uint colorKey)
            {
                Attach(target);
                if (!SetLayeredWindowAttributes(target, colorKey, 0, ColorKey))
                    throw new Win32Exception();
                applied = 255;
            }

            internal void Restore()
            {
                if (window == IntPtr.Zero)
                    return;
                uint currentPid;
                if (GetWindowThreadProcessId(window, out currentPid) != 0 && currentPid == pid)
                    ClearOpacity(window, ReadStyle(window));
                window = IntPtr.Zero;
                applied = 0;
            }
        }
    }
}
