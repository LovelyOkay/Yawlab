using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;

using YawLab.Localization;

namespace YawLab.Services
{
    public sealed class ManualCaptureResult
    {
        public long Counts { get; set; }
        public TimeSpan Duration { get; set; }
        public DateTime StartedAt { get; set; }
    }

    /// <summary>
    /// Fallback mode: records physical mouse dx through WM_INPUT. Injected SendInput movement is
    /// not counted because recording is never active while the app sends a test turn.
    /// </summary>
    public sealed class RawMouseRecorder : IDisposable
    {
        private readonly IntPtr _hwnd;
        private readonly HwndSource _source;
        private readonly HwndSourceHook _hook;
        private readonly object _sync = new object();
        private bool _registered;
        private long _accumulated;
        private bool _recording;
        private DateTime _startedAt;
        private Stopwatch _stopwatch;
        private int _rawEventCount;

        public RawMouseRecorder(IntPtr hwnd)
        {
            _hwnd = hwnd;
            _hook = WndProc;
            _source = HwndSource.FromHwnd(hwnd);
            if (_source != null) _source.AddHook(_hook);

            var devices = new[]
            {
                new NativeMethods.RAWINPUTDEVICE
                {
                    usUsagePage = NativeMethods.HID_USAGE_PAGE_GENERIC,
                    usUsage = NativeMethods.HID_USAGE_GENERIC_MOUSE,
                    dwFlags = NativeMethods.RIDEV_INPUTSINK,
                    hwndTarget = hwnd
                }
            };
            _registered = NativeMethods.RegisterRawInputDevices(devices, 1,
                Marshal.SizeOf(typeof(NativeMethods.RAWINPUTDEVICE)));
            if (!_registered)
            {
                RegistrationError = Marshal.GetLastWin32Error();
            }
        }

        public bool IsRegistered { get { return _registered; } }
        public int RegistrationError { get; private set; }
        public int RawEventCount { get { return Interlocked.CompareExchange(ref _rawEventCount, 0, 0); } }
        public bool IsRecording { get { return _recording; } }

        public long LiveCounts
        {
            get { return Interlocked.Read(ref _accumulated); }
        }

        public TimeSpan LiveDuration
        {
            get
            {
                var watch = _stopwatch;
                return watch == null ? TimeSpan.Zero : watch.Elapsed;
            }
        }

        public void Start()
        {
            if (!_registered)
                throw new InvalidOperationException(L.F("Raw_RegisterFailed", RegistrationError));
            Interlocked.Exchange(ref _accumulated, 0);
            Interlocked.Exchange(ref _rawEventCount, 0);
            _startedAt = DateTime.Now;
            _stopwatch = Stopwatch.StartNew();
            _recording = true;
        }

        public ManualCaptureResult Stop()
        {
            if (!_recording) return null;
            _recording = false;
            var watch = _stopwatch;
            if (watch != null) watch.Stop();
            return new ManualCaptureResult
            {
                Counts = Interlocked.Read(ref _accumulated),
                Duration = watch == null ? TimeSpan.Zero : watch.Elapsed,
                StartedAt = _startedAt
            };
        }

        public void Cancel()
        {
            _recording = false;
            if (_stopwatch != null) _stopwatch.Stop();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_INPUT)
            {
                ReadRawInput(lParam);
            }
            return IntPtr.Zero;
        }

        private void ReadRawInput(IntPtr lParam)
        {
            try
            {
                int headerSize = NativeMethods.RawInputHeaderSize;
                uint size = 0;
                uint result = NativeMethods.GetRawInputData(lParam, NativeMethods.RID_INPUT, IntPtr.Zero,
                    ref size, headerSize);
                if (result == uint.MaxValue || size == 0) return;

                var buffer = new byte[size];
                GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                try
                {
                    uint read = NativeMethods.GetRawInputData(lParam, NativeMethods.RID_INPUT,
                        handle.AddrOfPinnedObject(), ref size, headerSize);
                    if (read == uint.MaxValue || read < headerSize) return;

                    uint type = BitConverter.ToUInt32(buffer, 0);
                    if (type != NativeMethods.RIM_TYPEMOUSE) return;
                    if (buffer.Length < headerSize + 20) return;

                    ushort flags = BitConverter.ToUInt16(buffer, headerSize);
                    const ushort MOUSE_MOVE_ABSOLUTE = 0x0001;
                    if ((flags & MOUSE_MOVE_ABSOLUTE) != 0) return;

                    int lastX = BitConverter.ToInt32(buffer, headerSize + 12);
                    if (lastX == 0) return;

                    Interlocked.Increment(ref _rawEventCount);
                    if (_recording)
                    {
                        Interlocked.Add(ref _accumulated, Math.Abs((long)lastX));
                    }
                }
                finally
                {
                    handle.Free();
                }
            }
            catch
            {
                // A malformed WM_INPUT must not kill the recorder.
            }
        }

        public void Dispose()
        {
            _recording = false;
            if (_source != null && _hook != null) _source.RemoveHook(_hook);
            if (_registered)
            {
                var devices = new[]
                {
                    new NativeMethods.RAWINPUTDEVICE
                    {
                        usUsagePage = NativeMethods.HID_USAGE_PAGE_GENERIC,
                        usUsage = NativeMethods.HID_USAGE_GENERIC_MOUSE,
                        dwFlags = NativeMethods.RIDEV_REMOVE,
                        hwndTarget = IntPtr.Zero
                    }
                };
                NativeMethods.RegisterRawInputDevices(devices, 1,
                    Marshal.SizeOf(typeof(NativeMethods.RAWINPUTDEVICE)));
                _registered = false;
            }
        }
    }
}
