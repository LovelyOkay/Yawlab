using System;
using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wpf.Ui.Controls;
using YawLab.Core;
using YawLab.Localization;

namespace YawLab.ViewModels
{
    public sealed partial class ConvertViewModel : ObservableObject
    {
        private readonly AppHost _host;
        private readonly AppSettings _settings;
        private bool _suppress;

        public ConvertViewModel(AppHost host)
        {
            _host = host;
            _settings = host.Settings;
            _suppress = true;
            _isAds = _settings.AdsMode;
            _sourceDpi = _settings.SourceDpi;
            _targetDpi = _settings.TargetDpi;
            _sourceHip = _settings.SourceHipSens;
            _sourceAds = _settings.SourceAdsSens;
            _sourceAdsMultiplier = _settings.SourceAdsMultiplier;
            _targetAdsMultiplier = _settings.TargetAdsMultiplier;
            _precision = _settings.ResultPrecision;
            _source = host.FindGame(_settings.SourceGameId) ?? (host.Games.Count > 0 ? host.Games[0] : null);
            _target = host.FindGame(_settings.TargetGameId) ?? (host.Games.Count > 1 ? host.Games[1] : _source);
            _suppress = false;
            host.GamesChanged += OnGamesChanged;
            Recalculate();
        }

        public ObservableCollection<GameItem> Games { get { return _host.Games; } }

        [ObservableProperty] private GameItem _source;
        [ObservableProperty] private GameItem _target;
        [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsHip))] private bool _isAds;
        [ObservableProperty] private double? _sourceDpi;
        [ObservableProperty] private double? _targetDpi;
        [ObservableProperty] private double? _sourceHip;
        [ObservableProperty] private double? _sourceAds;
        [ObservableProperty] private double? _sourceAdsMultiplier;
        [ObservableProperty] private double? _targetAdsMultiplier;

        public bool IsHip
        {
            get { return !IsAds; }
            set { IsAds = !value; }
        }

        [ObservableProperty] private string _resultLabel;
        [ObservableProperty] private string _resultText;
        [ObservableProperty] private string _roundedText;
        [ObservableProperty] private string _sourceInfo;
        [ObservableProperty] private string _targetInfo;
        [ObservableProperty] private string _sourceCmText;
        [ObservableProperty] private string _targetCmText;
        [ObservableProperty] private string _matchText;
        [ObservableProperty] private string _matchMessage;
        [ObservableProperty] private InfoBarSeverity _matchSeverity;
        [ObservableProperty] private string _formulaText;
        [ObservableProperty] private string _sourceYawText;
        [ObservableProperty] private string _targetYawText;
        [ObservableProperty] private string _formulaYaw;
        [ObservableProperty] private string _formulaCm;
        [ObservableProperty] private string _formulaConvert;
        [ObservableProperty] private string _formulaCheck;
        [ObservableProperty] private double? _precision;

        partial void OnPrecisionChanged(double? value)
        {
            if (!value.HasValue) return;
            _settings.ResultPrecision = (int)Math.Max(0, Math.Min(6, Math.Round(value.Value)));
            _host.ScheduleSave();
            Recalculate();
        }
        private ConversionResult _last;

        partial void OnSourceChanged(GameItem value)
        {
            if (_suppress || value == null) return;
            _settings.SourceGameId = value.Id;
            _suppress = true;
            SourceAdsMultiplier = value.Preset.AdsMultiplier > 0 ? value.Preset.AdsMultiplier : 1.0;
            _suppress = false;
            Changed();
        }

        partial void OnTargetChanged(GameItem value)
        {
            if (_suppress || value == null) return;
            _settings.TargetGameId = value.Id;
            _suppress = true;
            TargetAdsMultiplier = value.Preset.AdsMultiplier > 0 ? value.Preset.AdsMultiplier : 1.0;
            _suppress = false;
            Changed();
        }

        partial void OnIsAdsChanged(bool value) { Changed(); }
        partial void OnSourceDpiChanged(double? value) { Changed(); }
        partial void OnTargetDpiChanged(double? value) { Changed(); }
        partial void OnSourceHipChanged(double? value) { Changed(); }
        partial void OnSourceAdsChanged(double? value) { Changed(); }
        partial void OnSourceAdsMultiplierChanged(double? value) { Changed(); }
        partial void OnTargetAdsMultiplierChanged(double? value) { Changed(); }

        private void Changed()
        {
            if (_suppress) return;
            _settings.AdsMode = IsAds;
            if (SourceDpi > 0) _settings.SourceDpi = SourceDpi.Value;
            if (TargetDpi > 0) _settings.TargetDpi = TargetDpi.Value;
            if (SourceHip > 0) _settings.SourceHipSens = SourceHip.Value;
            if (SourceAds > 0) _settings.SourceAdsSens = SourceAds.Value;
            if (SourceAdsMultiplier > 0) _settings.SourceAdsMultiplier = SourceAdsMultiplier.Value;
            if (TargetAdsMultiplier > 0) _settings.TargetAdsMultiplier = TargetAdsMultiplier.Value;
            if (Source != null) _settings.SourceGameId = Source.Id;
            if (Target != null) _settings.TargetGameId = Target.Id;
            _host.ScheduleSave();
            Recalculate();
        }

        public void Recalculate()
        {
            if (Source == null || Target == null) return;
            int precision = Math.Max(0, Math.Min(6, _settings.ResultPrecision));
            var result = SensitivityConversion.Compute(new ConversionInput
            {
                Source = Source.Preset,
                Target = Target.Preset,
                Ads = IsAds,
                SourceSensitivity = Num.Positive(IsAds ? SourceAds : SourceHip, 0),
                SourceDpi = Num.Positive(SourceDpi, 800),
                TargetDpi = Num.Positive(TargetDpi, 800),
                SourceAdsMultiplier = Num.Positive(SourceAdsMultiplier, 1.0),
                TargetAdsMultiplier = Num.Positive(TargetAdsMultiplier, 1.0)
            });
            _last = result;
            ResultLabel = L.F(IsAds ? "Convert_ResultAds" : "Convert_ResultHip", Target.Name);
            SourceInfo = Source.Detail;
            TargetInfo = Target.Detail;
            if (result == null || !result.IsValid)
            {
                ResultText = "—";
                RoundedText = L.Get("Convert_Invalid");
                SourceCmText = "—";
                TargetCmText = "—";
                SourceYawText = "—";
                TargetYawText = "—";
                FormulaYaw = FormulaCm = FormulaConvert = FormulaCheck = string.Empty;
                MatchSeverity = InfoBarSeverity.Warning;
                MatchText = L.Get("Convert_Invalid");
                MatchMessage = string.Empty;
                FormulaText = L.Get("Convert_Formula");
                CopyCommand.NotifyCanExecuteChanged();
                return;
            }
            ResultText = Num.F(result.TargetSensitivity, precision);
            RoundedText = L.F("Convert_FullValue", Num.F(result.TargetSensitivity, 8));
            SourceCmText = Num.F(result.SourceCm360, 2);
            TargetCmText = Num.F(result.TargetCm360, 2);
            MatchSeverity = result.CmMatches ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
            MatchText = result.CmMatches
                ? L.F("Convert_Match", Num.F(result.SourceCm360, 2))
                : L.F("Convert_Mismatch", Num.F(result.DeltaCm, 3));
            MatchMessage = L.Get(result.CmMatches ? "Convert_MatchMessage" : "Convert_MismatchMessage");
            double delta = Math.Abs(result.DeltaCm) < 0.0005 ? 0.0 : result.DeltaCm;
            SourceYawText = Num.F(result.SourceYaw, 6);
            TargetYawText = Num.F(result.TargetYaw, 6);
            FormulaYaw = L.F("Convert_FormulaYawLine", Num.F(result.SourceYaw, 6), Num.F(result.TargetYaw, 6));
            FormulaCm = "2.54 × 360 ÷ (" + Num.F(result.SourceSensitivity, 4) + " × " + Num.F(result.SourceYaw, 6) + " × " +
                Num.F(result.SourceDpi, 0) + ") = " + Num.F(result.SourceCm360, 3);
            FormulaConvert = Num.F(result.SourceSensitivity, 4) + " × (" + Num.F(result.SourceYaw, 6) + " × " + Num.F(result.SourceDpi, 0) +
                ") ÷ (" + Num.F(result.TargetYaw, 6) + " × " + Num.F(result.TargetDpi, 0) + ") = " + Num.F(result.TargetSensitivity, 8);
            FormulaCheck = L.F("Convert_FormulaCheckLine", Num.F(result.SourceCm360, 3), Num.F(result.TargetCm360, 3), Num.F(delta, 3));
            FormulaText = L.Get("Convert_Formula") + "\n= " +
                Num.F(result.SourceSensitivity, 4) + " × " + Num.F(result.SourceYaw, 6) + " × " + Num.F(result.SourceDpi, 0) +
                " ÷ (" + Num.F(result.TargetYaw, 6) + " × " + Num.F(result.TargetDpi, 0) + ")\n= " +
                Num.F(result.TargetSensitivity, 8);
            CopyCommand.NotifyCanExecuteChanged();
        }

        [RelayCommand]
        private void Swap()
        {
            if (Source == null || Target == null) return;
            _suppress = true;
            var source = Source;
            var target = Target;
            var dpi = SourceDpi;
            var sourceMultiplier = SourceAdsMultiplier;
            Source = target;
            Target = source;
            SourceDpi = TargetDpi;
            TargetDpi = dpi;
            SourceAdsMultiplier = TargetAdsMultiplier;
            TargetAdsMultiplier = sourceMultiplier;
            _suppress = false;
            Changed();
        }

        private bool CanCopy() { return _last != null && _last.IsValid; }

        [RelayCommand(CanExecute = nameof(CanCopy))]
        private void Copy()
        {
            try
            {
                Clipboard.SetText(NumberText.Format(_last.TargetSensitivity, 8));
                _host.Notify(L.Get("Convert_Copied"), ControlAppearance.Success);
            }
            catch (Exception ex)
            {
                _host.Notify(L.F("Error_Copy", ex.Message), ControlAppearance.Danger);
            }
        }

        public void UseAsSource(string id, double? sensitivity = null, double? dpi = null)
        {
            var game = _host.FindGame(id);
            if (game == null) return;
            Source = game;
            if (sensitivity.HasValue)
            {
                if (IsAds) SourceAds = sensitivity; else SourceHip = sensitivity;
            }
            if (dpi.HasValue) SourceDpi = dpi;
        }

        public void UseAsTarget(string id)
        {
            var game = _host.FindGame(id);
            if (game != null) Target = game;
        }

        private void OnGamesChanged(object sender, EventArgs e)
        {
            _suppress = true;
            string sourceId = _settings.SourceGameId;
            string targetId = _settings.TargetGameId;
            Source = _host.FindGame(sourceId) ?? (_host.Games.Count > 0 ? _host.Games[0] : null);
            Target = _host.FindGame(targetId) ?? (_host.Games.Count > 1 ? _host.Games[1] : Source);
            _suppress = false;
            Recalculate();
        }
    }
}
