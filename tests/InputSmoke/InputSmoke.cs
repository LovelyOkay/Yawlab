using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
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

                    // 200 counts at a constant 96/frame: 96/96/8. The full frames must all be
                    // equal; only the last frame is allowed to be smaller.
                    var sent = new List<long>();
                    var progress = new Progress<InjectionProgress>(p => sent.Add(p.Sent));
                    Task<InjectionResult> sendTask = MouseInjector.SendAsync(
                        200, 96, 7, progress, CancellationToken.None);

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

                    var frameSizes = new List<int>();
                    long previous = 0;
                    foreach (long current in sent)
                    {
                        frameSizes.Add((int)(current - previous));
                        previous = current;
                    }

                    Console.WriteLine("injected=" + result.Counts + " chunks=" + result.Chunks +
                        " frames=" + string.Join("/", frameSizes) +
                        " rawCounts=" + captured.Counts + " rawEvents=" + recorder.RawEventCount +
                        " wmInput=" + wmInput +
                        " elapsedMs=" + result.Elapsed.TotalMilliseconds.ToString("0.0"));

                    bool constantFullFrames = frameSizes.Count == 3 &&
                        frameSizes[0] == 96 && frameSizes[1] == 96 && frameSizes[2] == 8;
                    bool ok = result.Counts == 200 && result.Chunks == 3 &&
                        captured.Counts == 200 && constantFullFrames;
                    Console.WriteLine(ok ? "PASS: SendInput -> Raw Input round-trip" : "FAIL: count mismatch");
                    return ok ? 0 : 1;
                }
            }
        }
    }
}
