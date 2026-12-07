using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;

namespace YawLab.Services
{
    public static class SystemChecks
    {
        public static bool IsMouseAccelerationEnabled()
        {
            var values = new int[3];
            bool ok = NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETMOUSE, 0, values, 0);
            return ok && values[2] != 0;
        }

        public static string ForegroundProcessName(out int processId)
        {
            processId = 0;
            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return string.Empty;
            uint pid;
            NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
            processId = (int)pid;
            try
            {
                return Process.GetProcessById((int)pid).ProcessName;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static bool IsForegroundProcess(string processName)
        {
            int pid;
            string current = ForegroundProcessName(out pid);
            return !string.IsNullOrEmpty(current) &&
                string.Equals(current, processName, StringComparison.OrdinalIgnoreCase);
        }

        public static void ApplyDarkTitleBar(Window window)
        {
            if (window == null) return;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return;
                int enabled = 1;
                int result = NativeMethods.DwmSetWindowAttribute(hwnd,
                    NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int));
                if (result != 0)
                {
                    NativeMethods.DwmSetWindowAttribute(hwnd,
                        NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref enabled, sizeof(int));
                }
            }
            catch
            {
            }
        }
    }
}
