using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wpf.Ui.Controls;
using YawLab.Core;
using YawLab.Localization;
using YawLab.Services;
using YawLab.Views;

namespace YawLab.ViewModels
{
    public sealed class TrialRow : ObservableObject
    {
        private string _result;

        public int Index { get; set; }
        public long Counts { get; set; }
        public string CountsText { get { return Num.Counts(Counts); } }
        public string ChangeText { get; set; }
        private bool _isOver;

        public bool IsOver
        {
            get { return _isOver; }
            set { SetProperty(ref _isOver, value); }
        }

        public string Result
        {
            get { return _result; }
            set { SetProperty(ref _result, value); }
        }
    }

    public sealed class SampleRow
    {
        public SampleRow(int index, MeasurementSample sample)
        {
            Index = index;
            Sample = sample;
        }

        public int Index { get; private set; }
        public MeasurementSample Sample { get; private set; }
        public string CountsText { get { return Num.Counts(Sample.Counts); } }
        public string YawText { get { return Num.F(Sample.Yaw, 6); } }
        public string CmText { get { return Num.F(Sample.Cm360, 2); } }
        public string TimeText { get { return Sample.Timestamp.ToString("HH:mm:ss"); } }
    }

    public sealed class EquivalentRow
    {
        public string Name { get; set; }
        public string SensitivityText { get; set; }
        public GameItem Game { get; set; }
    }

    /// <summary>
    /// The four-step calibration: prepare, adjust, record samples, save. The software turns, the user judges.
    /// Hotkeys F4 and F6–F10 work on every step.
    /// </summary>
    public sealed partial class CalibrationViewModel : ObservableObject
    {
        private readonly AppHost _host;
        private readonly AppSettings _settings;
        private readonly MeasurementState _state;
        private readonly List<MeasurementSample> _samples;
        private readonly DispatcherTimer _recordTimer;
        private RawMouseRecorder _raw;
        private LowLevelMouseRecorder _hook;
        private HudWindow _hud;
        private CancellationTokenSource _sendCts;
        private int _round = 1;
        private int _trialIndex;
        private bool _mainWindowActive = true;
        private bool _keepCounts;

        public CalibrationViewModel(AppHost host)
        {
            _host = host;
            _settings = host.Settings;
            _samples = host.Store.LoadSamples();
            _state = new MeasurementState(_settings.CountsPerTurn, _settings.Step, _settings.AutoStep);
            Trials = new ObservableCollection<TrialRow>();
            Samples = new ObservableCollection<SampleRow>();
            Equivalents = new ObservableCollection<EquivalentRow>();
            _recordTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _recordTimer.Tick += delegate { UpdateRecordingText(); };

            _dpi = _settings.Dpi;
            _measureSensitivity = _settings.MeasureSensitivity;
            _autoStep = _settings.AutoStep;
            _directionRight = _settings.DirectionRight;
            _verifyTurns = _settings.VerifyTurns;
            _hudEnabled = _settings.HudEnabled;
            _gameName = string.Empty;

            host.GamesChanged += delegate { OnPropertyChanged(nameof(Games)); };
            RebuildSamples();
            RefreshMeasurement();
            RefreshChecks();
        }

        public ObservableCollection<GameItem> Games { get { return _host.Games; } }
        public ObservableCollection<TrialRow> Trials { get; private set; }
        public ObservableCollection<SampleRow> Samples { get; private set; }
        public ObservableCollection<EquivalentRow> Equivalents { get; private set; }

        // ------------------------------------------------------------------ step

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(StepText), nameof(StepProgress))]
        private int _currentStep = 1;

        public double StepProgress { get { return CurrentStep * 25; } }

        public string StepText
        {
            get
            {
                string name = L.Get("Cal_Step" + CurrentStep);
                string game = string.IsNullOrWhiteSpace(GameName) ? string.Empty : L.F("Cal_StepGame", GameName.Trim());
                return L.F("Cal_StepFormat", CurrentStep, name) + game;
            }
        }

        // ------------------------------------------------------------------ step 1 inputs

        [ObservableProperty]
        private GameItem _selectedGame;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(StepText))]
        private string _gameName;

        [ObservableProperty]
        private double? _dpi;

        [ObservableProperty]
        private double? _measureSensitivity;

        [ObservableProperty]
        private bool _autoStep;

        [ObservableProperty]
        private bool _directionRight;

        [ObservableProperty]
        private double? _verifyTurns;

        partial void OnSelectedGameChanged(GameItem value)
        {
            if (value != null) GameName = value.Name;
        }

        partial void OnDpiChanged(double? value)
        {
            if (value.HasValue && value.Value > 0 && value.Value <= 100000) _settings.Dpi = value.Value;
            RefreshMeasurement();
            _host.ScheduleSave();
        }

        partial void OnMeasureSensitivityChanged(double? value)
        {
            if (value.HasValue && value.Value > 0) _settings.MeasureSensitivity = value.Value;
            RefreshMeasurement();
            _host.ScheduleSave();
        }

        partial void OnAutoStepChanged(bool value)
        {
            _state.AutoStep = value;
            _settings.AutoStep = value;
            OnPropertyChanged(nameof(ParametersText));
            _host.ScheduleSave();
        }

        partial void OnDirectionRightChanged(bool value)
        {
            _settings.DirectionRight = value;
            OnPropertyChanged(nameof(ParametersText));
            _host.ScheduleSave();
        }

        partial void OnVerifyTurnsChanged(double? value)
        {
            if (value.HasValue) _settings.VerifyTurns = Math.Max(2, Math.Min(20, (int)Math.Round(value.Value)));
            OnPropertyChanged(nameof(VerifyText));
            _host.ScheduleSave();
        }

        private double DpiValue { get { return Num.Positive(Dpi, 800); } }
        private double SensValue { get { return Num.Positive(MeasureSensitivity, 1.0); } }

        // ------------------------------------------------------------------ environment checks

        [ObservableProperty] private bool _accelerationEnabled;
        [ObservableProperty] private string _inputTitle;
        [ObservableProperty] private string _inputMessage;
        [ObservableProperty] private InfoBarSeverity _inputSeverity;
        [ObservableProperty] private bool _hotkeysFailed;
        [ObservableProperty] private string _hotkeysMessage;

        public string AccelerationTitle
        {
            get { return L.Get(AccelerationEnabled ? "Check_AccelOn" : "Check_AccelOff"); }
        }

        public string AccelerationMessage
        {
            get { return L.Get(AccelerationEnabled ? "Check_AccelOnMessage" : "Check_AccelOffMessage"); }
        }

        public bool InputOk { get { return InputSeverity == InfoBarSeverity.Success; } }

        partial void OnInputSeverityChanged(InfoBarSeverity value) { OnPropertyChanged(nameof(InputOk)); }

        public InfoBarSeverity AccelerationSeverity
        {
            get { return AccelerationEnabled ? InfoBarSeverity.Warning : InfoBarSeverity.Success; }
        }

        public bool HasOldSamples { get { return CurrentStep == 1 && _samples.Count > 0; } }

        public string OldSamplesMessage { get { return L.F("Cal_OldSamples", _samples.Count); } }

        private void RefreshChecks()
        {
            bool accel;
            try { accel = SystemChecks.IsMouseAccelerationEnabled(); }
            catch { accel = false; }
            AccelerationEnabled = accel;
            OnPropertyChanged(nameof(AccelerationTitle));
            OnPropertyChanged(nameof(AccelerationMessage));
            OnPropertyChanged(nameof(AccelerationSeverity));

            bool rawReady = _raw != null && _raw.IsRegistered;
            bool hookReady = _hook != null && _hook.IsInstalled;
            if (_raw == null)
            {
                InputSeverity = InfoBarSeverity.Informational;
                InputTitle = L.Get("Check_InputPending");
                InputMessage = string.Empty;
            }
            else if (rawReady)
            {
                InputSeverity = InfoBarSeverity.Success;
                InputTitle = L.Get("Check_RawReady");
                InputMessage = L.Get(hookReady ? "Check_RawReadyHook" : "Check_RawReadyMessage");
            }
            else if (hookReady)
            {
                InputSeverity = InfoBarSeverity.Warning;
                InputTitle = L.Get("Check_RawFallback");
                InputMessage = L.Get("Check_RawFallbackMessage");
            }
            else
            {
                InputSeverity = InfoBarSeverity.Error;
                InputTitle = L.Get("Check_RawUnavailable");
                InputMessage = L.Get("Check_RawUnavailableMessage");
            }
        }

        [RelayCommand]
        private void OpenMouseSettings()
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:mouse") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                _host.Notify(L.F("Error_OpenMouseSettings", ex.Message), ControlAppearance.Danger);
            }
        }

        [RelayCommand]
        private async Task ClearSamplesAsync()
        {
            if (_samples.Count == 0) return;
            bool ok = await _host.ConfirmAsync(L.Get("Samples_ClearTitle"),
                L.F("Samples_ClearMessage", _samples.Count), L.Get("Samples_Clear"));
            if (!ok) return;
            _samples.Clear();
            SaveSamples();
            RebuildSamples();
            _round = 1;
        }

        // ------------------------------------------------------------------ live measurement

        [ObservableProperty] private string _countsText;
        [ObservableProperty] private string _yawText;
        [ObservableProperty] private string _cmText;
        [ObservableProperty] private string _stepSizeText;
        [ObservableProperty] private double? _stepSizeValue;
        private bool _syncingStep;

        partial void OnStepSizeValueChanged(double? value)
        {
            if (_syncingStep || !value.HasValue || value.Value < 1) return;
            _state.SetStep((int)Math.Round(value.Value));
            _settings.Step = _state.Step;
            _host.ScheduleSave();
            RefreshMeasurement();
        }
        [ObservableProperty] private string _increaseText;
        [ObservableProperty] private string _decreaseText;
        [ObservableProperty] private string _formulaText;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(TestCommand), nameof(IncreaseCommand), nameof(DecreaseCommand),
            nameof(RecordSampleCommand), nameof(VerifyCommand), nameof(ResetCommand), nameof(StartCommand),
            nameof(ToggleRecordingCommand), nameof(ApplyManualCommand))]
        private bool _isBusy;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(TestCommand), nameof(IncreaseCommand), nameof(DecreaseCommand),
            nameof(RecordSampleCommand), nameof(VerifyCommand), nameof(ResetCommand), nameof(StartCommand),
            nameof(ApplyManualCommand))]
        private bool _isRecording;

        [ObservableProperty] private double _sendProgress;
        [ObservableProperty] private string _sampleCountText = "0";
        [ObservableProperty] private string _statusText;

        /// <summary>Header summary of the "direction and step" expander in step 1.</summary>
        public string ParametersText
        {
            get
            {
                return L.F("Cal_ParametersSummary",
                    L.Get(DirectionRight ? "Cal_DirectionRight" : "Cal_DirectionLeft"),
                    Num.Counts(_state.Step),
                    L.Get(AutoStep ? "Cal_AutoStepOn" : "Cal_AutoStepOff"),
                    _settings.GameFps);
            }
        }

        /// <summary>Label of the verification button, e.g. "Verify 5 rotations (F9)".</summary>
        public string VerifyText
        {
            get { return L.F("Cal_VerifyN", Math.Max(2, Math.Min(20, _settings.VerifyTurns))); }
        }

        /// <summary>Re-reads values that can be changed on other pages (send rate).</summary>
        public void RefreshSummaries()
        {
            OnPropertyChanged(nameof(ParametersText));
            OnPropertyChanged(nameof(VerifyText));
        }

        private void RefreshMeasurement()
        {
            long counts = _state.CountsPerTurn;
            double yaw = Calibration.Yaw(counts, SensValue);
            double cm = Calibration.Cm360(counts, DpiValue);
            CountsText = counts > 0 ? Num.Counts(counts) : "—";
            YawText = counts > 0 ? Num.F(yaw, 6) : "—";
            CmText = counts > 0 ? Num.F(cm, 2) : "—";
            StepSizeText = Num.Counts(_state.Step);
            _syncingStep = true;
            StepSizeValue = _state.Step;
            _syncingStep = false;
            IncreaseText = L.F("Cal_Increase", Num.Counts(_state.Step));
            DecreaseText = L.F("Cal_Decrease", Num.Counts(_state.Step));
            FormulaText = counts > 0
                ? "yaw = 360 ÷ (" + Num.Counts(counts) + " × " + NumberText.FormatSetting(SensValue) + ") = " + Num.F(yaw, 6) +
                  "\ncm/360 = 2.54 × " + Num.Counts(counts) + " ÷ " + Num.F(DpiValue, 0) + " = " + Num.F(cm, 2)
                : "yaw = 360 ÷ (count × sens)\ncm/360 = 2.54 × count ÷ DPI";
            OnPropertyChanged(nameof(ParametersText));
            UpdateHud();
        }

        private bool CanAct() { return !IsBusy && !IsRecording; }
        private bool CanActWithCounts() { return CanAct() && _state.CountsPerTurn > 0; }

        // ------------------------------------------------------------------ commands

        /// <summary>F6 on step 1: estimate the first count from the chosen game, then send one turn.</summary>
        [RelayCommand(CanExecute = nameof(CanAct))]
        private async Task StartAsync()
        {
            if (_state.CountsPerTurn <= 0 || (SelectedGame != null && Trials.Count == 0 && !_keepCounts))
            {
                long estimate = SelectedGame != null ? Calibration.EstimateCounts(SelectedGame.Preset.HipYaw, SensValue) : 0;
                if (estimate <= 0) estimate = _settings.CountsPerTurn > 0 ? _settings.CountsPerTurn : AppSettings.DefaultCountsPerTurn;
                _state.SetCounts(estimate, Calibration.DefaultStep, true);
                PersistState();
            }
            _keepCounts = false;
            Trials.Clear();
            _trialIndex = 0;
            CurrentStep = 2;
            OnPropertyChanged(nameof(HasOldSamples));
            RefreshMeasurement();
            await SendTurnAsync(_state.CountsPerTurn, false);
        }

        [RelayCommand(CanExecute = nameof(CanActWithCounts))]
        private async Task TestAsync()
        {
            if (CurrentStep != 2) CurrentStep = 2;
            await SendTurnAsync(_state.CountsPerTurn, false);
        }

        [RelayCommand(CanExecute = nameof(CanActWithCounts))]
        private Task IncreaseAsync()
        {
            return AdjustAsync(1);
        }

        [RelayCommand(CanExecute = nameof(CanActWithCounts))]
        private Task DecreaseAsync()
        {
            return AdjustAsync(-1);
        }

        private async Task AdjustAsync(int sign)
        {
            var result = _state.Adjust(sign);
            if (!result.Changed) return;
            if (Trials.Count > 0)
            {
                var last = Trials[0];
                last.IsOver = sign < 0;
                last.Result = L.Get(sign > 0 ? "Trial_Under" : "Trial_Over") +
                    (result.SteppedDown ? L.Get("Trial_StepHalved") : string.Empty);
            }
            PersistState();
            RefreshMeasurement();
            if (CurrentStep != 2) CurrentStep = 2;
            await SendTurnAsync(_state.CountsPerTurn, false);
        }

        [RelayCommand(CanExecute = nameof(CanActWithCounts))]
        private void RecordSample()
        {
            long counts = _state.CountsPerTurn;
            var sample = new MeasurementSample
            {
                Timestamp = DateTime.Now,
                Counts = counts,
                Yaw = Calibration.Yaw(counts, SensValue),
                Dpi = DpiValue,
                Cm360 = Calibration.Cm360(counts, DpiValue),
                Note = L.F("Sample_Note", _round, NumberText.FormatSetting(SensValue))
            };
            _samples.Add(sample);
            _round++;
            SaveSamples();
            RebuildSamples();
            if (Trials.Count > 0) Trials[0].Result = L.Get("Trial_Recorded");
            CurrentStep = 3;
            _host.Notify(L.F("Cal_SampleRecorded", Num.F(sample.Yaw, 6), Num.F(sample.Cm360, 2)), ControlAppearance.Success);
        }

        [RelayCommand(CanExecute = nameof(CanActWithCounts))]
        private async Task VerifyAsync()
        {
            int turns = Math.Max(2, Math.Min(20, _settings.VerifyTurns));
            long total = _state.CountsPerTurn * turns;
            if (total > MeasurementLimits.MaxCounts)
            {
                _host.Notify(L.F("Cal_OverLimit", Num.Counts(MeasurementLimits.MaxCounts)), ControlAppearance.Caution);
                return;
            }
            await SendTurnAsync(total, true, turns);
        }

        /// <summary>F10: start a new round from the current count with the step back at 50. Samples are kept.</summary>
        [RelayCommand(CanExecute = nameof(CanAct))]
        private void Reset()
        {
            long start = _state.CountsPerTurn > 0
                ? _state.CountsPerTurn
                : (_settings.CountsPerTurn > 0 ? _settings.CountsPerTurn : AppSettings.DefaultCountsPerTurn);
            _state.SetCounts(start, Calibration.DefaultStep, true);
            PersistState();
            Trials.Clear();
            _trialIndex = 0;
            CurrentStep = 2;
            RefreshMeasurement();
            _host.Notify(L.F("Cal_ResetDone", Num.Counts(start)));
        }

        [RelayCommand]
        private void Back()
        {
            if (CurrentStep > 1) CurrentStep--;
            OnPropertyChanged(nameof(HasOldSamples));
        }

        [RelayCommand]
        private void NewCalibration()
        {
            CurrentStep = 1;
            OnPropertyChanged(nameof(HasOldSamples));
        }

        [RelayCommand]
        private void GoToSave()
        {
            PrepareSave();
            CurrentStep = 4;
        }

        [RelayCommand]
        private void DeleteSample(SampleRow row)
        {
            if (row == null || IsBusy) return;
            _samples.Remove(row.Sample);
            SaveSamples();
            RebuildSamples();
        }

        private void PersistState()
        {
            _settings.CountsPerTurn = _state.CountsPerTurn;
            _settings.Step = _state.Step;
            _host.ScheduleSave();
        }

        // ------------------------------------------------------------------ sending

        private async Task SendTurnAsync(long counts, bool verify, int turns = 1)
        {
            if (IsBusy || IsRecording) return;
            if (counts <= 0) return;
            if (counts > MeasurementLimits.MaxCounts)
            {
                _host.Notify(L.F("Cal_OverLimit", Num.Counts(MeasurementLimits.MaxCounts)), ControlAppearance.Caution);
                return;
            }

            IsBusy = true;
            SendProgress = 0;
            StatusText = L.Get("Cal_Preparing");
            UpdateHud();
            _sendCts = new CancellationTokenSource();
            var token = _sendCts.Token;
            try
            {
                if (!await WaitForGameForegroundAsync(token)) return;
                long signed = checked(counts * (_settings.DirectionRight ? 1 : -1));
                StatusText = L.F("Cal_Sending", Num.Counts(counts));
                await Task.Delay(Math.Max(0, _settings.PreDelayMs), token);
                var progress = new Progress<InjectionProgress>(p => SendProgress = Math.Round(p.Fraction * 100, 1));
                var result = await MouseInjector.SendAsync(signed, _settings.ChunkCounts, _settings.InterChunkDelayMs, progress, token);
                // The last SendInput may still be queued in the game. Wait several frame intervals
                // (never less than the configured delay) so the view is stationary before finishing.
                int settleMs = Math.Max(Math.Max(0, _settings.PostDelayMs),
                    Math.Max(3, 3 * Math.Max(0, _settings.InterChunkDelayMs)));
                SendProgress = 99;
                StatusText = L.Get("Cal_Settling");
                await Task.Delay(settleMs, token);
                SendProgress = 100;
                double seconds = result.Elapsed.TotalSeconds + settleMs / 1000.0;
                StatusText = L.F("Cal_Sent", Num.Counts(result.Counts), seconds.ToString("0.00"));
                AddTrial(verify, turns);
            }
            catch (OperationCanceledException)
            {
                StatusText = L.Get("Cal_Cancelled");
            }
            catch (InjectionException ex)
            {
                _host.Store.AppendError("MouseInjector", ex);
                StatusText = L.F("Cal_SendFailed", ex.Message);
                _host.Notify(ex.Message, ControlAppearance.Danger);
            }
            catch (Exception ex)
            {
                _host.Store.AppendError("SendTurn", ex);
                StatusText = L.F("Cal_SendFailed", ex.Message);
                _host.Notify(StatusText, ControlAppearance.Danger);
            }
            finally
            {
                IsBusy = false;
                _sendCts.Dispose();
                _sendCts = null;
                UpdateHud();
            }
        }

        private void AddTrial(bool verify, int turns)
        {
            long counts = _state.CountsPerTurn;
            string change = "—";
            if (!verify && Trials.Count > 0)
            {
                long diff = counts - Trials[0].Counts;
                change = diff == 0 ? "—" : (diff > 0 ? "+" : "−") + Num.Counts(Math.Abs(diff));
            }
            _trialIndex++;
            Trials.Insert(0, new TrialRow
            {
                Index = _trialIndex,
                Counts = counts,
                ChangeText = change,
                Result = verify ? L.F("Trial_Verify", turns) : (_trialIndex == 1 ? L.Get("Trial_Start") : L.Get("Trial_Current"))
            });
        }

        private async Task<bool> WaitForGameForegroundAsync(CancellationToken token)
        {
            string current = SystemChecks.ForegroundProcessName(out _);
            if (!IsBlockedForeground(current)) return true;
            for (int i = 30; i > 0; i--)
            {
                token.ThrowIfCancellationRequested();
                StatusText = L.F("Cal_WaitGame", (i + 9) / 10);
                await Task.Delay(100, token);
                current = SystemChecks.ForegroundProcessName(out _);
                if (!IsBlockedForeground(current)) return true;
            }
            StatusText = L.Get("Cal_NoGame");
            _host.Notify(L.Get("Cal_NoGameMessage"), ControlAppearance.Caution);
            return false;
        }

        private static bool IsBlockedForeground(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return true;
            string me = Process.GetCurrentProcess().ProcessName;
            if (string.Equals(processName, me, StringComparison.OrdinalIgnoreCase)) return true;
            switch (processName.ToLowerInvariant())
            {
                case "explorer":
                case "shellexperiencehost":
                case "startmenuexperiencehost":
                case "searchhost":
                case "lockapp":
                case "logonui":
                    return true;
                default:
                    return false;
            }
        }

        // ------------------------------------------------------------------ manual recording (F4)

        [ObservableProperty] private string _recordingText;
        [ObservableProperty] private bool _hasManualResult;
        private ManualCaptureResult _manual;

        public string RecordButtonText
        {
            get { return L.Get(IsRecording ? "Cal_StopRecording" : "Cal_ManualRecord"); }
        }

        /// <summary>Shorter label for the secondary button row of step 2.</summary>
        public string RecordShortButtonText
        {
            get { return L.Get(IsRecording ? "Cal_StopRecording" : "Cal_ManualRecordShort"); }
        }

        partial void OnIsRecordingChanged(bool value)
        {
            OnPropertyChanged(nameof(RecordButtonText));
            OnPropertyChanged(nameof(RecordShortButtonText));
        }

        private bool CanToggleRecording() { return !IsBusy; }

        [RelayCommand(CanExecute = nameof(CanToggleRecording))]
        private void ToggleRecording()
        {
            if (IsRecording)
            {
                StopRecording();
                return;
            }
            bool rawReady = _raw != null && _raw.IsRegistered;
            bool hookReady = _hook != null && _hook.IsInstalled;
            if (!rawReady && !hookReady)
            {
                _host.Notify(L.Get("Check_RawUnavailableMessage"), ControlAppearance.Danger);
                return;
            }
            try
            {
                if (rawReady) _raw.Start();
                if (hookReady) _hook.Start();
                _manual = null;
                HasManualResult = false;
                IsRecording = true;
                _recordTimer.Start();
                UpdateRecordingText();
                UpdateHud();
            }
            catch (Exception ex)
            {
                _host.Store.AppendError("StartManualRecord", ex);
                _host.Notify(ex.Message, ControlAppearance.Danger);
            }
        }

        [RelayCommand]
        private void CancelRecording()
        {
            if (!IsRecording) return;
            IsRecording = false;
            _recordTimer.Stop();
            try { if (_raw != null && _raw.IsRegistered) _raw.Stop(); } catch { }
            try { if (_hook != null) _hook.Stop(); } catch { }
            _manual = null;
            HasManualResult = false;
            RecordingText = L.Get("Cal_RecordingCancelled");
            UpdateHud();
        }

        private void StopRecording()
        {
            IsRecording = false;
            _recordTimer.Stop();
            ManualCaptureResult raw = null;
            ManualCaptureResult hook = null;
            try { if (_raw != null && _raw.IsRegistered) raw = _raw.Stop(); } catch { }
            try { if (_hook != null) hook = _hook.Stop(); } catch { }
            // Raw Input is the physical-count source; the hook is only a fallback.
            if (raw != null && raw.Counts > 0) _manual = raw;
            else if (hook != null && hook.Counts > 0) _manual = hook;
            else _manual = null;
            HasManualResult = _manual != null;
            RecordingText = _manual != null
                ? L.F("Cal_ManualResult", Num.Counts(_manual.Counts), _manual.Duration.TotalSeconds.ToString("0.0"))
                : L.Get("Cal_ManualEmpty");
            UpdateHud();
        }

        private void UpdateRecordingText()
        {
            if (!IsRecording) return;
            long counts = 0;
            TimeSpan duration = TimeSpan.Zero;
            if (_raw != null && _raw.IsRegistered)
            {
                counts = _raw.LiveCounts;
                duration = _raw.LiveDuration;
            }
            if (counts == 0 && _hook != null && _hook.IsInstalled)
            {
                counts = _hook.LiveCounts;
                duration = _hook.LiveDuration;
            }
            RecordingText = L.F("Cal_Recording", Num.Counts(counts), duration.TotalSeconds.ToString("0.0"));
        }

        private bool CanApplyManual() { return CanAct() && _manual != null && _manual.Counts > 0; }

        [RelayCommand(CanExecute = nameof(CanApplyManual))]
        private void ApplyManual()
        {
            long counts = _manual.Counts;
            _state.ApplyManualCount(counts, 1);
            _settings.LastManualCounts = counts;
            _keepCounts = true;
            PersistState();
            _manual = null;
            HasManualResult = false;
            RecordingText = string.Empty;
            Trials.Clear();
            _trialIndex = 0;
            CurrentStep = 2;
            RefreshMeasurement();
            _host.Notify(L.F("Cal_ManualApplied", Num.Counts(counts)), ControlAppearance.Success);
        }

        partial void OnHasManualResultChanged(bool value)
        {
            ApplyManualCommand.NotifyCanExecuteChanged();
        }

        // ------------------------------------------------------------------ samples (step 3)

        [ObservableProperty] private string _meanYawText;
        [ObservableProperty] private string _meanCmText;
        [ObservableProperty] private string _sigmaText;
        [ObservableProperty] private string _stabilityTitle;
        [ObservableProperty] private string _stabilityMessage;
        [ObservableProperty] private InfoBarSeverity _stabilitySeverity;
        [ObservableProperty] private bool _hasSamples;

        private void RebuildSamples()
        {
            Samples.Clear();
            int index = 1;
            foreach (var sample in _samples.OrderBy(s => s.Timestamp)) Samples.Add(new SampleRow(index++, sample));
            var stats = SensitivityMath.ComputeStatistics(_samples);
            HasSamples = _samples.Count > 0;
            SampleCountText = _samples.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
            MeanYawText = HasSamples ? Num.F(stats.MeanYaw, 6) : "—";
            MeanCmText = HasSamples ? Num.F(stats.MeanCm360, 2) : "—";
            SigmaText = _samples.Count > 1 ? Num.F(stats.StdDevCounts, 2) : "—";
            switch (Calibration.Classify(stats))
            {
                case SampleStability.Stable:
                    StabilitySeverity = InfoBarSeverity.Success;
                    StabilityTitle = L.F("Stability_StableTitle", _samples.Count);
                    StabilityMessage = L.Get("Stability_StableMessage");
                    break;
                case SampleStability.Fair:
                    StabilitySeverity = InfoBarSeverity.Warning;
                    StabilityTitle = L.F("Stability_FairTitle", _samples.Count);
                    StabilityMessage = L.Get("Stability_FairMessage");
                    break;
                case SampleStability.Unstable:
                    StabilitySeverity = InfoBarSeverity.Error;
                    StabilityTitle = L.F("Stability_UnstableTitle", _samples.Count);
                    StabilityMessage = L.Get("Stability_UnstableMessage");
                    break;
                default:
                    StabilitySeverity = InfoBarSeverity.Informational;
                    StabilityTitle = L.F("Stability_FewTitle", _samples.Count);
                    StabilityMessage = L.Get("Stability_FewMessage");
                    break;
            }
            OnPropertyChanged(nameof(HasOldSamples));
            OnPropertyChanged(nameof(OldSamplesMessage));
            UpdateHud();
        }

        private void SaveSamples()
        {
            try
            {
                _host.Store.SaveSamples(_samples);
            }
            catch (Exception ex)
            {
                _host.Store.AppendError("SaveSamples", ex);
                _host.Notify(L.F("Error_SaveSamples", ex.Message), ControlAppearance.Danger);
            }
        }

        // ------------------------------------------------------------------ save (step 4)

        [ObservableProperty] private string _presetName;
        [ObservableProperty] private string _presetYawText;
        [ObservableProperty] private double? _presetAdsMultiplier = 1.0;
        [ObservableProperty] private string _presetNote;
        [ObservableProperty] private string _saveError;
        [ObservableProperty] private string _equivalentsTitle;
        private double _presetYaw;

        private double MeasuredYaw()
        {
            if (_samples.Count > 0) return SensitivityMath.ComputeStatistics(_samples).MeanYaw;
            return Calibration.Yaw(_state.CountsPerTurn, SensValue);
        }

        private void PrepareSave()
        {
            _presetYaw = MeasuredYaw();
            PresetYawText = Num.F(_presetYaw, 6);
            string game = string.IsNullOrWhiteSpace(GameName) ? L.Get("Cal_DefaultGameName") : GameName.Trim();
            string name = L.F("Cal_PresetNameFormat", game);
            if (_host.Catalog.IsNameTaken(name, null)) name = name + " " + DateTime.Now.ToString("MMdd");
            PresetName = name;
            PresetAdsMultiplier = SelectedGame != null && SelectedGame.Preset.AdsMultiplier > 0 ? SelectedGame.Preset.AdsMultiplier : 1.0;
            var stats = SensitivityMath.ComputeStatistics(_samples);
            PresetNote = L.F("Cal_PresetNote", _samples.Count, _samples.Count > 1 ? Num.F(stats.StdDevCounts, 2) : "—",
                Num.F(DpiValue, 0));
            SaveError = string.Empty;

            Equivalents.Clear();
            double cm = SensitivityMath.Cm360(_presetYaw, SensValue, DpiValue);
            EquivalentsTitle = L.F("Cal_EquivalentsTitle", Num.F(DpiValue, 0), Num.F(cm, 2));
            foreach (var game2 in _host.Games)
            {
                if (game2.Preset.HipYaw <= 0) continue;
                if (SelectedGame != null && game2.Id == SelectedGame.Id) continue;
                double sens = Calibration.EquivalentSensitivity(SensValue, _presetYaw, game2.Preset.HipYaw);
                Equivalents.Add(new EquivalentRow { Name = game2.Name, Game = game2, SensitivityText = Num.F(sens, 3) });
            }
        }

        [RelayCommand]
        private void Save()
        {
            if (SavePreset() != null) CurrentStep = 1;
        }

        [RelayCommand]
        private void SaveAndConvert()
        {
            var preset = SavePreset();
            if (preset == null) return;
            CurrentStep = 1;
            _host.Convert.UseAsSource(preset.Id, SensValue, DpiValue);
            if (_host.Navigate != null) _host.Navigate(typeof(ConvertPage));
        }

        [RelayCommand]
        private void OpenEquivalent(EquivalentRow row)
        {
            var preset = SavePreset();
            if (preset == null) return;
            CurrentStep = 1;
            _host.Convert.UseAsSource(preset.Id, SensValue, DpiValue);
            if (row != null) _host.Convert.UseAsTarget(row.Game.Id);
            if (_host.Navigate != null) _host.Navigate(typeof(ConvertPage));
        }

        private GamePreset SavePreset()
        {
            string name = (PresetName ?? string.Empty).Trim();
            double ads = Num.Positive(PresetAdsMultiplier, 0);
            if (name.Length == 0) { SaveError = L.Get("Save_NameRequired"); return null; }
            if (name.Length > 40) { SaveError = L.Get("Save_NameTooLong"); return null; }
            if (_presetYaw <= 0 || _presetYaw > 10) { SaveError = L.Get("Save_YawRange"); return null; }
            if (ads <= 0 || ads > 100) { SaveError = L.Get("Save_AdsRange"); return null; }
            if (_host.Catalog.IsNameTaken(name, null)) { SaveError = L.Get("Save_NameTaken"); return null; }
            try
            {
                long? counts = _state.CountsPerTurn > 0 ? (long?)_state.CountsPerTurn : null;
                var preset = _host.Catalog.AddCustom(name, _presetYaw, ads, PresetNote, DateTime.Now, counts);
                _host.SaveCustomPresets();
                _settings.LastPresetName = name;
                _host.ScheduleSave();
                _host.Notify(L.F("Save_Done", name), ControlAppearance.Success);
                return preset;
            }
            catch (Exception ex)
            {
                _host.Store.AppendError("SaveCustomPreset", ex);
                SaveError = L.F("Save_Failed", ex.Message);
                return null;
            }
        }

        // ------------------------------------------------------------------ window, hotkeys and HUD

        [ObservableProperty] private bool _hudEnabled;

        partial void OnHudEnabledChanged(bool value)
        {
            _settings.HudEnabled = value;
            _host.ScheduleSave();
            if (_hud == null) return;
            if (value && !_mainWindowActive) ShowHud();
            else if (!value) _hud.HideHud();
        }

        /// <summary>Called once the main window has a handle.</summary>
        public void Attach(IntPtr hwnd)
        {
            _raw = new RawMouseRecorder(hwnd);
            if (!_raw.IsRegistered)
                _host.Store.AppendError("RegisterRawInput", new InvalidOperationException("Win32 error " + _raw.RegistrationError));
            _hook = new LowLevelMouseRecorder();
            if (!_hook.EnsureInstalled())
                _host.Store.AppendError("InstallLowLevelMouseHook", new InvalidOperationException("Win32 error " + _hook.InstallError));
            try
            {
                _hud = new HudWindow();
            }
            catch (Exception ex)
            {
                _host.Store.AppendError("CreateHud", ex);
            }
            RefreshChecks();
            UpdateHud();
        }

        public void ReportHotkeys(IReadOnlyList<HotkeyBinding> bindings)
        {
            var failed = bindings.Where(b => !b.Registered).Select(b => b.KeyText).ToList();
            HotkeysFailed = failed.Count > 0;
            HotkeysMessage = HotkeysFailed ? L.F("Check_HotkeysFailed", string.Join(", ", failed)) : string.Empty;
        }

        public void OnHotkey(HotkeyAction action)
        {
            if (action == HotkeyAction.ToggleHud)
            {
                HudEnabled = !HudEnabled;
                return;
            }
            if (IsBusy) return;
            if (IsRecording && action != HotkeyAction.Record) return;
            switch (action)
            {
                case HotkeyAction.Record:
                    if (ToggleRecordingCommand.CanExecute(null)) ToggleRecordingCommand.Execute(null);
                    break;
                case HotkeyAction.Test:
                    if (CurrentStep == 1 && StartCommand.CanExecute(null)) StartCommand.Execute(null);
                    else if (TestCommand.CanExecute(null)) TestCommand.Execute(null);
                    break;
                case HotkeyAction.Add:
                    if (IncreaseCommand.CanExecute(null)) IncreaseCommand.Execute(null);
                    break;
                case HotkeyAction.Subtract:
                    if (DecreaseCommand.CanExecute(null)) DecreaseCommand.Execute(null);
                    break;
                case HotkeyAction.Verify:
                    if (VerifyCommand.CanExecute(null)) VerifyCommand.Execute(null);
                    break;
                case HotkeyAction.Reset:
                    if (ResetCommand.CanExecute(null)) ResetCommand.Execute(null);
                    break;
            }
        }

        public void OnMainWindowActivated()
        {
            _mainWindowActive = true;
            if (_hud != null) _hud.HideHud();
            RefreshChecks();
        }

        public void OnMainWindowDeactivated()
        {
            _mainWindowActive = false;
            if (HudEnabled) ShowHud();
        }

        private void ShowHud()
        {
            if (_hud == null) return;
            UpdateHud();
            _hud.ShowHud(_settings.HudCorner);
        }

        public void RepositionHud()
        {
            if (_hud != null && _hud.IsVisible) _hud.ShowHud(_settings.HudCorner);
        }

        private void UpdateHud()
        {
            if (_hud == null) return;
            HudState state;
            if (IsRecording) state = HudState.Recording;
            else if (IsBusy) state = HudState.Sending;
            else if (_state.CountsPerTurn <= 0) state = HudState.NoCount;
            else if (_state.Step <= 1) state = HudState.Converged;
            else state = HudState.Waiting;
            _hud.Update(state, string.IsNullOrWhiteSpace(GameName) ? "YawLab" : GameName.Trim(),
                _state.CountsPerTurn, _state.Step, Calibration.Yaw(_state.CountsPerTurn, SensValue),
                Calibration.Cm360(_state.CountsPerTurn, DpiValue),
                L.F("Hud_Footer", Trials.Count, Num.Counts(_state.Step),
                    L.Get(_settings.DirectionRight ? "Cal_DirectionRight" : "Cal_DirectionLeft"), Samples.Count));
        }

        public void Shutdown()
        {
            try { if (_sendCts != null) _sendCts.Cancel(); } catch { }
            try { _recordTimer.Stop(); } catch { }
            try { if (_hud != null) { _hud.Close(); _hud = null; } } catch { }
            try { if (_raw != null) _raw.Dispose(); } catch { }
            try { if (_hook != null) _hook.Dispose(); } catch { }
            PersistState();
        }
    }
}
