using System;
using System.Diagnostics;
using System.IO;

namespace YawLab.Services
{
    public static class AppPaths
    {
        private static readonly object Sync = new object();
        private static string _root;

        public static string ExeDirectory
        {
            get
            {
                string location = System.Reflection.Assembly.GetEntryAssembly() != null
                    ? System.Reflection.Assembly.GetEntryAssembly().Location
                    : Process.GetCurrentProcess().MainModule.FileName;
                return Path.GetDirectoryName(location);
            }
        }

        public static string Root
        {
            get
            {
                lock (Sync)
                {
                    if (_root != null) return _root;
                    bool portable = false;
                    try
                    {
                        portable = File.Exists(Path.Combine(ExeDirectory, "portable.txt"));
                    }
                    catch
                    {
                        portable = false;
                    }
                    _root = portable
                        ? Path.Combine(ExeDirectory, "YawLabData")
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YawLab");
                    return _root;
                }
            }
        }

        public static string SettingsFile { get { return Path.Combine(Root, "settings.json"); } }
        public static string SamplesFile { get { return Path.Combine(Root, "samples.json"); } }
        public static string CustomGamesFile { get { return Path.Combine(Root, "custom-games.json"); } }
        public static string LogFile { get { return Path.Combine(Root, "error.log"); } }

        public static bool IsPortable
        {
            get
            {
                try { return File.Exists(Path.Combine(ExeDirectory, "portable.txt")); }
                catch { return false; }
            }
        }

        public static void Ensure()
        {
            Directory.CreateDirectory(Root);
        }

        public static void OpenDataFolder()
        {
            Ensure();
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "\"" + Root + "\"",
                UseShellExecute = true
            });
        }
    }
}
