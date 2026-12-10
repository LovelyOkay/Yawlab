using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using YawLab.Core;

using YawLab.Localization;

namespace YawLab.Services
{
    /// <summary>All persistence is plain local files. Nothing leaves the machine.</summary>
    public sealed class LocalDataStore
    {
        public LocalDataStore()
        {
            Warnings = new List<string>();
        }

        public List<string> Warnings { get; private set; }

        public AppSettings LoadSettings()
        {
            if (!File.Exists(AppPaths.SettingsFile)) return new AppSettings();
            try
            {
                string json = File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8);
                var settings = JsonCompat.Deserialize<AppSettings>(json) ?? new AppSettings();
                Normalize(settings);
                return settings;
            }
            catch (Exception ex)
            {
                Warnings.Add(L.F("Store_SettingsCorrupt", ex.Message));
                TryBackupBrokenFile(AppPaths.SettingsFile);
                return new AppSettings();
            }
        }

        public void SaveSettings(AppSettings settings)
        {
            if (settings == null) return;
            WriteAtomic(AppPaths.SettingsFile, JsonCompat.Serialize(settings));
        }

        public List<MeasurementSample> LoadSamples()
        {
            var list = new List<MeasurementSample>();
            if (!File.Exists(AppPaths.SamplesFile)) return list;
            try
            {
                string json = File.ReadAllText(AppPaths.SamplesFile, Encoding.UTF8);
                var loaded = JsonCompat.Deserialize<List<MeasurementSample>>(json);
                if (loaded == null) return list;
                foreach (var sample in loaded)
                {
                    if (sample == null || sample.Counts <= 0) continue;
                    if (sample.Timestamp == default(DateTime)) sample.Timestamp = DateTime.Now;
                    if (sample.Yaw <= 0) sample.Yaw = SensitivityMath.YawFromCounts(sample.Counts);
                    list.Add(sample);
                }
            }
            catch (Exception ex)
            {
                Warnings.Add(L.F("Store_SamplesCorrupt", ex.Message));
                TryBackupBrokenFile(AppPaths.SamplesFile);
            }
            return list;
        }

        public void SaveSamples(IEnumerable<MeasurementSample> samples)
        {
            var list = new List<MeasurementSample>(samples ?? new MeasurementSample[0]);
            WriteAtomic(AppPaths.SamplesFile, JsonCompat.Serialize(list));
        }

        public void LoadCustomInto(GameCatalog catalog)
        {
            if (!File.Exists(AppPaths.CustomGamesFile)) return;
            try
            {
                string json = File.ReadAllText(AppPaths.CustomGamesFile, Encoding.UTF8);
                catalog.LoadCustom(json);
            }
            catch (Exception ex)
            {
                Warnings.Add(L.F("Store_PresetsCorrupt", ex.Message));
                TryBackupBrokenFile(AppPaths.CustomGamesFile);
            }
        }

        public void SaveCustom(GameCatalog catalog)
        {
            WriteAtomic(AppPaths.CustomGamesFile, catalog.SerializeCustom());
        }

        public void AppendError(string context, Exception ex)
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
                // Logging must never take down the app.
            }
        }

        private static void WriteAtomic(string path, string content)
        {
            AppPaths.Ensure();
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            string temp = path + ".tmp";
            File.WriteAllText(temp, content ?? string.Empty, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        private static void TryBackupBrokenFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                string backup = path + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Copy(path, backup, false);
            }
            catch
            {
            }
        }

        private static void Normalize(AppSettings settings)
        {
            if (settings.Dpi <= 0 || settings.Dpi > 100000) settings.Dpi = 800;
            if (settings.Theme == null) settings.Theme = string.Empty;
            if (settings.Language == null) settings.Language = string.Empty;
            if (settings.HudCorner < 0 || settings.HudCorner > 3) settings.HudCorner = 1;
            if (settings.MeasureSensitivity <= 0) settings.MeasureSensitivity = 1.0;
            if (settings.CountsPerTurn < 0) settings.CountsPerTurn = 0;
            if (settings.CountsPerTurn > MeasurementState.MaxCounts) settings.CountsPerTurn = MeasurementState.MaxCounts;
            if (settings.Step < 1) settings.Step = 50;
            if (settings.VerifyTurns < 2) settings.VerifyTurns = 2;
            if (settings.VerifyTurns > 20) settings.VerifyTurns = 20;
            if (settings.SourceHipSens <= 0) settings.SourceHipSens = 0.4;
            if (settings.SourceAdsSens <= 0) settings.SourceAdsSens = 0.4;
            if (settings.SourceAdsMultiplier <= 0) settings.SourceAdsMultiplier = 1.0;
            if (settings.TargetAdsMultiplier <= 0) settings.TargetAdsMultiplier = 1.0;
            if (settings.SourceDpi <= 0) settings.SourceDpi = 800;
            if (settings.TargetDpi <= 0) settings.TargetDpi = 800;
            if (settings.ResultPrecision < 0 || settings.ResultPrecision > 6) settings.ResultPrecision = 3;

            // Fixed frame cadence: one small constant batch per game frame. The old 64/1
            // defaults sent faster than the game could consume and built up a tail burst.
            if (settings.GameFps < 30 || settings.GameFps > 360) settings.GameFps = AppSettings.DefaultGameFps;
            settings.ChunkCounts = AppSettings.FrameChunkCounts;
            settings.InterChunkDelayMs = AppSettings.FrameIntervalMs(settings.GameFps);
            if (settings.PreDelayMs < 0) settings.PreDelayMs = 0;
            if (settings.PreDelayMs > 5000) settings.PreDelayMs = 5000;
            if (settings.PostDelayMs < 0) settings.PostDelayMs = 0;
            if (settings.PostDelayMs > 5000) settings.PostDelayMs = 5000;
            if (settings.SourceGameId == null) settings.SourceGameId = "valorant";
            if (settings.TargetGameId == null) settings.TargetGameId = "cs2";
            if (settings.LastPresetName == null) settings.LastPresetName = string.Empty;
        }
    }
}
