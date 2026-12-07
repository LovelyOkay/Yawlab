using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using YawLab.Services;

namespace YawLab.Tests
{
    /// <summary>
    /// Round-trip smoke test for the SendInput path: inject a known number of relative counts into a
    /// real WPF window's Raw Input sink and verify that the receiver accumulates exactly the same counts.
    /// The DSH desktop session may not move the visible pointer, so raw input is the reliable probe.
    /// </summary>
    internal static class InputSmoke
    {
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [STAThread]
        private static int Main()
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var window = new Window
            {
                Title = "YawLabInputSmoke",
                Width = 120,
                Height = 80,
                Left = 0,
                Top = 0,
                ShowInTaskbar = false,
                ShowActivated = true,
                Topmost = true,
                WindowStyle = WindowStyle.ToolWindow
            };
            window.Show();
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            SetForegroundWindow(hwnd);
            Thread.Sleep(200);

            int wmInput = 0;
            HwndSource source = HwndSource.FromHwnd(hwnd);
            if (source != null)
            {
                source.AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
                {
                    if (msg == 0x00FF) wmInput++;
                    return IntPtr.Zero;
                });
            }
            Console.WriteLine("hwnd=" + hwnd + " source=" + (source != null) + " foreground=" +
               (GetForegroundWindow() == hwnd));

            using (var recorder = new RawMouseRecorder(hwnd))
            {
                {
                    if (!recorder.IsRegistered)
                    {
                        Console.WriteLine("FAIL: Raw Input registration error " + recorder.RegistrationError);
                        return 1;
                    }

                    recorder.Start();

                    Task<InjectionResult> sendTask = MouseInjector.SendAsync(
                        200, 64, 1, null, CancellationToken.None);

                    var watch = Stopwatch.StartNew();
                    var frame = new DispatcherFrame();
                    var timer = new DispatcherTimer(DispatcherPriority.Background)
                    {
                        Interval = TimeSpan.FromMilliseconds(50)
                    };
                    timer.Tick += delegate
                    {
                        if ((sendTask.IsCompleted && watch.ElapsedMilliseconds >= 250) ||
                            watch.ElapsedMilliseconds > 3000)
                        {
                            timer.Stop();
                            frame.Continue = false;
                        }
                    };
                    timer.Start();
                    Dispatcher.PushFrame(frame);

                    if (sendTask.IsFaulted)
                    {
                        Console.WriteLine("FAIL: injector exception: " + sendTask.Exception.GetBaseException().Message);
                        return 1;
                    }

                    InjectionResult result = sendTask.Result;
                    ManualCaptureResult captured = recorder.Stop();
                    Console.WriteLine("injected=" + result.Counts + " chunks=" + result.Chunks +
                        " rawCounts=" + captured.Counts + " rawEvents=" + recorder.RawEventCount +
                        " wmInput=" + wmInput +
                        " elapsedMs=" + result.Elapsed.TotalMilliseconds.ToString("0.0"));

                    bool ok = result.Counts == 200 && result.Chunks == 4 && captured.Counts == 200;
                    Console.WriteLine(ok ? "PASS: SendInput -> Raw Input round-trip" : "FAIL: count mismatch");
                    return ok ? 0 : 1;
                }
            }
        }
    }
}
