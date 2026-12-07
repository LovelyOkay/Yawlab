using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using YawLab.Services;

namespace YawLab
{
    public sealed class App : Application
    {
        [STAThread]
        public static void Main()
        {
            var app = new App();
            app.Initialize();
            app.Run(new YawLab.UI.MainWindow());
        }

        private void Initialize()
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        }

        private static void Log(string context, Exception ex)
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
            MessageBox.Show("YawLab 遇到一个界面异常：\n\n" + e.Exception.Message +
                "\n\n详细信息已写入：\n" + AppPaths.LogFile +
                "\n\n可以继续使用；如果界面异常，请重启程序。",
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
