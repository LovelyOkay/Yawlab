using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

using YawLab.Localization;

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
    /// Every frame sends the same small count. The cadence is a QPC absolute-time grid, and
    /// the sender runs on a dedicated highest-priority thread so scheduler jitter cannot turn
    /// the turn into visible step-jumps.
    /// </summary>
    public static class MouseInjector
    {
        public static Task<InjectionResult> SendAsync(
            long signedCounts,
            int chunkCounts,
            int interChunkDelayMs,
            IProgress<InjectionProgress> progress,
            CancellationToken token)
        {
            if (signedCounts == 0)
                return Task.FromResult(new InjectionResult());

            int direction = signedCounts > 0 ? 1 : -1;
            long total = Math.Abs(signedCounts);
            if (total > MeasurementLimits.MaxCounts)
                throw new ArgumentOutOfRangeException("signedCounts", L.Get("Inject_TooMany"));
            if (chunkCounts < 1) chunkCounts = 1;
            if (chunkCounts > 1024) chunkCounts = 1024;
            if (interChunkDelayMs < 0) interChunkDelayMs = 0;

            if (NativeMethods.InputSize != 40)
                throw new InvalidOperationException(L.Get("Inject_StructSize"));

            token.ThrowIfCancellationRequested();

            // Dedicated thread instead of the thread pool: the send loop must not compete with
            // WPF/timer work, and its priority has to stay high for the whole turn.
            var completion = new TaskCompletionSource<InjectionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try
                {
                    try
                    {
                        Thread.CurrentThread.Priority = ThreadPriority.Highest;
                    }
                    catch (Exception)
                    {
                        // Some platforms do not allow changing priority; pacing still works.
                    }

                    var result = SendCore(total, direction, chunkCounts, interChunkDelayMs, progress, token);
                    completion.TrySetResult(result);
                }
                catch (OperationCanceledException ex)
                {
                    completion.TrySetCanceled(ex.CancellationToken);
                }
                catch (Exception ex)
                {
                    completion.TrySetException(ex);
                }
            })
            {
                IsBackground = true,
                Name = "YawLab.SendInput"
            };

            thread.Start();
            return completion.Task;
        }

        private static InjectionResult SendCore(
            long total,
            int direction,
            int chunkCounts,
            int interChunkDelayMs,
            IProgress<InjectionProgress> progress,
            CancellationToken token)
        {
            long frequency;
            if (!NativeMethods.QueryPerformanceFrequency(out frequency) || frequency <= 0)
                throw new InvalidOperationException(L.Get("Inject_NoQpc"));

            long intervalTicks = interChunkDelayMs <= 0
                ? 0
                : Math.Max(1L, (long)Math.Round(interChunkDelayMs / 1000.0 * frequency));

            var stopwatch = Stopwatch.StartNew();
            long sentTotal = 0;
            int chunks = 0;
            NativeMethods.timeBeginPeriod(1);
            try
            {
                long start;
                NativeMethods.QueryPerformanceCounter(out start);
                long nextDeadline = start;

                // Constant payload per full frame. Only the very last frame is allowed to be
                // smaller, so the game never sees a large tail burst. Example: 200 @ 16 ->
                // twelve 16-count frames plus one 8-count frame.
                long fullFrames = total / chunkCounts;
                int tail = (int)(total % chunkCounts);
                long frameCount = fullFrames + (tail > 0 ? 1L : 0L);

                for (long frame = 0; frame < frameCount; frame++)
                {
                    token.ThrowIfCancellationRequested();

                    int thisChunk = frame < fullFrames ? chunkCounts : tail;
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
                            L.Get("Inject_Rejected"), error);
                    }

                    sentTotal += thisChunk;
                    chunks++;
                    if (progress != null)
                    {
                        progress.Report(new InjectionProgress { Sent = sentTotal, Total = total });
                    }

                    if (frame + 1 < frameCount && intervalTicks > 0)
                    {
                        // Absolute deadline: if a SendInput call is late, the next frame runs
                        // immediately and the following deadline keeps the original cadence.
                        nextDeadline += intervalTicks;
                        WaitUntil(nextDeadline, token);
                    }
                }

                if (sentTotal != total)
                    throw new InvalidOperationException(L.F("Inject_CountMismatch", total, sentTotal));
            }
            finally
            {
                NativeMethods.timeEndPeriod(1);
            }

            stopwatch.Stop();
            return new InjectionResult
            {
                Counts = sentTotal,
                Direction = direction,
                Chunks = chunks,
                Elapsed = stopwatch.Elapsed
            };
        }

        /// <summary>
        /// QPC busy-wait. No Thread.Sleep: sleeping rounds up to the scheduler tick and
        /// reintroduces exactly the frame-boundary jitter this loop is meant to avoid.
        /// </summary>
        private static void WaitUntil(long deadline, CancellationToken token)
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();

                long now;
                if (!NativeMethods.QueryPerformanceCounter(out now))
                    throw new InvalidOperationException(L.Get("Inject_QpcFailed"));

                long remaining = deadline - now;
                if (remaining <= 0) return;

                // Do not yield the CPU here. Thread.Yield hands control to another runnable
                // thread, which is exactly the random preemption that turns a smooth turn into
                // an occasional stall. Busy-spin the whole frame interval instead; the send
                // thread is short-lived and this is a calibration tool, not a background app.
                Thread.SpinWait(64);
            }
        }
    }

    /// <summary>Shared guard so UI and injector agree on the safe range.</summary>
    public static class MeasurementLimits
    {
        public const long MaxCounts = 2000000;
    }
}
