using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace YawLab.Services
{
    /// <summary>
    /// Fallback recorder for manual mode. Unlike Raw Input, a WH_MOUSE_LL hook is delivered
    /// process-wide even while the game owns the foreground and its raw-input device. It measures
    /// the screen-space path, so it is a best-effort initial estimate, not a replacement for the
    /// synthetic-turn measurement. The hook never injects anything and never touches the game process.
    /// </summary>
    public sealed class LowLevelMouseRecorder : IDisposable
    {
        private const int WH_MOUSE_LL = 14;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int HC_ACTION = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string moduleName);

        private readonly HookProc _proc;
        private IntPtr _hook;
        private bool _recording;
        private bool _hasLastPoint;
        private POINT _lastPoint;
        private long _accumulated;
        private long _moveEvents;
        private DateTime _startedAt;
        private Stopwatch _stopwatch;

        public LowLevelMouseRecorder()
        {
            _proc = HookCallback;
        }

        public bool IsInstalled { get { return _hook != IntPtr.Zero; } }
        public int InstallError { get; private set; }
        public long LiveCounts { get { return Interlocked.Read(ref _accumulated); } }
        public long MoveEvents { get { return Interlocked.Read(ref _moveEvents); } }

        public TimeSpan LiveDuration
        {
            get
            {
                var watch = _stopwatch;
                return watch == null ? TimeSpan.Zero : watch.Elapsed;
            }
        }

        public bool EnsureInstalled()
        {
            if (_hook == IntPtr.Zero)
            {
                _hook = SetWindowsHookEx(WH_MOUSE_LL, _proc, GetModuleHandle(null), 0);
                if (_hook == IntPtr.Zero)
                {
                    InstallError = Marshal.GetLastWin32Error();
                    return false;
                }
            }
            return true;
        }

        public bool Start()
        {
            if (!EnsureInstalled()) return false;

            Interlocked.Exchange(ref _accumulated, 0);
            Interlocked.Exchange(ref _moveEvents, 0);
            _hasLastPoint = false;
            _startedAt = DateTime.Now;
            _stopwatch = Stopwatch.StartNew();
            _recording = true;
            return true;
        }

        public ManualCaptureResult Stop()
        {
            if (!_recording) return null;
            _recording = false;
            var watch = _stopwatch;
            if (watch != null) watch.Stop();
            var result = new ManualCaptureResult
            {
                Counts = Interlocked.Read(ref _accumulated),
                Duration = watch == null ? TimeSpan.Zero : watch.Elapsed,
                StartedAt = _startedAt
            };
            return result;
        }

        public void Cancel()
        {
            _recording = false;
            if (_stopwatch != null) _stopwatch.Stop();
        }

        private void Unhook()
        {
            if (_hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hook);
                _hook = IntPtr.Zero;
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= HC_ACTION && _recording && wParam == (IntPtr)WM_MOUSEMOVE)
            {
                try
                {
                    var data = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                    if (!_hasLastPoint)
                    {
                        _lastPoint = data.pt;
                        _hasLastPoint = true;
                    }
                    else
                    {
                        int dx = data.pt.X - _lastPoint.X;
                        _lastPoint = data.pt;
                        if (dx != 0)
                        {
                            Interlocked.Add(ref _accumulated, Math.Abs((long)dx));
                            Interlocked.Increment(ref _moveEvents);
                        }
                    }
                }
                catch
                {
                    // A malformed low-level packet must not break the hook chain.
                }
            }
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            Cancel();
            Unhook();
        }
    }
}
