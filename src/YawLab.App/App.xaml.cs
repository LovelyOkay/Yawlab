using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using YawLab.Localization;
using YawLab.Services;
using YawLab.ViewModels;
using YawLab.Views;

namespace YawLab
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
            base.OnStartup(e);

            var host = AppHost.Create();
            L.Apply(host.Settings.Language);
            host.Initialize();
            ThemeHelper.Apply(host.Settings.Theme);

            var window = new MainWindow(host);
            MainWindow = window;
            window.Show();
        }

        internal static void Log(string context, Exception ex)
        {
            try
            {
                AppPaths.Ensure();
                var builder = new StringBuilder();
                builder.AppendLine("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + context);
                if (ex != null) builder.AppendLine(ex.ToString());
                builder.AppendLine();
                File.AppendAllText(AppPaths.LogFile, builder.ToString(), Encoding.UTF8);
            }
            catch
            {
            }
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Log("DispatcherUnhandledException", e.Exception);
            MessageBox.Show(L.F("Error_Unhandled", e.Exception.Message, AppPaths.LogFile),
                "YawLab", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
        }

        private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Log("AppDomain.UnhandledException", e.ExceptionObject as Exception);
        }

        private static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            Log("UnobservedTaskException", e.Exception);
            e.SetObserved();
        }
    }
}
