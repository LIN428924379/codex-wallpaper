using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace CodexWallpaper
{
    // One tuneable option declared by a wallpaper project. Wallpaper Engine exposes these in its
    // own right-hand panel and accepts live edits through -control applyProperties.
    internal sealed class WallpaperProperty
    {
        internal string Key { get; set; }
        internal string Text { get; set; }
        internal string Type { get; set; }
        internal double Number { get; set; }
        internal bool Flag { get; set; }
        internal string TextValue { get; set; }
        internal double Minimum { get; set; }
        internal double Maximum { get; set; }
        internal double Step { get; set; }
        internal List<string> OptionLabels { get; set; }
        internal List<string> OptionValues { get; set; }
        internal int Order { get; set; }
    }

    internal sealed class WallpaperSource
    {
        private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".bmp" };
        private static readonly string[] VideoExtensions = { ".mp4", ".m4v", ".wmv" };

        internal string Title { get; private set; }
        internal string FilePath { get; private set; }
        internal string ProjectPath { get; private set; }
        internal string PreviewPath { get; private set; }
        internal bool IsVideo { get; private set; }
        internal bool IsScene { get; private set; }
        internal List<WallpaperProperty> Properties { get; private set; }
        internal string DisplayKind
        {
            get
            {
                if (IsScene) return "Wallpaper Engine · 场景";
                if (ProjectPath != null) return "Wallpaper Engine · 视频";
                return IsVideo ? "本地视频" : "本地图片";
            }
        }

        internal static WallpaperSource Load(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("找不到所选文件。", path);

            path = Path.GetFullPath(path);
            string title = Path.GetFileNameWithoutExtension(path);
            string manifest = null;
            string preview = null;
            List<WallpaperProperty> options = new List<WallpaperProperty>();
            if (String.Equals(Path.GetFileName(path), "project.json", StringComparison.OrdinalIgnoreCase))
            {
                manifest = path;
                if (new FileInfo(path).Length > 2 * 1024 * 1024)
                    throw new InvalidDataException("project.json 超过 2 MB。");
                var project = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
                object typeValue, titleValue, fileValue;
                if (project == null || !project.TryGetValue("type", out typeValue))
                    throw new InvalidDataException("project.json 缺少壁纸类型。");
                if (project.TryGetValue("title", out titleValue) && !String.IsNullOrWhiteSpace(titleValue as string))
                    title = (string)titleValue;
                object previewValue;
                if (project.TryGetValue("preview", out previewValue))
                    preview = FindPreview(Path.GetDirectoryName(path), previewValue as string);
                string type = typeValue as string;
                options = ReadProperties(project);
                if (String.Equals(type, "scene", StringComparison.OrdinalIgnoreCase))
                {
                    string package = Path.Combine(Path.GetDirectoryName(path), "scene.pkg");
                    return new WallpaperSource { Title = title, FilePath = File.Exists(package) ? package : path, ProjectPath = manifest, PreviewPath = preview, IsScene = true, Properties = options };
                }
                if (!String.Equals(type, "video", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("此版本支持 Wallpaper Engine 的 Video 和 Scene 项目。");
                if (!project.TryGetValue("file", out fileValue) || String.IsNullOrWhiteSpace(fileValue as string))
                    throw new InvalidDataException("project.json 缺少视频文件路径。");
                string folder = Path.GetDirectoryName(path) + Path.DirectorySeparatorChar;
                path = Path.GetFullPath(Path.Combine(folder, (string)fileValue));
                if (!path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                    throw new InvalidDataException("找不到项目目录内的视频文件。");
            }

            string extension = Path.GetExtension(path).ToLowerInvariant();
            bool isVideo = Array.IndexOf(VideoExtensions, extension) >= 0;
            if (manifest != null && !isVideo)
                throw new InvalidDataException("这份工坊视频采用了此版本不支持的格式。");
            if (!isVideo && Array.IndexOf(ImageExtensions, extension) < 0)
                throw new InvalidDataException("请选择 MP4、M4V、WMV、JPG、PNG 或 BMP 文件。");
            return new WallpaperSource { Title = title, FilePath = path, ProjectPath = manifest, PreviewPath = isVideo ? preview : path, IsVideo = isVideo, Properties = options };
        }

        private static List<WallpaperProperty> ReadProperties(Dictionary<string, object> project)
        {
            var result = new List<WallpaperProperty>();
            object generalValue;
            if (!project.TryGetValue("general", out generalValue))
                return result;
            var general = generalValue as Dictionary<string, object>;
            if (general == null)
                return result;
            object propertiesValue;
            if (!general.TryGetValue("properties", out propertiesValue))
                return result;
            var properties = propertiesValue as Dictionary<string, object>;
            if (properties == null)
                return result;

            foreach (KeyValuePair<string, object> pair in properties)
            {
                // schemecolor is Wallpaper Engine's own browse-page accent, not a user option.
                if (String.Equals(pair.Key, "schemecolor", StringComparison.OrdinalIgnoreCase))
                    continue;
                var spec = pair.Value as Dictionary<string, object>;
                if (spec == null)
                    continue;

                object typeValue, valueValue;
                if (!spec.TryGetValue("type", out typeValue) || !spec.TryGetValue("value", out valueValue))
                    continue;
                string type = typeValue as string;
                object textValue;
                string text = spec.TryGetValue("text", out textValue) ? textValue as string : null;
                if (String.IsNullOrWhiteSpace(text))
                    text = pair.Key;

                var property = new WallpaperProperty
                {
                    Key = pair.Key,
                    Text = text,
                    Type = type,
                    OptionLabels = new List<string>(),
                    OptionValues = new List<string>()
                };

                object orderValue;
                if (spec.TryGetValue("order", out orderValue))
                    property.Order = Convert.ToInt32(orderValue, CultureInfo.InvariantCulture);

                if (type == "bool")
                {
                    property.Flag = valueValue is bool && (bool)valueValue;
                }
                else if (type == "slider")
                {
                    property.Number = ToDouble(valueValue);
                    property.Minimum = ReadDouble(spec, "min", 0);
                    property.Maximum = ReadDouble(spec, "max", 1);
                    property.Step = ReadDouble(spec, "step", 0);
                    if (property.Maximum <= property.Minimum)
                        continue;
                }
                else if (type == "combo")
                {
                    property.TextValue = Convert.ToString(valueValue, CultureInfo.InvariantCulture);
                    object optionsValue;
                    var options = spec.TryGetValue("options", out optionsValue) ? optionsValue as object[] : null;
                    if (options == null)
                        continue;
                    foreach (object entry in options)
                    {
                        var option = entry as Dictionary<string, object>;
                        if (option == null)
                            continue;
                        object label, value;
                        string labelText = option.TryGetValue("label", out label) ? Convert.ToString(label, CultureInfo.InvariantCulture) : null;
                        string optionValue = option.TryGetValue("value", out value) ? Convert.ToString(value, CultureInfo.InvariantCulture) : null;
                        property.OptionLabels.Add(String.IsNullOrWhiteSpace(labelText) ? optionValue : labelText);
                        property.OptionValues.Add(optionValue);
                    }
                    if (property.OptionValues.Count == 0)
                        continue;
                }
                else
                {
                    // Colour pickers and file pickers need dedicated editors; skip them rather than
                    // ship a half-working control.
                    continue;
                }

                result.Add(property);
            }

            result.Sort(delegate(WallpaperProperty left, WallpaperProperty right) { return left.Order.CompareTo(right.Order); });
            return result;
        }

        private static double ReadDouble(Dictionary<string, object> spec, string key, double fallback)
        {
            object value;
            return spec.TryGetValue(key, out value) ? ToDouble(value) : fallback;
        }

        private static double ToDouble(object value)
        {
            try { return Convert.ToDouble(value, CultureInfo.InvariantCulture); }
            catch (InvalidCastException) { return 0; }
            catch (FormatException) { return 0; }
            catch (OverflowException) { return 0; }
        }

        private static string FindPreview(string directory, string file)
        {
            if (String.IsNullOrWhiteSpace(file))
                return null;
            try
            {
                string root = directory + Path.DirectorySeparatorChar;
                string path = Path.GetFullPath(Path.Combine(root, file));
                return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
            }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (IOException) { return null; }
        }
    }

    internal static class SteamLibraries
    {
        private static void AddDirectory(HashSet<string> directories, string path)
        {
            if (!String.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                directories.Add(Path.GetFullPath(path));
        }

        internal static IEnumerable<string> Find()
        {
            var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddDirectory(roots, Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string);
            AddDirectory(roots, Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string);
            AddDirectory(roots, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));

            var libraries = new HashSet<string>(roots, StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
            {
                string manifest = Path.Combine(root, @"steamapps\libraryfolders.vdf");
                try
                {
                    if (!File.Exists(manifest))
                        continue;
                    foreach (Match match in Regex.Matches(File.ReadAllText(manifest), @"""path""\s*""([^""]+)"""))
                        AddDirectory(libraries, match.Groups[1].Value.Replace(@"\\", @"\"));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return libraries;
        }

        internal static string WorkshopDirectory()
        {
            foreach (string workshop in WorkshopDirectories())
                return workshop;
            return null;
        }

        private static IEnumerable<string> WorkshopDirectories()
        {
            foreach (string library in Find())
            {
                string workshop = Path.Combine(library, @"steamapps\workshop\content\431960");
                if (Directory.Exists(workshop))
                    yield return workshop;
            }
        }

        internal static List<WallpaperSource> WorkshopProjects()
        {
            var projects = new List<WallpaperSource>();
            foreach (string workshop in WorkshopDirectories())
            {
                string[] folders;
                try { folders = Directory.GetDirectories(workshop); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }

                foreach (string folder in folders)
                {
                    string manifest = Path.Combine(folder, "project.json");
                    if (!File.Exists(manifest))
                        continue;
                    try { projects.Add(WallpaperSource.Load(manifest)); }
                    catch (InvalidDataException) { }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
                    catch (NotSupportedException) { }
                }
            }
            projects.Sort(delegate(WallpaperSource left, WallpaperSource right)
            {
                return StringComparer.CurrentCultureIgnoreCase.Compare(left.Title, right.Title);
            });
            return projects;
        }

        internal static string WallpaperEngine()
        {
            foreach (string library in Find())
            {
                string installation = Path.Combine(library, @"steamapps\common\wallpaper_engine");
                foreach (string name in new[] { "wallpaper64.exe", "wallpaper32.exe" })
                {
                    string executable = Path.Combine(installation, name);
                    if (File.Exists(executable))
                        return executable;
                }
            }
            return null;
        }
    }

    internal sealed class ScenePlayer : IDisposable
    {
        private readonly string executable;
        private readonly string windowName = "Codex Wallpaper " + Guid.NewGuid().ToString("N");
        private readonly DateTime deadline = DateTime.UtcNow.AddSeconds(20);
        private IntPtr window;
        private int appliedBrightness;
        private DateTime nextBrightnessUpdate;
        private bool appliedPause;
        private int appliedVolume = -1;

        internal ScenePlayer(string executable, string projectFile, NativeWindows.Bounds bounds)
        {
            this.executable = executable;
            if (!IsRunning())
                throw new InvalidOperationException("请先启动 Wallpaper Engine，再切回 Codex。");

            Send(String.Format(CultureInfo.InvariantCulture,
                "-control openWallpaper -file \"{0}\" -playInWindow \"{1}\" -borderless -width {2} -height {3} -x {4} -y {5}",
                projectFile, windowName, bounds.Width, bounds.Height, bounds.Left, bounds.Top));
        }

        internal IntPtr FindWindow()
        {
            if (window == IntPtr.Zero)
            {
                window = NativeWindows.FindWallpaperWindow(windowName);
                if (window != IntPtr.Zero)
                    NativeWindows.ConfigureUnderlay(window);
                else if (DateTime.UtcNow >= deadline)
                    throw new InvalidOperationException("在 20 秒内未找到 Wallpaper Engine 场景窗口。请确认 Wallpaper Engine 正在运行，并能打开此项目。");
            }
            else if (!NativeWindows.IsWindow(window))
            {
                throw new InvalidOperationException("Wallpaper Engine 场景窗口已关闭。");
            }
            return window;
        }

        internal void SetBrightness(int strength)
        {
            if (window == IntPtr.Zero || strength == appliedBrightness || DateTime.UtcNow < nextBrightnessUpdate)
                return;

            // Wallpaper Engine's built-in color controls use a neutral brightness of 50.
            // Limit the command to the independently named Codex wallpaper window.
            string enableColorOptions = strength > 0 ? "\"wec_e\":true," : "";
            string properties = "{" + enableColorOptions + "\"wec_brs\":" + (50 + strength).ToString(CultureInfo.InvariantCulture) + "}";
            Send("-control applyProperties -location \"" + windowName + "\" -properties RAW~(" + properties + ")~END");
            appliedBrightness = strength;
            nextBrightnessUpdate = DateTime.UtcNow.AddMilliseconds(200);
        }

        // Grabs the scene's current frame. PrintWindow can read the DWM-redirected surface once the
        // scene has drawn, so this yields the real picture rather than black.
        internal System.Drawing.Bitmap CaptureFrame()
        {
            if (window == IntPtr.Zero)
                return null;
            NativeWindows.Bounds bounds;
            if (!NativeWindows.GetWindowBounds(window, out bounds) || bounds.Width < 8 || bounds.Height < 8)
                return null;
            var bitmap = new System.Drawing.Bitmap(bounds.Width, bounds.Height,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                bool ok = false;
                using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                {
                    IntPtr hdc = graphics.GetHdc();
                    try { ok = NativeWindows.PrintWindowToDc(window, hdc); }
                    finally { graphics.ReleaseHdc(hdc); }
                }
                if (!ok)
                {
                    bitmap.Dispose();
                    return null;
                }
                return bitmap;
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                bitmap.Dispose();
                return null;
            }
        }

        internal void SetShown(bool shown)
        {
            if (window != IntPtr.Zero)
                NativeWindows.SetWindowShown(window, shown);
        }

        // Wallpaper Engine's CLI has a real pause: -control pause / -control play. It is global
        // (the desktop wallpaper pauses too) and takes no -location, but it genuinely freezes the
        // scene instead of hiding it.
        internal void SetPaused(bool paused)
        {
            if (window == IntPtr.Zero || appliedPause == paused)
                return;
            appliedPause = paused;
            Send("-control " + (paused ? "pause" : "play"));
        }

        // Same property channel as the project options: Wallpaper Engine stores a per-wallpaper
        // volume and applies it live.
        internal void SetVolume(int percent)
        {
            if (window == IntPtr.Zero || appliedVolume == percent)
                return;
            appliedVolume = percent;
            int level = Math.Max(0, Math.Min(100, percent));
            Send("-control applyProperties -location \"" + windowName + "\" -properties RAW~({\"volume\":" + level.ToString(CultureInfo.InvariantCulture) + "})~END");
        }

        internal bool IsReady { get { return window != IntPtr.Zero; } }

        // Live edit of a property declared by the project. Wallpaper Engine applies it immediately
        // and stores it in its own config, so the value survives a restart.
        internal void ApplyProperty(string key, string json)
        {
            if (window == IntPtr.Zero)
                return;
            string safeKey = key.Replace("\\", "\\\\").Replace("\"", "\\\"");
            Send("-control applyProperties -location \"" + windowName + "\" -properties RAW~({\"" + safeKey + "\":" + json + "})~END");
        }

        public void Dispose()
        {
            // -control pause is global, so leaving it set would freeze the desktop wallpaper after
            // this tool exits. Always release it before tearing the scene down.
            if (appliedPause && IsRunning())
                Send("-control play");
            if (window != IntPtr.Zero)
                NativeWindows.Hide(window);
            if (IsRunning())
                Send("-control closeWallpaper -location \"" + windowName + "\"");
        }

        internal static bool IsRunning()
        {
            bool running = false;
            foreach (string name in new[] { "wallpaper32", "wallpaper64" })
            {
                foreach (Process process in Process.GetProcessesByName(name))
                {
                    using (process)
                        running = true;
                }
            }
            return running;
        }

        private void Send(string arguments)
        {
            var start = new ProcessStartInfo(executable, arguments)
            {
                WorkingDirectory = Path.GetDirectoryName(executable),
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (Process process = Process.Start(start))
            {
                if (process == null)
                    throw new InvalidOperationException("无法启动 Wallpaper Engine 命令。");
            }
        }
    }
}
