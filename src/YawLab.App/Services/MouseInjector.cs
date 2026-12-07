using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace YawLab.Services
{
    public sealed class InjectionResult
    {
        public long Counts { get; set; }
        public int Direction { get; set; }
        public int Chunks { get; set; }
        public TimeSpan Elapsed { get; set; }
    }

    public sealed class InjectionProgress
    {
        public long Sent { get; set; }
        public long Total { get; set; }
        public double Fraction { get { return Total <= 0 ? 0 : (double)Sent / Total; } }
    }

    public sealed class InjectionException : Exception
    {
        public InjectionException(string message, int win32Error) : base(message)
        {
            Win32Error = win32Error;
        }

        public int Win32Error { get; private set; }
    }

    /// <summary>
    /// Relative mouse movement only: MOUSEEVENTF_MOVE with no absolute coordinates.
    /// SendInput feeds the same raw-input path as a physical mouse for normal Windows games.
    /// </summary>
    public static class MouseInjector
    {
        public static async Task<InjectionResult> SendAsync(
            long signedCounts,
            int chunkCounts,
            int interChunkDelayMs,
            IProgress<InjectionProgress> progress,
            CancellationToken token)
        {
            if (signedCounts == 0) return new InjectionResult();

            int direction = signedCounts > 0 ? 1 : -1;
            long total = Math.Abs(signedCounts);
            if (total > MeasurementLimits.MaxCounts)
                throw new ArgumentOutOfRangeException("signedCounts", "单次发送的 count 超出上限。");
            if (chunkCounts < 1) chunkCounts = 1;
            if (chunkCounts > 1024) chunkCounts = 1024;
            if (interChunkDelayMs < 0) interChunkDelayMs = 0;

            if (NativeMethods.InputSize != 40)
                throw new InvalidOperationException("SendInput 结构大小异常，请使用 x64 版本。");

            var stopwatch = Stopwatch.StartNew();
            long sentTotal = 0;
            int chunks = 0;
            NativeMethods.timeBeginPeriod(1);
            try
            {
                long remaining = total;
                while (remaining > 0)
                {
                    token.ThrowIfCancellationRequested();
                    int thisChunk = (int)Math.Min(remaining, chunkCounts);
                    var inputs = new NativeMethods.INPUT[1];
                    inputs[0].type = NativeMethods.INPUT_MOUSE;
                    inputs[0].mi.dx = direction * thisChunk;
                    inputs[0].mi.dy = 0;
                    inputs[0].mi.mouseData = 0;
                    inputs[0].mi.dwFlags = NativeMethods.MOUSEEVENTF_MOVE;
                    inputs[0].mi.time = 0;
                    inputs[0].mi.dwExtraInfo = IntPtr.Zero;

                    uint inserted = NativeMethods.SendInput(1, inputs, NativeMethods.InputSize);
                    if (inserted != 1)
                    {
                        int error = Marshal.GetLastWin32Error();
                        throw new InjectionException(
                            "SendInput 没有接受这段相对移动。请检查是否被安全软件/反作弊拦截，或尝试以管理员身份运行。", error);
                    }

                    remaining -= thisChunk;
                    sentTotal += thisChunk;
                    chunks++;
                    if (progress != null)
                    {
                        progress.Report(new InjectionProgress { Sent = sentTotal, Total = total });
                    }

                    if (remaining > 0 && interChunkDelayMs > 0)
                    {
                        await Task.Delay(interChunkDelayMs, token).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                NativeMethods.timeEndPeriod(1);
            }

            stopwatch.Stop();
            return new InjectionResult
            {
                Counts = total,
                Direction = direction,
                Chunks = chunks,
                Elapsed = stopwatch.Elapsed
            };
        }
    }

    /// <summary>Shared guard so UI and injector agree on the safe range.</summary>
    public static class MeasurementLimits
    {
        public const long MaxCounts = 2000000;
    }
}
