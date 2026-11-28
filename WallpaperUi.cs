using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace CodexWallpaper
{
    internal static class WallpaperUi
    {
        internal static Grid LoadView(string resource, Window window)
        {
            Grid view;
            using (Stream markup = typeof(WallpaperUi).Assembly.GetManifestResourceStream(resource))
                view = (Grid)XamlReader.Load(markup);
            using (Stream theme = typeof(WallpaperUi).Assembly.GetManifestResourceStream("WallpaperTheme.xaml"))
                view.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(theme));

            window.WindowStyle = WindowStyle.None;
            window.ResizeMode = ResizeMode.CanResize;
            window.Title = "CodexWallpaper";
            window.MinWidth = 500;
            window.MinHeight = 520;
            window.MaxWidth = SystemParameters.WorkArea.Width;
            window.MaxHeight = SystemParameters.WorkArea.Height;
            window.Background = Brushes.Transparent;
            window.Foreground = (Brush)view.Resources["Ink"];
            window.FontFamily = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
            window.FontSize = 14;
            WindowChrome.SetWindowChrome(window, new WindowChrome
            {
                CaptionHeight = 52,
                // A resize border is what makes a WindowStyle.None window draggable at its edges.
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                UseAeroCaptionButtons = false
            });
            window.Content = view;
            return view;
        }

        internal static T Find<T>(Grid view, string name) where T : FrameworkElement
        {
            return (T)view.FindName(name);
        }

        internal static void UpdatePreview(Border target, FrameworkElement placeholder, WallpaperSource source, int pixelWidth)
        {
            if (source != null && source.PreviewPath != null)
            {
                try
                {
                    using (FileStream stream = File.OpenRead(source.PreviewPath))
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.DecodePixelWidth = pixelWidth;
                        bitmap.StreamSource = stream;
                        bitmap.EndInit();
                        bitmap.Freeze();
                        target.Background = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
                        placeholder.Visibility = Visibility.Collapsed;
                        return;
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (FileFormatException) { }
                catch (NotSupportedException) { }
            }
            target.SetResourceReference(Border.BackgroundProperty, "PreviewFill");
            placeholder.Visibility = Visibility.Visible;
        }
    }
}
