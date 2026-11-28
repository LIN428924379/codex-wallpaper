using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace CodexWallpaper
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string[] arguments = args ?? new string[0];
            string captureDirectory = Path.Combine(Path.GetDirectoryName(typeof(Program).Assembly.Location), "snapshots");
            // Diagnostic modes are scripted; a modal dialog there would hang the caller. Only a
            // normal launch gets the visible report.
            bool interactive = arguments.Length == 0 || !arguments[0].StartsWith("--", StringComparison.Ordinal);
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs failure)
            {
                string detail = Convert.ToString(failure.ExceptionObject, CultureInfo.InvariantCulture) ?? "unknown";
                string logPath = Path.Combine(captureDirectory, "crash.txt");
                try
                {
                    Directory.CreateDirectory(captureDirectory);
                    File.WriteAllText(logPath, detail);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }

                if (!interactive)
                    return;
                // Silently vanishing is the worst outcome: the user only sees the wallpaper stop.
                try
                {
                    var error = failure.ExceptionObject as Exception;
                    System.Windows.MessageBox.Show(
                        "Codex 壁纸遇到问题，即将退出。\n\n" + (error == null ? detail : error.Message) +
                        "\n\n详细信息已写入：\n" + logPath,
                        "Codex 壁纸", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch (Exception) { }
            };
            if (arguments.Length > 0 && String.Equals(arguments[0], "--probe", StringComparison.OrdinalIgnoreCase))
            {
                CodexProbe.Run(captureDirectory);
                return;
            }
            if (arguments.Length > 0 && String.Equals(arguments[0], "--video-test", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(captureDirectory);
                var log = new StringBuilder();
                string testSettings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexWallpaper", "settings.json");
                string testOutput = Path.Combine(captureDirectory, "video-test.txt");
                var testApp = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                try
                {
                    var saved = WallpaperSettings.Load(testSettings);
                    string testSource = arguments.Length > 1 ? arguments[1] : saved.Source;
                    var source = WallpaperSource.Load(testSource);
                    var underlay = new MediaUnderlay(source, false, delegate(string message) { log.AppendLine("failure=" + message); });
                    log.AppendLine("before=" + underlay.DescribeClock());
                    underlay.SetPlaying(true);
                    log.AppendLine("afterPlay=" + underlay.DescribeClock());

                    var afterPlay = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                    afterPlay.Tick += delegate
                    {
                        afterPlay.Stop();
                        log.AppendLine("after3s=" + underlay.DescribeClock());
                        underlay.SetPaused(true);
                        log.AppendLine("afterPause=" + underlay.DescribeClock());
                        var afterPause = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                        afterPause.Tick += delegate
                        {
                            afterPause.Stop();
                            log.AppendLine("stillPaused=" + underlay.DescribeClock());
                            underlay.SetPaused(false);
                            log.AppendLine("afterResume=" + underlay.DescribeClock());
                            try { underlay.Dispose(); }
                            catch (Exception) { }
                            File.WriteAllText(testOutput, log.ToString());
                            testApp.Shutdown();
                        };
                        afterPause.Start();
                    };
                    afterPlay.Start();
                    testApp.Run();
                }
                catch (Exception error)
                {
                    log.AppendLine("error=" + error);
                    File.WriteAllText(testOutput, log.ToString());
                }
                return;
            }
            if (arguments.Length > 0 && String.Equals(arguments[0], "--freeze-test", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(captureDirectory);
                string result = CodexProbe.FreezeTest(Path.Combine(captureDirectory, "freeze-frame.png"));
                File.WriteAllText(Path.Combine(captureDirectory, "freeze.txt"), result);
                return;
            }
            if (arguments.Length > 0 && String.Equals(arguments[0], "--grab-scene", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(captureDirectory);
                string result = CodexProbe.GrabScene(Path.Combine(captureDirectory, "scene-frame.png"));
                File.WriteAllText(Path.Combine(captureDirectory, "grab.txt"), result);
                return;
            }
            if (arguments.Length > 0 && String.Equals(arguments[0], "--shot", StringComparison.OrdinalIgnoreCase))
            {
                CodexProbe.CaptureScreen(Path.Combine(captureDirectory, "screen.png"));
                return;
            }
            if (arguments.Length > 0 && String.Equals(arguments[0], "--activate", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(captureDirectory);
                int count = NativeWindows.ActivateCodex();
                File.WriteAllText(Path.Combine(captureDirectory, "activate.txt"), "activated=" + count);
                return;
            }
            if (arguments.Length > 0 && String.Equals(arguments[0], "--maximize", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(captureDirectory);
                int count = NativeWindows.MaximizeCodex();
                File.WriteAllText(Path.Combine(captureDirectory, "activate.txt"), "maximized=" + count);
                return;
            }
            if (arguments.Length > 0 && String.Equals(arguments[0], "--ui", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(captureDirectory);
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                string settingsFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexWallpaper", "settings.json");
                var preview = new WallpaperApp(settingsFile, null, true);
                preview.WindowStartupLocation = WindowStartupLocation.Manual;
                preview.Left = -6000;
                preview.Top = -6000;
                preview.ShowInTaskbar = false;
                preview.Show();
                preview.Dispatcher.BeginInvoke(new Action(delegate
                {
                    preview.UpdateLayout();
                    var target = new RenderTargetBitmap((int)Math.Ceiling(preview.ActualWidth),
                        (int)Math.Ceiling(preview.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                    target.Render(preview);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(target));
                    using (var stream = File.Create(Path.Combine(captureDirectory, "ui.png")))
                        encoder.Save(stream);
                    app.Shutdown();
                }), DispatcherPriority.Background);
                app.Run();
                return;
            }
            if (arguments.Length > 0 && String.Equals(arguments[0], "--menus", StringComparison.OrdinalIgnoreCase))
            {
                CodexProbe.DumpMenus(Path.Combine(captureDirectory, "menus.txt"));
                return;
            }
            if (arguments.Length > 0 && String.Equals(arguments[0], "--restore", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(captureDirectory);
                int restored = NativeWindows.RecoverOrphanedOpacity();
                int closed = NativeWindows.CloseOrphanedScenes();
                File.WriteAllText(Path.Combine(captureDirectory, "restore.txt"),
                    "restored=" + restored + " scenes=" + closed);
                return;
            }

            uint? colorKey = null;
            foreach (string argument in arguments)
            {
                if (!argument.StartsWith("--colorkey=", StringComparison.OrdinalIgnoreCase))
                    continue;
                try { colorKey = ParseColorKey(argument.Substring("--colorkey=".Length)); }
                catch (ArgumentException) { }
                catch (FormatException) { }
                catch (OverflowException) { }
            }

            bool firstInstance;
            using (var singleInstance = new Mutex(true, @"Local\CodexWallpaper", out firstInstance))
            {
                if (!firstInstance)
                {
                    MessageBox.Show("如果新版已经在运行，请从系统托盘打开设置。如果正在使用旧版，请先退出旧版。", "Codex 壁纸");
                    return;
                }
                int recovered = NativeWindows.RecoverOrphanedOpacity();
                if (recovered > 0)
                    MessageBox.Show(String.Format(CultureInfo.CurrentCulture,
                        "上次退出时没能还原 Codex 窗口，已恢复 {0} 个窗口的透明度。", recovered), "Codex 壁纸");
                NativeWindows.CloseOrphanedScenes();
                string settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexWallpaper", "settings.json");
                var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var settingsWindow = new WallpaperApp(settingsPath, colorKey);
                application.SessionEnding += delegate { settingsWindow.PrepareExit(); };
                application.Run(settingsWindow);
            }
        }

        // COLORREF is 0x00BBGGRR, while users type the more familiar 0xRRGGBB.
        private static uint ParseColorKey(string text)
        {
            text = text.TrimStart('#');
            if (text.Length != 6)
                throw new ArgumentException("颜色需要 6 位十六进制，例如 1E1E1E。", "text");
            int red = Convert.ToInt32(text.Substring(0, 2), 16);
            int green = Convert.ToInt32(text.Substring(2, 2), 16);
            int blue = Convert.ToInt32(text.Substring(4, 2), 16);
            return (uint)(red | (green << 8) | (blue << 16));
        }
    }

    internal sealed class WallpaperApp : Window
    {
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        private readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        private readonly NativeWindows.WindowOpacity opacity = new NativeWindows.WindowOpacity();
        private readonly NativeWindows.UnderlayPlacement shadePlacement = new NativeWindows.UnderlayPlacement();
        private readonly NativeWindows.UnderlayPlacement wallpaperPlacement = new NativeWindows.UnderlayPlacement();
        private readonly NativeWindows.UnderlayPlacement freezePlacement = new NativeWindows.UnderlayPlacement();
        private readonly string settingsPath;
        private readonly uint? colorKey;
        private readonly Forms.NotifyIcon trayIcon;
        private readonly Forms.ContextMenuStrip trayMenu;
        private readonly Forms.ToolStripItem trayPlayback;
        private readonly System.Drawing.Icon applicationIcon;
        private readonly TextBlock fileLabel;
        private readonly TextBlock sourceKind;
        private readonly Border optionsPanel;
        private readonly DockPanel optionsHeader;
        private readonly TextBlock optionsTitle;
        private readonly TextBlock optionsHint;
        private readonly ScrollViewer optionsScroll;
        private readonly StackPanel optionsHost;
        private readonly DispatcherTimer propertyTimer;
        private string pendingPropertyKey;
        private string pendingPropertyJson;
        private bool optionsExpanded;
        private volatile bool contentMeasuring;
        private readonly TextBlock statusLabel;
        private readonly System.Windows.Shapes.Ellipse statusIndicator;
        private readonly TextBlock intensityLabel;
        private readonly TextBlock brightnessLabel;
        private readonly TextBlock shadeLabel;
        private readonly Button applyButton;
        private readonly Button stopButton;
        private readonly Button pauseButton;
        private bool playbackPaused;
        private readonly Slider intensity;
        private readonly Slider brightness;
        private readonly Slider shadeStrength;
        private readonly TextBlock volumeLabel;
        private readonly Slider volumeSlider;
        private readonly ComboBox fitMode;
        private readonly TextBlock fitLabel;
        private readonly TextBlock darkPreferenceStatus;
        private WallpaperSource selected;
        private string enginePath;
        private MediaUnderlay media;
        private MediaUnderlay freeze;
        private ScenePlayer scene;
        private BackdropShade shade;
        private NativeWindows.WindowEvents windowEvents;
        private IntPtr underlay;
        private IntPtr lastForeground;
        private IntPtr codex;
        private DateTime? videoDeadline;
        private DateTime nextSceneCheck;
        private DateTime nextTargetSearch;
        private DateTime missingSince;
        private const int HotkeyId = 0x0C0D;
        private const uint HotkeyModifiers = 0x0003; // MOD_ALT | MOD_CONTROL
        private const uint HotkeyKey = 0x57;         // 'W'
        private const int HotkeyMessage = 0x0312;
        private IntPtr hotkeyWindow;
        private bool opaqueOverride;
        // A fixed threshold cannot work: the same window measures 335 colours with a short chat and
        // 1476 with images in it, and a real preview lands in the thousands. So the value is compared
        // against a slowly tracked baseline instead. Each window keeps its own baseline, so no magic
        // number has to survive a re-theme or a different wallpaper.
        private const double ImageEnterRatio = 2.2;
        private const double ImageExitRatio = 1.3;
        // A reading this low means PrintWindow could not really see the window (minimised, hidden
        // behind a full-screen app, mid-transition). Such a sample would poison the baseline, so it
        // is ignored entirely. The unit is colours per 10k sampled pixels.
        private const int MinimumReading = 20;
        private DateTime nextContentCheck;
        private bool imageDetected;
        private double baselineColors;
        private int contentWidth;
        private int contentHeight;
        private bool enabled;
        private bool exiting;
        private bool updateQueued;
        private bool brightnessAvailable = true;
        private bool darkPreferenceAttempted;
        private bool darkPreferenceSaving;

        internal WallpaperApp(string settingsPath, uint? colorKey, bool renderOnly = false)
        {
            this.settingsPath = settingsPath;
            this.colorKey = colorKey;
            WallpaperSettings saved = WallpaperSettings.Load(settingsPath);
            Title = "CodexWallpaper";
            if (renderOnly)
            {
                // Offscreen rendering measures the full content, so it keeps auto height.
                Width = 596;
                SizeToContent = SizeToContent.Height;
            }
            else
            {
                Width = saved.WindowWidth > 0 ? saved.WindowWidth : 596;
                Height = saved.WindowHeight > 0 ? saved.WindowHeight : 860;
                SizeToContent = SizeToContent.Manual;
            }
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Grid view = WallpaperUi.LoadView("WallpaperView.xaml", this);
            if (!renderOnly)
                SizeChanged += delegate { if (IsLoaded) QueueSettingsSave(); };
            applicationIcon = System.Drawing.Icon.ExtractAssociatedIcon(typeof(WallpaperApp).Assembly.Location);
            if (applicationIcon != null)
                Icon = Imaging.CreateBitmapSourceFromHIcon(applicationIcon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());

            WallpaperUi.Find<Button>(view, "Minimize").Click += delegate { WindowState = WindowState.Minimized; };
            WallpaperUi.Find<Button>(view, "CloseSettings").Click += delegate { Close(); };
            WallpaperUi.Find<Button>(view, "LocalSource").Click += delegate { Choose(false); };
            WallpaperUi.Find<Button>(view, "WorkshopSource").Click += delegate { Choose(true); };

            using (Stream iconStream = typeof(WallpaperApp).Assembly.GetManifestResourceStream("app-icon.png"))
            {
                if (iconStream != null)
                {
                    var iconBitmap = new BitmapImage();
                    iconBitmap.BeginInit();
                    iconBitmap.CacheOption = BitmapCacheOption.OnLoad;
                    iconBitmap.StreamSource = iconStream;
                    iconBitmap.EndInit();
                    iconBitmap.Freeze();
                    WallpaperUi.Find<Image>(view, "BrandIcon").Source = iconBitmap;
                }
            }

            fileLabel = WallpaperUi.Find<TextBlock>(view, "SelectedName");
            sourceKind = WallpaperUi.Find<TextBlock>(view, "SelectedKind");
            optionsPanel = WallpaperUi.Find<Border>(view, "OptionsPanel");
            optionsHeader = WallpaperUi.Find<DockPanel>(view, "OptionsHeader");
            optionsTitle = WallpaperUi.Find<TextBlock>(view, "OptionsTitle");
            optionsHint = WallpaperUi.Find<TextBlock>(view, "OptionsHint");
            optionsScroll = WallpaperUi.Find<ScrollViewer>(view, "OptionsScroll");
            optionsHost = WallpaperUi.Find<StackPanel>(view, "OptionsHost");
            optionsHeader.MouseLeftButtonUp += delegate { ToggleOptions(); };

            intensityLabel = WallpaperUi.Find<TextBlock>(view, "IntensityValue");
            intensity = WallpaperUi.Find<Slider>(view, "Intensity");
            intensity.Minimum = WallpaperSettings.MinimumStrength;
            intensity.Maximum = WallpaperSettings.MaximumStrength;
            intensity.Value = saved.Strength;
            intensity.ToolTip = "值越高，Codex 窗口下的壁纸越明显。";

            brightnessLabel = WallpaperUi.Find<TextBlock>(view, "BrightnessValue");
            brightness = WallpaperUi.Find<Slider>(view, "Brightness");
            brightness.Maximum = WallpaperSettings.MaximumBrightness;
            brightness.Value = saved.Brightness;
            brightness.ToolTip = "只改变壁纸亮度。0 使用壁纸默认亮度。";

            shadeLabel = WallpaperUi.Find<TextBlock>(view, "ShadeValue");
            shadeStrength = WallpaperUi.Find<Slider>(view, "Shade");
            shadeStrength.Maximum = WallpaperSettings.MaximumShade;
            shadeStrength.Value = saved.Shade;
            shadeStrength.ToolTip = "只压暗壁纸。0% 完全关闭压暗。";

            volumeLabel = WallpaperUi.Find<TextBlock>(view, "VolumeValue");
            volumeSlider = WallpaperUi.Find<Slider>(view, "Volume");
            volumeSlider.Value = saved.Volume;
            volumeSlider.ToolTip = "控制壁纸自带的声音。0 为静音。";
            UpdateIntensityLabels();

            fitLabel = WallpaperUi.Find<TextBlock>(view, "FitLabel");
            fitMode = WallpaperUi.Find<ComboBox>(view, "Fit");
            fitMode.SelectedIndex = saved.FitEntireMedia ? 1 : 0;
            darkPreferenceStatus = WallpaperUi.Find<TextBlock>(view, "DarkPreferenceStatus");

            applyButton = WallpaperUi.Find<Button>(view, "Apply");
            applyButton.Click += delegate { Apply(); };
            applyButton.IsEnabled = false;
            stopButton = WallpaperUi.Find<Button>(view, "Stop");
            stopButton.Click += delegate { Stop("已恢复 Codex 窗口。"); };
            stopButton.IsEnabled = false;
            pauseButton = WallpaperUi.Find<Button>(view, "Pause");
            pauseButton.Click += delegate { TogglePause(); };
            statusLabel = WallpaperUi.Find<TextBlock>(view, "Status");
            statusIndicator = WallpaperUi.Find<System.Windows.Shapes.Ellipse>(view, "StatusIndicator");

            trayMenu = new Forms.ContextMenuStrip();
            trayMenu.Items.Add("打开壁纸设置", null, delegate { ShowSettings(); });
            trayPlayback = trayMenu.Items.Add("应用壁纸", null, delegate
            {
                if (timer.IsEnabled) Stop("已恢复 Codex 窗口。");
                else Apply();
            });
            trayPlayback.Enabled = false;
            trayMenu.Items.Insert(2, new Forms.ToolStripMenuItem("临时压到最低 / 还原（Ctrl+Alt+W）", null,
                delegate { ToggleOpaque(); }));
            trayMenu.Items.Add("退出并还原窗口", null, delegate
            {
                PrepareExit();
                Application.Current.Shutdown();
            });
            trayIcon = new Forms.NotifyIcon
            {
                Icon = applicationIcon ?? System.Drawing.SystemIcons.Application, Text = "Codex 壁纸", ContextMenuStrip = trayMenu
            };
            trayIcon.DoubleClick += delegate { ShowSettings(); };

            intensity.ValueChanged += delegate { AppearanceChanged(); };
            brightness.ValueChanged += delegate { AppearanceChanged(); };
            shadeStrength.ValueChanged += delegate { AppearanceChanged(); };
            volumeSlider.ValueChanged += delegate { AppearanceChanged(); };
            fitMode.SelectionChanged += delegate
            {
                if (media != null) media.SetFit(fitMode.SelectedIndex == 1);
                QueueSettingsSave();
            };
            propertyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            propertyTimer.Tick += delegate { FlushProperty(); };

            timer.Tick += delegate { UpdateWallpaper(); };
            saveTimer.Tick += delegate { FlushSettings(); };
            Closing += HideInTray;
            Closed += delegate { PrepareExit(); };

            RestoreSavedWallpaper(saved);
            trayIcon.Visible = true;
            if (saved.Enabled && selected != null && !renderOnly)
                Apply();

            // Photoshop, browsers and remote-control tools also grab Ctrl+Alt+W, so a failed
            // registration is tolerated: the tray menu offers the same switch.
            SourceInitialized += delegate
            {
                hotkeyWindow = new WindowInteropHelper(this).Handle;
                HwndSource source = HwndSource.FromHwnd(hotkeyWindow);
                if (source != null)
                    source.AddHook(HotkeyHook);
                NativeWindows.RegisterHotKey(hotkeyWindow, HotkeyId, HotkeyModifiers, HotkeyKey);
            };
        }

        private IntPtr HotkeyHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == HotkeyMessage && wParam.ToInt32() == HotkeyId)
            {
                ToggleOpaque();
                handled = true;
            }
            return IntPtr.Zero;
        }

        // Codex renders image previews inside its own window, so those pixels fade with everything
        // else. Sampling the pixels on screen would feed back into our own strength setting (dim ->
        // fewer colours -> "not an image" -> brighten -> repeat), so the patch is read straight from
        // Codex's rendering instead. A flat input area measures ~166 colours; a picture, thousands.
        private void UpdateContentMode(NativeWindows.Bounds bounds)
        {
            if (DateTime.UtcNow < nextContentCheck || contentMeasuring)
                return;
            nextContentCheck = DateTime.UtcNow.AddMilliseconds(400);

            if (bounds.Width != contentWidth || bounds.Height != contentHeight)
            {
                contentWidth = bounds.Width;
                contentHeight = bounds.Height;
                baselineColors = 0;
                imageDetected = false;
                return;
            }

            // PrintWindow blocks for 15-25ms; running it here would stutter slider drags and window
            // resizes. Sample on a worker thread and apply the result back on the UI thread.
            IntPtr handle = codex;
            int width = bounds.Width;
            int height = bounds.Height;
            contentMeasuring = true;
            System.Threading.Tasks.Task.Run(delegate
            {
                int colors = -1;
                try { colors = CodexProbe.MeasureNativeColors(handle, width, height); }
                catch (Exception) { }
                contentMeasuring = false;
                try
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (IsLoaded)
                            ApplyContentSample(colors);
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        private void ApplyContentSample(int colors)
        {
            if (colors < MinimumReading)
                return;

            if (baselineColors <= 0)
            {
                baselineColors = colors;
                return;
            }

            if (imageDetected)
            {
                // Returning to twice the baseline always succeeds, because that baseline was taken
                // while the window was showing its ordinary view.
                if (colors < baselineColors * ImageExitRatio)
                {
                    imageDetected = false;
                    baselineColors = colors;
                    SetStatus("已恢复壁纸强度。", true);
                }
                return;
            }

            bool entering = colors > baselineColors * ImageEnterRatio;

            // A much simpler view (image preview just closed) resets the baseline immediately.
            // Letting the average drift down on its own would take seconds, during which the next
            // preview could no longer stand out and would be missed.
            if (colors < baselineColors * 0.6)
            {
                baselineColors = colors;
                return;
            }

            baselineColors = baselineColors * 0.95 + colors * 0.05;
            if (!entering)
                return;
            imageDetected = true;
            SetStatus("检测到图片预览，壁纸已临时压低。", false);
        }

        // Codex shows image previews inside its own window, so those pixels fade with everything
        // else. Dropping the strength to its minimum hands the window back at 92% opacity while the
        // preview is open; the wallpaper keeps running and the slider value returns on toggle.
        private void ToggleOpaque()
        {
            if (!timer.IsEnabled)
            {
                SetStatus("先应用壁纸，再切换。");
                return;
            }
            opaqueOverride = !opaqueOverride;
            QueueWindowUpdate();
            SetStatus(opaqueOverride ? "壁纸已临时压到最低，再按一次还原。" : "已恢复壁纸强度。", !opaqueOverride);
        }

        private void UpdateIntensityLabels()
        {
            double percent = 100 * (intensity.Value - intensity.Minimum) / (intensity.Maximum - intensity.Minimum);
            intensityLabel.Text = String.Format(CultureInfo.CurrentCulture, "{0:0}%", percent);
            brightnessLabel.Text = String.Format(CultureInfo.CurrentCulture, "+{0:0}", brightness.Value);
            shadeLabel.Text = String.Format(CultureInfo.CurrentCulture, "{0:0}%", shadeStrength.Value);
            volumeLabel.Text = String.Format(CultureInfo.CurrentCulture, "{0:0}%", volumeSlider.Value);
        }

        private void AppearanceChanged()
        {
            UpdateIntensityLabels();
            QueueWindowUpdate();
            QueueSettingsSave();
        }

        private void SetStatus(string text, bool playing = false)
        {
            statusLabel.Text = text;
            statusIndicator.Fill = playing ? Brushes.MediumAquamarine : Brushes.SlateGray;
        }

        private void ShowSettings()
        {
            if (exiting)
                return;
            Show();
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Activate();
        }

        private void HideInTray(object sender, CancelEventArgs args)
        {
            if (exiting)
                return;
            args.Cancel = true;
            Dispatcher.BeginInvoke(new Action(delegate { if (!exiting) Hide(); }));
        }

        internal void PrepareExit()
        {
            if (exiting)
                return;
            exiting = true;
            if (hotkeyWindow != IntPtr.Zero)
                NativeWindows.UnregisterHotKey(hotkeyWindow, HotkeyId);
            if (saveTimer.IsEnabled)
                FlushSettings();
            Stop("", true);
            trayIcon.Dispose();
            trayMenu.Dispose();
            if (applicationIcon != null)
                applicationIcon.Dispose();
        }

        private void RestoreSavedWallpaper(WallpaperSettings saved)
        {
            if (String.IsNullOrWhiteSpace(saved.Source))
                return;
            try
            {
                WallpaperSource source = WallpaperSource.Load(saved.Source);
                string executable = null;
                if (source.IsScene)
                {
                    executable = File.Exists(saved.Engine) && IsEngineExecutable(saved.Engine) ? saved.Engine : SteamLibraries.WallpaperEngine();
                    if (executable == null)
                        throw new FileNotFoundException("找不到 Wallpaper Engine，请重新选择项目。");
                }
                SetSelection(source, executable);
                SetStatus("壁纸已选好。");
            }
            catch (Exception error) { SetStatus("上次的壁纸无法打开。" + error.Message); }
        }

        private void QueueSettingsSave()
        {
            if (exiting)
                return;
            saveTimer.Stop();
            saveTimer.Start();
        }

        private void FlushSettings()
        {
            saveTimer.Stop();
            try
            {
                new WallpaperSettings
                {
                    Source = selected == null ? null : selected.ProjectPath ?? selected.FilePath,
                    Engine = enginePath,
                    Enabled = enabled,
                    Strength = (int)intensity.Value,
                    Brightness = (int)brightness.Value,
                    Shade = (int)shadeStrength.Value,
                    Volume = (int)volumeSlider.Value,
                    WindowWidth = (int)Math.Round(WindowState == WindowState.Normal ? Width : RestoreBounds.Width),
                    WindowHeight = (int)Math.Round(WindowState == WindowState.Normal ? Height : RestoreBounds.Height),
                    FitEntireMedia = fitMode.SelectedIndex == 1
                }.Save(settingsPath);
            }
            catch (Exception error) { SetStatus("无法保存壁纸设置。" + error.Message); }
        }

        private static bool IsEngineExecutable(string path)
        {
            string name = Path.GetFileName(path);
            return String.Equals(name, "wallpaper64.exe", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(name, "wallpaper32.exe", StringComparison.OrdinalIgnoreCase);
        }

        private void SetSelection(WallpaperSource source, string executable)
        {
            selected = source;
            enginePath = executable;
            fileLabel.Text = source.Title;
            fileLabel.ToolTip = source.ProjectPath ?? source.FilePath;
            sourceKind.Text = source.DisplayKind;
            BuildOptions(source);
            fitMode.IsEnabled = !source.IsScene;
            fitLabel.Text = source.IsScene ? "场景适配由 Wallpaper Engine 控制" : "视频和图片适配";
            fitMode.ToolTip = source.IsScene ? "场景构图由 Wallpaper Engine 随窗口调整。" : null;
            pauseButton.ToolTip = "暂停或继续播放壁纸。场景壁纸会同时暂停桌面壁纸。";
            applyButton.IsEnabled = true;
            trayPlayback.Enabled = true;
        }

        // Wallpaper Engine projects declare their own options (mouse parallax, widgets, toggles...).
        // They are read straight from project.json and pushed back through -control applyProperties,
        // so the panel shows exactly what this wallpaper supports and nothing invented.
        private void BuildOptions(WallpaperSource source)
        {
            optionsHost.Children.Clear();
            if (source == null || !source.IsScene || source.Properties == null || source.Properties.Count == 0)
            {
                optionsPanel.Visibility = Visibility.Collapsed;
                return;
            }

            foreach (WallpaperProperty property in source.Properties)
            {
                WallpaperProperty captured = property;
                if (property.Type == "bool")
                {
                    var check = new CheckBox
                    {
                        Content = property.Text,
                        IsChecked = property.Flag,
                        Style = (Style)optionsHost.FindResource("OptionCheck")
                    };
                    check.Checked += delegate { PushProperty(captured, "true"); };
                    check.Unchecked += delegate { PushProperty(captured, "false"); };
                    optionsHost.Children.Add(check);
                }
                else if (property.Type == "slider")
                {
                    optionsHost.Children.Add(BuildOptionLabel(property.Text));
                    var slider = new Slider
                    {
                        Minimum = property.Minimum,
                        Maximum = property.Maximum,
                        Value = property.Number,
                        Style = (Style)optionsHost.FindResource("TuningSlider"),
                        Margin = new Thickness(0, 0, 0, 12)
                    };
                    if (property.Step > 0)
                    {
                        slider.IsSnapToTickEnabled = true;
                        slider.TickFrequency = property.Step;
                    }
                    slider.ValueChanged += delegate { PushProperty(captured, FormatJsonNumber(slider.Value)); };
                    optionsHost.Children.Add(slider);
                }
                else if (property.Type == "combo")
                {
                    optionsHost.Children.Add(BuildOptionLabel(property.Text));
                    var combo = new ComboBox
                    {
                        Style = (Style)optionsHost.FindResource("FitSelector"),
                        Margin = new Thickness(0, 0, 0, 12),
                        HorizontalAlignment = HorizontalAlignment.Left
                    };
                    foreach (string label in property.OptionLabels)
                        combo.Items.Add(label);
                    int index = property.OptionValues.IndexOf(property.TextValue);
                    combo.SelectedIndex = index >= 0 ? index : 0;
                    combo.SelectionChanged += delegate
                    {
                        if (combo.SelectedIndex < 0)
                            return;
                        PushProperty(captured, QuoteJson(captured.OptionValues[combo.SelectedIndex]));
                    };
                    optionsHost.Children.Add(combo);
                }
            }

            optionsPanel.Visibility = Visibility.Visible;
            optionsTitle.Text = "壁纸选项 · " + source.Properties.Count + " 项";
            optionsExpanded = false;
            optionsScroll.Visibility = Visibility.Collapsed;
            optionsHint.Text = "展开";
        }

        // Collapsed by default: a wallpaper with thirty options would otherwise push the window
        // past the bottom of the screen.
        private void ToggleOptions()
        {
            optionsExpanded = !optionsExpanded;
            optionsScroll.Visibility = optionsExpanded ? Visibility.Visible : Visibility.Collapsed;
            optionsHint.Text = optionsExpanded ? "收起" : "展开";
        }

        private void TogglePause()
        {
            if (!timer.IsEnabled)
                return;

            if (scene != null)
            {
                // -control pause only reaches monitor wallpapers, not playInWindow scenes (confirmed
                // by the user). Freezing instead means grabbing the current frame and hiding the live
                // window underneath the still.
                if (!playbackPaused)
                {
                    System.Drawing.Bitmap frame = scene.CaptureFrame();
                    if (frame == null)
                    {
                        SetStatus("无法抓取场景画面，暂停未生效。", false);
                        return;
                    }
                    if (freeze != null)
                    {
                        freeze.Dispose();
                        freeze = null;
                    }
                    freeze = new MediaUnderlay(frame, fitMode.SelectedIndex == 1);
                    freezePlacement.Reset();
                    scene.SetShown(false);
                }
                else
                {
                    scene.SetShown(true);
                    if (freeze != null)
                    {
                        freeze.Dispose();
                        freeze = null;
                    }
                    freezePlacement.Reset();
                }
                playbackPaused = !playbackPaused;
            }
            else
            {
                playbackPaused = !playbackPaused;
                if (media != null)
                    media.SetPaused(playbackPaused);
            }

            pauseButton.Content = playbackPaused ? "播放" : "暂停";
            SetStatus(playbackPaused ? "壁纸已暂停。" : "壁纸继续播放。", !playbackPaused);
        }

        private static TextBlock BuildOptionLabel(string text)
        {
            return new TextBlock { Text = text, FontSize = 13, Margin = new Thickness(0, 0, 0, 6) };
        }

        // Dragging an options slider fires ValueChanged on every tick, and each push spawns a
        // wallpaper64.exe command process. The latest value is kept and sent at most every 100ms,
        // with the final value flushed once dragging stops.
        private void PushProperty(WallpaperProperty property, string json)
        {
            if (scene == null || !scene.IsReady)
                return;
            pendingPropertyKey = property.Key;
            pendingPropertyJson = json;
            if (!propertyTimer.IsEnabled)
                propertyTimer.Start();
        }

        private void FlushProperty()
        {
            propertyTimer.Stop();
            string key = pendingPropertyKey;
            string json = pendingPropertyJson;
            pendingPropertyKey = null;
            pendingPropertyJson = null;
            if (key == null || scene == null || !scene.IsReady)
                return;
            scene.ApplyProperty(key, json);
        }

        private static string FormatJsonNumber(double value)
        {
            return value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        private static string QuoteJson(string value)
        {
            if (value == null)
                return "null";
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        private void Choose(bool project)
        {
            try
            {
                WallpaperSource source = project ? PickWorkshopProject() : PickFile(false);
                if (source == null)
                    return;

                string executable = null;
                if (source.IsScene)
                {
                    executable = SteamLibraries.WallpaperEngine();
                    if (executable == null)
                    {
                        var enginePicker = new OpenFileDialog
                        {
                            Title = "选择 Wallpaper Engine 安装目录中的程序",
                            Filter = "Wallpaper Engine|wallpaper64.exe;wallpaper32.exe", CheckFileExists = true
                        };
                        if (enginePicker.ShowDialog(this) != true)
                            return;
                        executable = enginePicker.FileName;
                        if (!IsEngineExecutable(executable))
                            throw new InvalidOperationException("请选择 wallpaper64.exe 或 wallpaper32.exe。");
                    }
                }

                Stop(source.IsScene ? "启动 Wallpaper Engine 后即可应用。" : "壁纸已选好。");
                SetSelection(source, executable);
                QueueSettingsSave();
            }
            catch (Exception error) { SetStatus("打开失败。" + error.Message); }
        }

        private WallpaperSource PickFile(bool project, Window owner = null)
        {
            var picker = new OpenFileDialog
            {
                Title = project ? "打开 Wallpaper Engine 项目的 project.json" : "选择本地壁纸",
                Filter = project ? "Wallpaper Engine 项目|project.json" : "视频和图片|*.mp4;*.m4v;*.wmv;*.jpg;*.jpeg;*.png;*.bmp",
                InitialDirectory = project ? SteamLibraries.WorkshopDirectory() ?? "" : "",
                CheckFileExists = true
            };
            return picker.ShowDialog(owner ?? this) == true ? WallpaperSource.Load(picker.FileName) : null;
        }

        private WallpaperSource PickWorkshopProject()
        {
            var projects = SteamLibraries.WorkshopProjects();
            if (projects.Count == 0)
                return PickFile(true);

            var picker = new Window
            {
                Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = 564, Height = 434, Title = "Wallpaper Engine 工坊", ShowInTaskbar = false
            };
            Grid view = WallpaperUi.LoadView("WallpaperWorkshop.xaml", picker);
            var list = WallpaperUi.Find<ListBox>(view, "Projects");
            var use = WallpaperUi.Find<Button>(view, "UseProject");
            var preview = WallpaperUi.Find<Border>(view, "SelectedPreview");
            var placeholder = WallpaperUi.Find<FrameworkElement>(view, "SelectedPlaceholder");
            var projectTitle = WallpaperUi.Find<TextBlock>(view, "ProjectTitle");
            var projectKind = WallpaperUi.Find<TextBlock>(view, "ProjectKind");

            WallpaperSource result = null;
            foreach (WallpaperSource source in projects)
                list.Items.Add(new TextBlock { Text = source.Title, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = source.Title });

            use.IsEnabled = false;
            use.Click += delegate
            {
                if (list.SelectedIndex < 0)
                    return;
                result = projects[list.SelectedIndex];
                picker.DialogResult = true;
            };
            list.SelectionChanged += delegate
            {
                WallpaperSource choice = list.SelectedIndex < 0 ? null : projects[list.SelectedIndex];
                use.IsEnabled = choice != null;
                projectTitle.Text = choice == null ? "选择一个项目" : choice.Title;
                projectKind.Text = choice == null ? "" : choice.DisplayKind;
                WallpaperUi.UpdatePreview(preview, placeholder, choice, 384);
            };
            WallpaperUi.Find<Button>(view, "ClosePicker").Click += delegate { picker.DialogResult = false; };
            WallpaperUi.Find<Button>(view, "Browse").Click += delegate
            {
                try
                {
                    result = PickFile(true, picker);
                    if (result != null)
                        picker.DialogResult = true;
                }
                catch (Exception error) { MessageBox.Show(picker, error.Message, "项目打开失败"); }
            };
            return picker.ShowDialog() == true ? result : null;
        }

        private void Apply()
        {
            if (selected == null || timer.IsEnabled)
                return;
            try
            {
                if (!selected.IsScene)
                {
                    MediaUnderlay player = null;
                    player = new MediaUnderlay(selected, fitMode.SelectedIndex == 1, delegate(string message)
                    {
                        if (ReferenceEquals(media, player))
                            Stop(message);
                    });
                    media = player;
                }
                windowEvents = new NativeWindows.WindowEvents(QueueWindowUpdate);
                SetStatus("正在查找 Codex 窗口…");
                applyButton.IsEnabled = false;
                stopButton.IsEnabled = true;
                pauseButton.IsEnabled = true;
                trayPlayback.Text = "停止并恢复窗口";
                enabled = true;
                QueueSettingsSave();
                timer.Start();
                QueueWindowUpdate();
            }
            catch (Exception error) { Stop("应用失败。" + error.Message); }
        }

        private void QueueWindowUpdate()
        {
            if (updateQueued || !timer.IsEnabled)
                return;
            updateQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(delegate
            {
                updateQueued = false;
                if (timer.IsEnabled)
                    UpdateWallpaper();
            }));
        }

        private void UpdateWallpaper()
        {
            try
            {
                FollowWindow(NativeWindows.GetForegroundWindow());

                if (scene != null)
                    underlay = scene.FindWindow();

                NativeWindows.Bounds bounds;
                int cornerDiameter;
                if (!NativeWindows.TryGetBackdropBounds(codex, out bounds, out cornerDiameter))
                {
                    Uncover();
                    if (codex != IntPtr.Zero)
                        SetStatus("Codex 窗口已最小化或不在当前桌面，壁纸暂时隐藏。");
                    return;
                }

                EnsureDarkPreference();
                int wallpaperBrightness = (int)brightness.Value;

                if (selected.IsScene)
                {
                    if (scene == null)
                    {
                        if (DateTime.UtcNow < nextSceneCheck)
                            return;
                        if (!ScenePlayer.IsRunning())
                        {
                            SetStatus("正在等待 Wallpaper Engine 启动…");
                            nextSceneCheck = DateTime.UtcNow.AddSeconds(2);
                            return;
                        }
                        scene = new ScenePlayer(enginePath, selected.FilePath, bounds);
                    }
                    if (underlay == IntPtr.Zero)
                    {
                        SetStatus("正在加载工坊场景…");
                        return;
                    }
                    scene.SetBrightness(wallpaperBrightness);
                }
                else
                {
                    underlay = media.Handle;
                    if (!media.Ready)
                    {
                        if (!videoDeadline.HasValue)
                            videoDeadline = DateTime.UtcNow.AddSeconds(15);
                        if (DateTime.UtcNow >= videoDeadline.Value)
                            throw new InvalidOperationException("视频打开超时。建议使用 H.264 编码的 MP4。");
                        media.SetPlaying(true); // Keep the clock running so the decoder opens before Codex turns translucent.
                        SetStatus("正在打开视频…");
                        return;
                    }
                }

                PlaceWallpaper(bounds, cornerDiameter);
                UpdateContentMode(bounds);
                bool effectAvailable = true;
                if (media != null)
                {
                    media.SetPlaying(true);
                    media.SetVolume((int)volumeSlider.Value);
                    effectAvailable = media.SetBrightness(wallpaperBrightness);
                }
                if (scene != null)
                    scene.SetVolume((int)volumeSlider.Value);
                bool attaching = !opacity.IsAppliedTo(codex);
                bool dimmed = opaqueOverride || imageDetected;
                if (colorKey.HasValue)
                    opacity.ApplyColorKey(codex, colorKey.Value);
                else
                    opacity.Apply(codex, BackdropShade.ForegroundOpacity(
                        dimmed ? WallpaperSettings.MinimumStrength : intensity.Value));
                if (attaching || brightnessAvailable != effectAvailable)
                {
                    string message = colorKey.HasValue ? "文字优先模式已应用。" : "壁纸已应用，关闭设置后继续播放。";
                    if (!effectAvailable)
                        message = "壁纸已应用，本地提亮不可用。";
                    SetStatus(message, true);
                }
                brightnessAvailable = effectAvailable;
            }
            catch (Exception error) { Stop("壁纸未能继续显示。" + error.Message); }
        }

        private void FollowWindow(IntPtr foreground)
        {
            if (foreground != lastForeground)
            {
                lastForeground = foreground;
                if (foreground != codex && NativeWindows.IsCodexMainWindow(foreground))
                    codex = foreground;
            }
            if (!NativeWindows.IsWindow(codex))
            {
                codex = IntPtr.Zero;
                if (DateTime.UtcNow >= nextTargetSearch)
                {
                    bool seen;
                    codex = NativeWindows.FindVisibleCodexWindow(out seen);
                    nextTargetSearch = DateTime.UtcNow.AddSeconds(1);
                    if (codex == IntPtr.Zero)
                        ReportMissingTarget(seen);
                }
            }
            if (codex != IntPtr.Zero)
                missingSince = DateTime.MinValue;
            windowEvents.Track(codex);
        }

        // The window search retries once per second and shows no other feedback, so after a grace
        // period explain why the wallpaper never appears instead of leaving "正在查找 Codex 窗口…".
        private void ReportMissingTarget(bool codexWindowSeen)
        {
            if (missingSince == DateTime.MinValue)
                missingSince = DateTime.UtcNow;
            if ((DateTime.UtcNow - missingSince).TotalSeconds < 6)
            {
                SetStatus("正在查找 Codex 窗口…");
                return;
            }
            SetStatus(codexWindowSeen
                ? "找到 Codex 进程，但窗口结构不匹配。Codex 可能已更新，此版本可能不兼容。"
                : "没有找到 Codex 窗口。请先打开 Codex 桌面版。");
        }

        private async void EnsureDarkPreference()
        {
            if (darkPreferenceAttempted || darkPreferenceSaving)
                return;

            darkPreferenceAttempted = true;
            string executable = NativeWindows.FindCodexExecutable(codex);
            if (executable == null)
            {
                SetDarkPreferenceStatus("找不到 Codex 配置服务。可在 Codex 的外观设置里选择深色。");
                return;
            }

            darkPreferenceSaving = true;
            try
            {
                bool changed = await Task.Run(delegate { return CodexAppearance.SetDarkMode(executable); });
                if (!exiting && changed)
                    SetDarkPreferenceStatus("已保存 Codex 深色偏好。若窗口仍是浅色，重开 Codex 即可。");
            }
            catch (Exception)
            {
                if (!exiting)
                    SetDarkPreferenceStatus("无法保存深色偏好。可在 Codex 的外观设置里选择深色。");
            }
            finally { darkPreferenceSaving = false; }
        }

        private void SetDarkPreferenceStatus(string message)
        {
            darkPreferenceStatus.Text = message;
            darkPreferenceStatus.Visibility = Visibility.Visible;
        }

        private void PlaceWallpaper(NativeWindows.Bounds bounds, int cornerDiameter)
        {
            IntPtr aboveWallpaper = codex;
            if (shadeStrength.Value > 0)
            {
                if (shade == null)
                    shade = new BackdropShade();
                shade.SetStrength(shadeStrength.Value / 100);
                shadePlacement.Place(shade.Handle, codex, bounds, cornerDiameter);
                aboveWallpaper = shade.Handle;
            }
            else if (shade != null)
            {
                NativeWindows.Hide(shade.Handle);
            }
            // While a scene is frozen, the still frame takes the wallpaper slot and the live scene
            // stays hidden; placing the scene would carry SWP_SHOWWINDOW and pop it back on screen.
            if (freeze != null)
                freezePlacement.Place(freeze.Handle, aboveWallpaper, bounds, cornerDiameter);
            if (scene == null || !playbackPaused)
                wallpaperPlacement.Place(underlay, aboveWallpaper, bounds, cornerDiameter);
        }

        private void Uncover()
        {
            videoDeadline = null;
            try { opacity.Restore(); }
            finally
            {
                if (underlay != IntPtr.Zero)
                    NativeWindows.Hide(underlay);
                if (freeze != null)
                    NativeWindows.Hide(freeze.Handle);
                if (shade != null)
                    NativeWindows.Hide(shade.Handle);
                if (media != null)
                    media.SetPlaying(false);
            }
        }

        private void Stop(string message, bool keepEnabled = false)
        {
            timer.Stop();
            propertyTimer.Stop();
            pendingPropertyKey = null;
            pendingPropertyJson = null;
            if (windowEvents != null)
            {
                windowEvents.Dispose();
                windowEvents = null;
            }
            if (!keepEnabled)
            {
                enabled = false;
                QueueSettingsSave();
            }
            try { Uncover(); }
            catch (Exception error) { message += " 恢复窗口时出错。" + error.Message; }
            try
            {
                if (shade != null)
                    shade.Dispose();
                if (media != null)
                    media.Dispose();
                if (freeze != null)
                    freeze.Dispose();
                if (scene != null)
                    scene.Dispose();
            }
            catch (Exception error) { message += " 关闭播放器时出错。" + error.Message; }
            shade = null;
            media = null;
            freeze = null;
            scene = null;
            shadePlacement.Reset();
            wallpaperPlacement.Reset();
            freezePlacement.Reset();
            underlay = IntPtr.Zero;
            codex = IntPtr.Zero;
            lastForeground = IntPtr.Zero;
            nextSceneCheck = DateTime.MinValue;
            nextTargetSearch = DateTime.MinValue;
            missingSince = DateTime.MinValue;
            opaqueOverride = false;
            imageDetected = false;
            baselineColors = 0;
            contentWidth = 0;
            contentHeight = 0;
            nextContentCheck = DateTime.MinValue;
            brightnessAvailable = true;
            darkPreferenceAttempted = false;
            darkPreferenceStatus.Visibility = Visibility.Collapsed;
            applyButton.IsEnabled = selected != null;
            stopButton.IsEnabled = false;
            pauseButton.IsEnabled = false;
            playbackPaused = false;
            pauseButton.Content = "暂停";
            trayPlayback.Text = "应用壁纸";
            SetStatus(message);
        }
    }

    internal sealed class MediaUnderlay : IDisposable
    {
        private readonly HwndSource window;
        private readonly MediaElement video;
        private readonly Image picture;
        private MediaBrightness brightnessEffect;
        private int currentBrightness;
        private bool playing;
        private bool paused;

        internal IntPtr Handle { get { return window.Handle; } }
        internal bool Ready { get; private set; }

        internal MediaUnderlay(WallpaperSource source, bool fitEntire, Action<string> onFailure)
        {
            var file = new Uri(source.FilePath, UriKind.Absolute);
            var background = new Grid { Background = Brushes.Black, ClipToBounds = true };
            if (source.IsVideo)
            {
                video = new MediaElement
                {
                    LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close,
                    IsMuted = true, ScrubbingEnabled = true,
                    Source = file
                };
                // Looping used to run on a repeating MediaTimeline, which gave a seamless wrap but
                // made pausing impossible: a Clock only drives the animation clock, not the decoder,
                // so Pause() is ignored and SpeedRatio does not stop frames (both verified). Looping
                // through MediaEnded costs at most one frame at the wrap and keeps pause working.
                video.MediaEnded += delegate
                {
                    video.Position = TimeSpan.Zero;
                    if (playing && !paused)
                        video.Play();
                };
                video.MediaOpened += delegate
                {
                    Ready = video.NaturalVideoWidth > 0;
                    if (!Ready)
                        video.Dispatcher.BeginInvoke(new Action(delegate { onFailure("所选文件没有可播放的视频轨道。"); }));
                    // Replay whatever state was requested while the source was still opening.
                    video.Dispatcher.BeginInvoke(new Action(ApplyPlayState));
                };
                video.MediaFailed += delegate(object sender, ExceptionRoutedEventArgs error)
                {
                    onFailure("无法播放视频。建议使用 H.264 编码的 MP4。" + error.ErrorException.Message);
                };
                background.Children.Add(video);
            }
            else
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = file;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                picture = new Image { Source = bitmap };
                background.Children.Add(picture);
                Ready = true;
            }

            // A non-activating, initially hidden WS_POPUP with no taskbar button.
            var parameters = new HwndSourceParameters("Codex Wallpaper Media", 640, 360)
            {
                WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x08000080
            };
            window = new HwndSource(parameters) { RootVisual = background };
            SetFit(fitEntire);
        }

        // Displays a single captured frame. Used to freeze a scene: the still sits under Codex while
        // the live scene window is hidden.
        internal MediaUnderlay(System.Drawing.Bitmap frame, bool fitEntire)
        {
            var background = new Grid { Background = Brushes.Black, ClipToBounds = true };
            picture = new Image { Source = ToBitmapSource(frame), Stretch = Stretch.UniformToFill };
            background.Children.Add(picture);
            Ready = true;

            var parameters = new HwndSourceParameters("Codex Wallpaper Freeze", 640, 360)
            {
                WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x08000080
            };
            window = new HwndSource(parameters) { RootVisual = background };
            SetFit(fitEntire);
        }

        private static BitmapSource ToBitmapSource(System.Drawing.Bitmap bitmap)
        {
            System.Drawing.Imaging.BitmapData data = bitmap.LockBits(
                new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
                System.Drawing.Imaging.ImageLockMode.ReadOnly,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                return BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96,
                    PixelFormats.Bgra32, null, data.Scan0, data.Stride * bitmap.Height, data.Stride);
            }
            finally { bitmap.UnlockBits(data); }
        }

        internal void SetFit(bool fitEntire)
        {
            Stretch stretch = fitEntire ? Stretch.Uniform : Stretch.UniformToFill;
            if (video != null)
                video.Stretch = stretch;
            else
                picture.Stretch = stretch;
        }

        internal bool SetBrightness(int strength)
        {
            if (strength == currentBrightness)
                return strength == 0 || brightnessEffect != null;
            currentBrightness = strength;
            FrameworkElement content = video != null ? (FrameworkElement)video : picture;
            if (strength == 0)
            {
                content.Effect = null;
                return true;
            }

            if (brightnessEffect == null)
                brightnessEffect = MediaBrightness.Create();
            if (brightnessEffect == null)
                return false;
            brightnessEffect.SetStrength(strength);
            content.Effect = brightnessEffect;
            return true;
        }

        internal void SetPlaying(bool value)
        {
            if (video == null || playing == value)
                return;
            playing = value;
            ApplyPlayState();
        }

        // Pausing is a separate layer from playing: UpdateWallpaper calls SetPlaying(true) on every
        // tick, so the paused flag has to sit above it or the pause would be undone immediately.
        internal void SetPaused(bool value)
        {
            if (paused == value)
                return;
            paused = value;
            ApplyPlayState();
        }

        private void ApplyPlayState()
        {
            if (video == null)
                return;
            // With LoadedBehavior=Manual these two calls are the whole story; no Clock is involved.
            if (playing && !paused)
                video.Play();
            else
                video.Pause();
        }

        internal string DescribeClock()
        {
            if (video == null)
                return "no-video";
            return "position=" + video.Position + " playing=" + playing + " paused=" + paused;
        }

        private int currentVolume = -1;

        internal void SetVolume(int percent)
        {
            if (video == null || currentVolume == percent)
                return;
            currentVolume = percent;
            video.Volume = Math.Max(0, Math.Min(100, percent)) / 100.0;
        }

        public void Dispose()
        {
            if (video != null)
                video.Close();
            window.Dispose();
        }
    }
}
