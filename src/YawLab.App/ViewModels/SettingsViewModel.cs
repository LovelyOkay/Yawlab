using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wpf.Ui.Controls;
using YawLab.Core;
using YawLab.Localization;
using YawLab.Services;

namespace YawLab.ViewModels
{
    public sealed partial class SettingsViewModel : ObservableObject
    {
        private static readonly string[] Themes = { ThemeHelper.System, ThemeHelper.Light, ThemeHelper.Dark };
        private static readonly string[] Languages = { L.System, L.Chinese, L.English };
        private readonly AppHost _host;
        private readonly AppSettings _settings;
        private readonly string _startLanguage;

        public SettingsViewModel(AppHost host)
        {
            _host = host;
            _settings = host.Settings;
            _startLanguage = _settings.Language ?? string.Empty;
            _themeIndex = Math.Max(0, Array.IndexOf(Themes, (_settings.Theme ?? string.Empty).ToLowerInvariant()));
            _languageIndex = Math.Max(0, Array.IndexOf(Languages, _startLanguage));
            _hudCorner = _settings.HudCorner;
            _chunkCounts = _settings.ChunkCounts;
            _interChunkDelayMs = _settings.InterChunkDelayMs;
            _preDelayMs = _settings.PreDelayMs;
            _postDelayMs = _settings.PostDelayMs;
            _resultPrecision = _settings.ResultPrecision;
        }

        public string[] ThemeOptions
        {
            get { return new[] { L.Get("Settings_ThemeSystem"), L.Get("Settings_ThemeLight"), L.Get("Settings_ThemeDark") }; }
        }

        /// <summary>Language names are written in their own language so anyone can find theirs.</summary>
        public string[] LanguageOptions
        {
            get { return new[] { L.Get("Settings_LanguageSystem"), "简体中文", "English" }; }
        }

        public string[] CornerOptions
        {
            get
            {
                return new[]
                {
                    L.Get("Settings_CornerTopLeft"), L.Get("Settings_CornerTopRight"),
                    L.Get("Settings_CornerBottomLeft"), L.Get("Settings_CornerBottomRight")
                };
            }
        }

        public CalibrationViewModel Calibration { get { return _host.Calibration; } }

        [ObservableProperty] private int _themeIndex;
        [ObservableProperty] [NotifyPropertyChangedFor(nameof(RestartRequired))] private int _languageIndex;
        [ObservableProperty] private int _hudCorner;
        [ObservableProperty] private double? _chunkCounts;
        [ObservableProperty] private double? _interChunkDelayMs;
        [ObservableProperty] private double? _preDelayMs;
        [ObservableProperty] private double? _postDelayMs;
        [ObservableProperty] private double? _resultPrecision;

        public bool RestartRequired
        {
            get { return !string.Equals(Languages[Math.Max(0, LanguageIndex)], _startLanguage, StringComparison.Ordinal); }
        }

        public string SendSummary
        {
            get
            {
                return L.F("Settings_SendSummary", _settings.ChunkCounts, _settings.InterChunkDelayMs,
                    _settings.PreDelayMs, _settings.PostDelayMs);
            }
        }

        public string DataPath
        {
            get
            {
                return AppPaths.Root + "  " + L.Get(AppPaths.IsPortable ? "Settings_Portable" : "Settings_NotPortable");
            }
        }

        public string VersionText
        {
            get
            {
                var version = typeof(SettingsViewModel).Assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>();
                return "YawLab " + (version != null ? version.InformationalVersion : string.Empty);
            }
        }

        partial void OnThemeIndexChanged(int value)
        {
            _settings.Theme = Themes[Math.Max(0, Math.Min(Themes.Length - 1, value))];
            ThemeHelper.Apply(_settings.Theme);
            _host.ScheduleSave();
        }

        partial void OnLanguageIndexChanged(int value)
        {
            _settings.Language = Languages[Math.Max(0, Math.Min(Languages.Length - 1, value))];
            _host.ScheduleSave();
        }

        partial void OnHudCornerChanged(int value)
        {
            _settings.HudCorner = Math.Max(0, Math.Min(3, value));
            _host.ScheduleSave();
            _host.Calibration.RepositionHud();
        }

        partial void OnChunkCountsChanged(double? value)
        {
            if (value >= 1) _settings.ChunkCounts = (int)Math.Min(100000, Math.Round(value.Value));
            SendChanged();
        }

        partial void OnInterChunkDelayMsChanged(double? value)
        {
            if (value >= 0) _settings.InterChunkDelayMs = (int)Math.Min(1000, Math.Round(value.Value));
            SendChanged();
        }

        partial void OnPreDelayMsChanged(double? value)
        {
            if (value >= 0) _settings.PreDelayMs = (int)Math.Min(10000, Math.Round(value.Value));
            SendChanged();
        }

        partial void OnPostDelayMsChanged(double? value)
        {
            if (value >= 0) _settings.PostDelayMs = (int)Math.Min(10000, Math.Round(value.Value));
            SendChanged();
        }

        partial void OnResultPrecisionChanged(double? value)
        {
            if (value.HasValue) _settings.ResultPrecision = (int)Math.Max(0, Math.Min(6, Math.Round(value.Value)));
            _host.ScheduleSave();
            _host.Convert.Recalculate();
        }

        private void SendChanged()
        {
            OnPropertyChanged(nameof(SendSummary));
            _host.ScheduleSave();
        }

        [RelayCommand]
        private void Restart()
        {
            _host.SaveSettingsNow();
            try
            {
                string exe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exe)) Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                _host.Notify(L.F("Error_Restart", ex.Message), ControlAppearance.Danger);
            }
        }

        [RelayCommand]
        private void OpenDataFolder()
        {
            try
            {
                AppPaths.OpenDataFolder();
            }
            catch (Exception ex)
            {
                _host.Notify(L.F("Error_OpenData", ex.Message), ControlAppearance.Danger);
            }
        }
    }
}
