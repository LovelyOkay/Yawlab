using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using YawLab.ViewModels;
using YawLab.Views;

namespace YawLab.Services
{
    /// <summary>
    /// Documentation screenshots: started with <c>--screenshots &lt;dir&gt;</c>, renders each page and the
    /// overlay to PNG files and exits. Nothing is sent to the system and settings are not changed.
    /// Rendering uses <see cref="RenderTargetBitmap"/>, so the result does not depend on the screen size.
    /// </summary>
    internal static class ScreenshotRunner
    {
        private const double Scale = 1.5;

        public static async Task RunAsync(FluentWindow window, AppHost host, string directory, string suffix)
        {
            int exitCode = 0;
            try
            {
                Directory.CreateDirectory(directory);
                // Mica is drawn by DWM and is not part of the visual tree; use a solid background.
                window.WindowBackdropType = WindowBackdropType.None;
                window.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "ApplicationBackgroundBrush");
                window.Width = 1280;
                window.Height = 860;

                await Capture(window, host, typeof(CalibratePage), Path.Combine(directory, "calibrate" + suffix + ".png"));
                await Capture(window, host, typeof(ConvertPage), Path.Combine(directory, "convert" + suffix + ".png"));
                await Capture(window, host, typeof(LibraryPage), Path.Combine(directory, "library" + suffix + ".png"));
                await Capture(window, host, typeof(SettingsPage), Path.Combine(directory, "settings" + suffix + ".png"));
                await CaptureHud(Path.Combine(directory, "hud" + suffix + ".png"));
            }
            catch (Exception ex)
            {
                App.Log("Screenshots", ex);
                exitCode = 1;
            }
            Application.Current.Shutdown(exitCode);
        }

        private static async Task Capture(Window window, AppHost host, Type page, string path)
        {
            host.Navigate(page);
            await Settle();
            Save(window, path);
        }

        private static async Task CaptureHud(string path)
        {
            var hud = new HudWindow();
            hud.Update(HudState.Waiting, "YawLab", 5143, 6, 360.0 / 5143, 2.54 * 5143 / 800,
                Localization.L.F("Hud_Footer", 7, "6", Localization.L.Get("Cal_DirectionRight"), 3));
            hud.ShowHud(1);
            await Settle();
            Save(hud, path);
            hud.Close();
        }

        private static async Task Settle()
        {
            // Let navigation, bindings, layout and the WPF-UI transitions finish.
            await Application.Current.Dispatcher.InvokeAsync(delegate { }, DispatcherPriority.ApplicationIdle);
            await Task.Delay(1200);
            await Application.Current.Dispatcher.InvokeAsync(delegate { }, DispatcherPriority.ApplicationIdle);
        }

        private static void Save(Window window, string path)
        {
            var root = window.Content as FrameworkElement ?? (FrameworkElement)window;
            double w = root.ActualWidth, h = root.ActualHeight;
            if (w < 1 || h < 1) throw new InvalidOperationException("Nothing to render for " + path);

            // Draw the window background behind the content so transparent areas are not black.
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var background = window.Background ?? Brushes.Transparent;
                dc.DrawRectangle(background, null, new Rect(0, 0, w, h));
                dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                    null, new Rect(0, 0, w, h));
            }
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(w * Scale), (int)Math.Ceiling(h * Scale),
                96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(path)) encoder.Save(stream);
        }
    }
}
