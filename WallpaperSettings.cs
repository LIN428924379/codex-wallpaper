using System;
using System.IO;
using System.Web.Script.Serialization;

namespace CodexWallpaper
{
    internal sealed class WallpaperSettings
    {
        internal const int MinimumStrength = 8;
        internal const int DefaultStrength = 22;
        internal const int MaximumStrength = 55;
        internal const int MaximumShade = 30;
        internal const int MaximumBrightness = 20;

        public string Source { get; set; }
        public string Engine { get; set; }
        public bool Enabled { get; set; }
        public int Strength { get; set; }
        public int Shade { get; set; }
        public int Brightness { get; set; }
        public int Volume { get; set; }
        public int WindowWidth { get; set; }
        public int WindowHeight { get; set; }
        public int AppearanceVersion { get; set; }
        public bool FitEntireMedia { get; set; }

        public WallpaperSettings()
        {
            Strength = DefaultStrength;
            Brightness = 8;
            Volume = 100;
        }

        internal static WallpaperSettings Load(string path)
        {
            try
            {
                if (File.Exists(path) && new FileInfo(path).Length <= 64 * 1024)
                {
                    var saved = new JavaScriptSerializer().Deserialize<WallpaperSettings>(File.ReadAllText(path));
                    if (saved != null)
                    {
                        saved.Strength = Math.Max(MinimumStrength, Math.Min(MaximumStrength, saved.Strength));
                        if (saved.AppearanceVersion == 0)
                            saved.Shade = (int)Math.Round(saved.Shade / 4.0);
                        saved.Shade = Math.Max(0, Math.Min(MaximumShade, saved.Shade));
                        saved.Brightness = Math.Max(0, Math.Min(MaximumBrightness, saved.Brightness));
                        saved.Volume = Math.Max(0, Math.Min(100, saved.Volume));
                        return saved;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            return new WallpaperSettings();
        }

        internal void Save(string path)
        {
            AppearanceVersion = 1;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            try
            {
                File.WriteAllText(temporary, new JavaScriptSerializer().Serialize(this));
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
