using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using YawLab.Core;
using YawLab.Services;

namespace YawLab.UI
{
    public sealed partial class MainWindow : Window
    {
        private const string XamlResource = "YawLab.UI.MainWindow.xaml";
        private const string CatalogResource = "YawLab.assets.games.json";
        private const string IconResource = "YawLab.assets.yawlab.ico";

        private enum OverlayMode
        {
            None,
            SavePreset,
            ConfirmClearSamples,
            ConfirmDeletePreset
        }

        private readonly LocalDataStore _store;
        private readonly GameCatalog _catalog = new GameCatalog();
        private readonly ObservableCollection<MeasurementSample> _samples;
        private readonly ObservableCollection<SampleRow> _sampleRows = new ObservableCollection<SampleRow>();
        private readonly ObservableCollection<GameRow> _gameRows = new ObservableCollection<GameRow>();
        private readonly List<GameChoice> _choices = new List<GameChoice>();
        private readonly AppSettings _settings;

        private MeasurementState _state;
        private RawMouseRecorder _recorder;
        private LowLevelMouseRecorder _lowRecorder;
        private GlobalHotkeys _hotkeys;
        private HudWindow _hud;
        private bool _hudEnabled;
        private DispatcherTimer _recordTimer;
        private DispatcherTimer _toastTimer;
        private DispatcherTimer _saveTimer;
        private CancellationTokenSource _sendCts;
        private bool _busy;
        private bool _recording;
        private bool _initializing = true;
        private bool _suppress;
        private bool _closing;
        private bool _disposed;
        private int _round = 1;
        private string _startupWarning;
        private ManualCaptureResult _manual;
        private OverlayMode _overlayMode = OverlayMode.None;
        private GamePreset _pendingDelete;

        private Grid _root;
        private RadioButton _navMeasure;
        private RadioButton _navConvert;
        private Grid _measurePage;
        private Grid _convertPage;
        private Border _accelChip;
        private System.Windows.Shapes.Ellipse _accelDot;
        private TextBlock _accelText;
        private TextBlock _rawStatusText;
        private Border _stateChip;
        private System.Windows.Shapes.Ellipse _stateDot;
        private TextBlock _stateText;
        private TextBlock _roundText;
        private TextBlock _directionText;
        private TextBlock _countBig;
        private TextBlock _yawValue;
        private TextBlock _cmValue;
        private TextBlock _stepValue;
        private TextBlock _countHintText;
        private TextBlock _testHint;
        private TextBlock _testProgressText;
        private TextBlock _addCountText;
        private TextBlock _subtractCountText;
        private TextBlock _roundHintText;
        private TextBlock _formulaMeasureText;
        private TextBlock _recordStateText;
        private TextBlock _manualCountsText;
        private Button _hudButton;
        private Button _testTurnButton;
        private Button _addButton;
        private Button _correctButton;
        private Button _subtractButton;
        private Button _verifyButton;
        private Button _recordButton;
        private Button _applyManualButton;
        private Button _cancelRecordButton;
        private Button _clearSamplesButton;
        private Button _deleteSampleButton;
        private Button _savePresetButton;
        private Button _resetButton;
        private ProgressBar _testProgress;
        private TextBox _stepBox;
        private TextBox _verifyTurnsBox;
        private TextBox _dpiBox;
        private TextBox _measureSensBox;
        private CheckBox _autoStepCheck;
        private RadioButton _dirRight;
        private RadioButton _dirLeft;
        private ListBox _samplesList;
        private TextBlock _samplesEmptyText;
        private TextBlock _statsCount;
        private TextBlock _statsYaw;
        private TextBlock _statsCm;
        private TextBlock _statsSigma;

        private ComboBox _sourceCombo;
        private ComboBox _targetCombo;
        private TextBlock _sourceGameNote;
        private TextBlock _targetGameNote;
        private TextBox _sourceHipBox;
        private TextBox _sourceAdsBox;
        private TextBox _sourceDpiBox;
        private TextBox _sourceAdsMultBox;
        private TextBox _targetDpiBox;
        private TextBox _targetAdsMultBox;
        private TextBox _precisionBox;
        private CheckBox _adsModeCheck;
        private TextBlock _sourceYawText;
        private TextBlock _sourceCmText;
        private TextBlock _sourceModeText;
        private TextBlock _targetYawText;
        private TextBlock _targetCmText;
        private TextBlock _targetModeText;
        private TextBlock _resultModeText;
        private TextBlock _targetSensBig;
        private TextBlock _targetSensRounded;
        private Border _cmMatchChip;
        private TextBlock _cmMatchText;
        private TextBlock _resultSourceCm;
        private TextBlock _resultTargetCm;
        private TextBlock _resultDeltaText;
        private TextBlock _formulaYawText;
        private TextBlock _formulaCmText;
        private TextBlock _formulaConvertText;
        private TextBlock _formulaSubstitutionText;
        private TextBlock _formulaCheckText;
        private TextBlock _precisionHintText;
        private TextBlock _gameCountText;
        private TextBlock _gameSelectionText;
        private ListBox _gamesList;
        private Button _copyResultButton;
        private Button _swapButton;
        private Button _useSourceButton;
        private Button _useTargetButton;
        private Button _deletePresetButton;
        private Button _savePresetFromDbButton;
        private TextBlock _dataPathText;

        private Border _toast;
        private TextBlock _toastText;
        private Grid _overlay;
        private TextBlock _overlayTitle;
        private TextBlock _overlayMessage;
        private StackPanel _overlayFieldsPanel;
        private TextBox _presetNameBox;
        private TextBox _presetYawBox;
        private TextBox _presetAdsBox;
        private TextBox _presetNoteBox;
        private TextBlock _presetMeasuredText;
        private TextBlock _overlayErrorText;
        private Button _overlaySecondaryButton;
        private Button _overlayPrimaryButton;
        private Button _overlayCloseButton;

        public MainWindow()
        {
            _store = new LocalDataStore();
            _settings = _store.LoadSettings();
            _samples = new ObservableCollection<MeasurementSample>(_store.LoadSamples());

            LoadXaml();
            BuildWindow();
            LoadGameCatalog();
            _state = new MeasurementState(_settings.CountsPerTurn, _settings.Step, _settings.AutoStep);
            _round = Math.Max(1, _samples.Count + 1);

            WireControls();
            ApplySettingsToUi();
            RebuildSamples();
            RebuildGameChoices();
            ShowPage(true);
            _initializing = false;
            UpdateAll();

            Loaded += OnLoaded;
            Closing += OnClosing;
            Activated += OnWindowActivated;
            Deactivated += OnWindowDeactivated;
            PreviewKeyDown += OnPreviewKeyDown;
        }

        private void LoadXaml()
        {
            var assembly = typeof(MainWindow).Assembly;
            using (Stream stream = assembly.GetManifestResourceStream(XamlResource))
            {
                if (stream == null)
                    throw new InvalidOperationException("缺少嵌入资源：" + XamlResource);
                _root = (Grid)XamlReader.Load(stream);
            }
        }

        private void BuildWindow()
        {
            Title = "YawLab · FPS 腰射 yaw 实测与灵敏度换算";
            Width = 1380;
            Height = 980;
            MinWidth = 1120;
            MinHeight = 700;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.CanResize;
            Background = Brush("#08090A");
            Foreground = Brush("#F7F8F8");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Content = _root;
            try { Icon = LoadIcon(); } catch { }
        }

        private void LoadGameCatalog()
        {
            var assembly = typeof(MainWindow).Assembly;
            using (Stream stream = assembly.GetManifestResourceStream(CatalogResource))
            {
                if (stream == null)
                    throw new InvalidOperationException("缺少嵌入资源：" + CatalogResource);
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    _catalog.LoadBuiltins(reader.ReadToEnd());
                }
            }
            try
            {
                _store.LoadCustomInto(_catalog);
            }
            catch (Exception ex)
            {
                _startupWarning = "自定义预设读取失败：" + ex.Message;
                _store.AppendError("LoadCustomInto", ex);
            }
            if (_store.Warnings.Count > 0 && string.IsNullOrEmpty(_startupWarning))
                _startupWarning = _store.Warnings[0];
        }

        private static ImageSource LoadIcon()
        {
            var assembly = typeof(MainWindow).Assembly;
            using (Stream stream = assembly.GetManifestResourceStream(IconResource))
            {
                if (stream == null) return null;
                var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat,
                    BitmapCacheOption.OnLoad);
                return decoder.Frames.Count > 0 ? decoder.Frames[0] : null;
            }
        }

        private void WireControls()
        {
            _navMeasure = N<RadioButton>("NavMeasure");
            _navConvert = N<RadioButton>("NavConvert");
            _measurePage = N<Grid>("MeasurePage");
            _convertPage = N<Grid>("ConvertPage");
            _accelChip = N<Border>("AccelChip");
            _accelDot = N<System.Windows.Shapes.Ellipse>("AccelDot");
            _accelText = N<TextBlock>("AccelText");
            _rawStatusText = N<TextBlock>("RawStatusText");
            _stateChip = N<Border>("StateChip");
            _stateDot = N<System.Windows.Shapes.Ellipse>("StateDot");
            _stateText = N<TextBlock>("StateText");
            _roundText = N<TextBlock>("RoundText");
            _directionText = N<TextBlock>("DirectionText");
            _countBig = N<TextBlock>("CountBig");
            _yawValue = N<TextBlock>("YawValue");
            _cmValue = N<TextBlock>("CmValue");
            _stepValue = N<TextBlock>("StepValue");
            _countHintText = N<TextBlock>("CountHintText");
            _testHint = N<TextBlock>("TestHint");
            _testProgressText = N<TextBlock>("TestProgressText");
            _addCountText = N<TextBlock>("AddCountText");
            _subtractCountText = N<TextBlock>("SubtractCountText");
            _roundHintText = N<TextBlock>("RoundHintText");
            _formulaMeasureText = N<TextBlock>("FormulaMeasureText");
            _recordStateText = N<TextBlock>("RecordStateText");
            _manualCountsText = N<TextBlock>("ManualCountsText");
            _hudButton = N<Button>("HudToggleButton");
            _hudButton.Click += delegate { ToggleHud(); };
            _testTurnButton = N<Button>("TestTurnButton");
            _addButton = N<Button>("AddButton");
            _correctButton = N<Button>("CorrectButton");
            _subtractButton = N<Button>("SubtractButton");
            _verifyButton = N<Button>("VerifyButton");
            _recordButton = N<Button>("RecordButton");
            _applyManualButton = N<Button>("ApplyManualButton");
            _cancelRecordButton = N<Button>("CancelRecordButton");
            _clearSamplesButton = N<Button>("ClearSamplesButton");
            _deleteSampleButton = N<Button>("DeleteSampleButton");
            _savePresetButton = N<Button>("SavePresetButton");
            _resetButton = N<Button>("ResetButton");
            _testProgress = N<ProgressBar>("TestProgress");
            _stepBox = N<TextBox>("StepBox");
            _verifyTurnsBox = N<TextBox>("VerifyTurnsBox");
            _dpiBox = N<TextBox>("DpiBox");
            _measureSensBox = N<TextBox>("MeasureSensBox");
            _autoStepCheck = N<CheckBox>("AutoStepCheck");
            _dirRight = N<RadioButton>("DirRight");
            _dirLeft = N<RadioButton>("DirLeft");
            _samplesList = N<ListBox>("SamplesList");
            _samplesEmptyText = N<TextBlock>("SamplesEmptyText");
            _statsCount = N<TextBlock>("StatsCount");
            _statsYaw = N<TextBlock>("StatsYaw");
            _statsCm = N<TextBlock>("StatsCm");
            _statsSigma = N<TextBlock>("StatsSigma");

            _sourceCombo = N<ComboBox>("SourceGameCombo");
            _targetCombo = N<ComboBox>("TargetGameCombo");
            _sourceGameNote = N<TextBlock>("SourceGameNote");
            _targetGameNote = N<TextBlock>("TargetGameNote");
            _sourceHipBox = N<TextBox>("SourceHipBox");
            _sourceAdsBox = N<TextBox>("SourceAdsBox");
            _sourceDpiBox = N<TextBox>("SourceDpiBox");
            _sourceAdsMultBox = N<TextBox>("SourceAdsMultBox");
            _targetDpiBox = N<TextBox>("TargetDpiBox");
            _targetAdsMultBox = N<TextBox>("TargetAdsMultBox");
            _precisionBox = N<TextBox>("PrecisionBox");
            _adsModeCheck = N<CheckBox>("AdsModeCheck");
            _sourceYawText = N<TextBlock>("SourceYawText");
            _sourceCmText = N<TextBlock>("SourceCmText");
            _sourceModeText = N<TextBlock>("SourceModeText");
            _targetYawText = N<TextBlock>("TargetYawText");
            _targetCmText = N<TextBlock>("TargetCmText");
            _targetModeText = N<TextBlock>("TargetModeText");
            _resultModeText = N<TextBlock>("ResultModeText");
            _targetSensBig = N<TextBlock>("TargetSensBig");
            _targetSensRounded = N<TextBlock>("TargetSensRounded");
            _cmMatchChip = N<Border>("CmMatchChip");
            _cmMatchText = N<TextBlock>("CmMatchText");
            _resultSourceCm = N<TextBlock>("ResultSourceCm");
            _resultTargetCm = N<TextBlock>("ResultTargetCm");
            _resultDeltaText = N<TextBlock>("ResultDeltaText");
            _formulaYawText = N<TextBlock>("FormulaYawText");
            _formulaCmText = N<TextBlock>("FormulaCmText");
            _formulaConvertText = N<TextBlock>("FormulaConvertText");
            _formulaSubstitutionText = N<TextBlock>("FormulaSubstitutionText");
            _formulaCheckText = N<TextBlock>("FormulaCheckText");
            _precisionHintText = N<TextBlock>("PrecisionHintText");
            _gameCountText = N<TextBlock>("GameCountText");
            _gameSelectionText = N<TextBlock>("GameSelectionText");
            _gamesList = N<ListBox>("GamesList");
            _copyResultButton = N<Button>("CopyResultButton");
            _swapButton = N<Button>("SwapButton");
            _useSourceButton = N<Button>("UseSourceButton");
            _useTargetButton = N<Button>("UseTargetButton");
            _deletePresetButton = N<Button>("DeletePresetButton");
            _savePresetFromDbButton = N<Button>("SavePresetFromDbButton");
            _dataPathText = N<TextBlock>("DataPathText");

            _toast = N<Border>("Toast");
            _toastText = N<TextBlock>("ToastText");
            _overlay = N<Grid>("Overlay");
            _overlayTitle = N<TextBlock>("OverlayTitle");
            _overlayMessage = N<TextBlock>("OverlayMessage");
            _overlayFieldsPanel = N<StackPanel>("OverlayFieldsPanel");
            _presetNameBox = N<TextBox>("PresetNameBox");
            _presetYawBox = N<TextBox>("PresetYawBox");
            _presetAdsBox = N<TextBox>("PresetAdsBox");
            _presetNoteBox = N<TextBox>("PresetNoteBox");
            _presetMeasuredText = N<TextBlock>("PresetMeasuredText");
            _overlayErrorText = N<TextBlock>("OverlayErrorText");
            _overlaySecondaryButton = N<Button>("OverlaySecondaryButton");
            _overlayPrimaryButton = N<Button>("OverlayPrimaryButton");
            _overlayCloseButton = N<Button>("OverlayCloseButton");

            _recordTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
            _recordTimer.Tick += OnRecordTimerTick;
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.0) };
            _toastTimer.Tick += delegate { _toastTimer.Stop(); _toast.Visibility = Visibility.Collapsed; };
            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
            _saveTimer.Tick += delegate { _saveTimer.Stop(); SaveSettings(); };

            _samplesList.ItemsSource = _sampleRows;
            _gamesList.ItemsSource = _gameRows;
            _testProgress.Minimum = 0;
            _testProgress.Maximum = 100;

            _navMeasure.Checked += delegate { ShowPage(true); };
            _navConvert.Checked += delegate { ShowPage(false); };
            _testTurnButton.Click += OnTestTurnClicked;
            _addButton.Click += delegate { AdjustCount(1); };
            _subtractButton.Click += delegate { AdjustCount(-1); };
            _correctButton.Click += OnCorrectClicked;
            _verifyButton.Click += OnVerifyClicked;
            _recordButton.Click += delegate { ToggleManualRecording(); };
            _cancelRecordButton.Click += delegate { CancelManualRecording(); };
            _applyManualButton.Click += OnApplyManualClicked;
            _clearSamplesButton.Click += OnClearSamplesClicked;
            _deleteSampleButton.Click += OnDeleteSampleClicked;
            _savePresetButton.Click += OnSavePresetClicked;
            _savePresetFromDbButton.Click += OnSavePresetClicked;
            N<Button>("SaveMeasuredPresetButton").Click += OnSavePresetClicked;
            _resetButton.Click += delegate { ResetMeasurement(); };

            _stepBox.TextChanged += delegate { OnStepTextChanged(); };
            _dpiBox.TextChanged += delegate { OnDpiTextChanged(); };
            _measureSensBox.TextChanged += delegate { OnMeasureSensChanged(); };
            _verifyTurnsBox.TextChanged += delegate { OnVerifyTurnsChanged(); };
            _precisionBox.TextChanged += delegate { OnPrecisionChanged(); };
            _autoStepCheck.Checked += delegate { OnAutoStepChanged(); };
            _autoStepCheck.Unchecked += delegate { OnAutoStepChanged(); };
            _dirRight.Checked += delegate { OnDirectionChanged(true); };
            _dirLeft.Checked += delegate { OnDirectionChanged(false); };

            _sourceHipBox.TextChanged += delegate { OnConversionInputChanged(); };
            _sourceAdsBox.TextChanged += delegate { OnConversionInputChanged(); };
            _sourceDpiBox.TextChanged += delegate { OnConversionInputChanged(); };
            _sourceAdsMultBox.TextChanged += delegate { OnConversionInputChanged(); };
            _targetDpiBox.TextChanged += delegate { OnConversionInputChanged(); };
            _targetAdsMultBox.TextChanged += delegate { OnConversionInputChanged(); };
            _adsModeCheck.Checked += delegate { OnAdsModeChanged(); };
            _adsModeCheck.Unchecked += delegate { OnAdsModeChanged(); };
            _sourceCombo.SelectionChanged += OnSourceComboChanged;
            _targetCombo.SelectionChanged += OnTargetComboChanged;
            _swapButton.Click += OnSwapClicked;
            _copyResultButton.Click += OnCopyResultClicked;
            _useSourceButton.Click += delegate { UseSelectedAsSource(); };
            _useTargetButton.Click += delegate { UseSelectedAsTarget(); };
            _deletePresetButton.Click += OnDeletePresetClicked;
            _gamesList.SelectionChanged += OnGameSelectionChanged;

            _samplesList.SelectionChanged += delegate
            {
                _deleteSampleButton.IsEnabled = !_busy && _samplesList.SelectedItem is SampleRow;
            };

            N<Button>("MouseSettingsButton").Click += delegate
            {
                try
                {
                    Process.Start(new ProcessStartInfo("ms-settings:mouse") { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    ShowToast("无法打开 Windows 鼠标设置：" + ex.Message);
                }
            };
            N<Button>("OpenDataButton").Click += delegate
            {
                try { AppPaths.OpenDataFolder(); }
                catch (Exception ex) { ShowToast("无法打开数据目录：" + ex.Message); }
            };

            _overlayCloseButton.Click += delegate { HideOverlay(); };
            _overlaySecondaryButton.Click += delegate { HideOverlay(); };
            _overlayPrimaryButton.Click += OnOverlayPrimaryClicked;
        }

        private T N<T>(string name) where T : class
        {
            var value = _root.FindName(name) as T;
            if (value == null) throw new InvalidOperationException("界面缺少控件：" + name);
            return value;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            SystemChecks.ApplyDarkTitleBar(this);

            var hwnd = new WindowInteropHelper(this).Handle;
            _hotkeys = new GlobalHotkeys(hwnd);
            _hotkeys.Pressed += OnHotkeyPressed;
            try { _hotkeys.RegisterDefaults(); }
            catch (Exception ex) { _store.AppendError("RegisterHotkeys", ex); }

            _hudEnabled = _settings.HudEnabled;
            try
            {
                _hud = new HudWindow();
            }
            catch (Exception ex)
            {
                _store.AppendError("CreateHud", ex);
                _hudEnabled = false;
            }
            UpdateHudButton();

            _recorder = new RawMouseRecorder(hwnd);
            if (!_recorder.IsRegistered)
                _store.AppendError("RegisterRawInput", new InvalidOperationException("Win32 error " + _recorder.RegistrationError));

            _lowRecorder = new LowLevelMouseRecorder();
            if (!_lowRecorder.EnsureInstalled())
                _store.AppendError("InstallLowLevelMouseHook", new InvalidOperationException("Win32 error " + _lowRecorder.InstallError));

            UpdateAccelerationChip();
            var failed = _hotkeys.Bindings.Where(b => !b.Registered).ToList();
            var parts = new List<string>();
            if (_recorder.IsRegistered && _lowRecorder.IsInstalled) parts.Add("Raw Input 就绪 · 钩子兜底");
            else if (_recorder.IsRegistered) parts.Add("Raw Input 就绪");
            else if (_lowRecorder.IsInstalled) parts.Add("Raw Input 不可用 · 钩子兜底");
            else parts.Add("手动录制不可用");
            if (failed.Count == 0) parts.Add("F3–F10 热键就绪");
            else parts.Add("热键冲突：" + string.Join("、", failed.Select(b => b.KeyText)));
            _rawStatusText.Text = string.Join(" · ", parts);
            _rawStatusText.ToolTip = _recorder.IsRegistered
                ? "手动录制优先用 WM_INPUT 读取物理鼠标相对位移；后台独占到游戏时自动改用全局低级鼠标钩子。试转通过 SendInput 发送相对移动。"
                : "Raw Input 未就绪，手动录制将使用全局低级鼠标钩子；试转仍可尝试。";

            _dataPathText.Text = AppPaths.IsPortable
                ? "数据：exe 同目录\\YawLabData（便携模式）"
                : "数据：%LocalAppData%\\YawLab";
            _dataPathText.ToolTip = AppPaths.Root;

            if (!string.IsNullOrEmpty(_startupWarning)) ShowToast(_startupWarning);
            else if (failed.Count > 0) ShowToast("有热键被其它程序占用；仍可点按钮操作。");
            else if (!_recorder.IsRegistered && !_lowRecorder.IsInstalled) ShowToast("手动录制不可用：Raw Input 与鼠标钩子都未就绪。");

            _testProgress.Value = 0;
            _overlay.Visibility = Visibility.Collapsed;
            _toast.Visibility = Visibility.Collapsed;
            _root.Opacity = 0;
            _root.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
            UpdateAll();
        }

        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_disposed) return;
            _disposed = true;
            _closing = true;
            try { if (_sendCts != null) _sendCts.Cancel(); } catch { }
            try { if (_recordTimer != null) _recordTimer.Stop(); } catch { }
            try { if (_toastTimer != null) _toastTimer.Stop(); } catch { }
            try { if (_saveTimer != null) _saveTimer.Stop(); } catch { }
            try { CaptureSettings(); _store.SaveSettings(_settings); } catch { }
            try { if (_hud != null) { _hud.Close(); _hud = null; } } catch { }
            try { if (_recorder != null) _recorder.Dispose(); } catch { }
            try { if (_lowRecorder != null) _lowRecorder.Dispose(); } catch { }
            try { if (_hotkeys != null) _hotkeys.Dispose(); } catch { }
        }

        private void OnWindowActivated(object sender, EventArgs e)
        {
            // The HUD is for the game. Hide it while the main window has focus so it
            // never covers the app's own header or controls.
            if (_hud != null) _hud.HideHud();
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            if (!_hudEnabled || _closing || _disposed || _hud == null) return;
            UpdateMeasureUi();
            _hud.ShowHud();
        }

        private void ToggleHud()
        {
            if (_hud == null) return;
            _hudEnabled = !_hudEnabled;
            _settings.HudEnabled = _hudEnabled;
            UpdateHudButton();
            if (_hudEnabled)
            {
                if (!IsActive)
                {
                    UpdateMeasureUi();
                    _hud.ShowHud();
                    ShowToast("游戏悬浮窗已开启：右上角置顶显示。");
                }
                else
                {
                    ShowToast("游戏悬浮窗已开启：切到游戏后显示在屏幕右上角。");
                }
            }
            else
            {
                _hud.HideHud();
                ShowToast("游戏悬浮窗已关闭；按 F3 可重新开启。");
            }
            ScheduleSave();
        }

        private void UpdateHudButton()
        {
            if (_hudButton == null) return;
            _hudButton.Content = _hudEnabled ? "悬浮窗 开  F3" : "悬浮窗 关  F3";
            _hudButton.Foreground = Brush(_hudEnabled ? "#4CB782" : "#8A8F98");
            _hudButton.ToolTip = _hudEnabled
                ? "游戏内右上角置顶小窗已开启：切到游戏后自动显示，F3 关闭。"
                : "游戏内右上角置顶小窗已关闭：F3 开启。";
        }

        private void UpdateHud(long counts, double yaw, double cm)
        {
            if (_hud == null) return;
            _hud.Update(counts, yaw, cm, _state.Step, _settings.DirectionRight,
                _round, _samples.Count, _busy, _recording);
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _overlay.Visibility == Visibility.Visible)
            {
                HideOverlay();
                e.Handled = true;
            }
        }

        private void ApplySettingsToUi()
        {
            _initializing = true;
            try
            {
                _stepBox.Text = _state.Step.ToString(CultureInfo.InvariantCulture);
                _autoStepCheck.IsChecked = _state.AutoStep;
                _dpiBox.Text = FormatSetting(_settings.Dpi);
                _measureSensBox.Text = FormatSetting(_settings.MeasureSensitivity);
                _verifyTurnsBox.Text = _settings.VerifyTurns.ToString(CultureInfo.InvariantCulture);
                _precisionBox.Text = _settings.ResultPrecision.ToString(CultureInfo.InvariantCulture);
                _dirRight.IsChecked = _settings.DirectionRight;
                _dirLeft.IsChecked = !_settings.DirectionRight;

                _sourceHipBox.Text = FormatSetting(_settings.SourceHipSens);
                _sourceAdsBox.Text = FormatSetting(_settings.SourceAdsSens);
                _sourceDpiBox.Text = FormatSetting(_settings.SourceDpi);
                _targetDpiBox.Text = FormatSetting(_settings.TargetDpi);
                _sourceAdsMultBox.Text = FormatSetting(_settings.SourceAdsMultiplier);
                _targetAdsMultBox.Text = FormatSetting(_settings.TargetAdsMultiplier);
                _adsModeCheck.IsChecked = _settings.AdsMode;

                _toast.Visibility = Visibility.Collapsed;
                _overlay.Visibility = Visibility.Collapsed;
            }
            finally
            {
                _initializing = false;
            }
        }

        private void UpdateAll()
        {
            UpdateMeasureUi();
            UpdateStats();
            UpdateGameInfo();
            UpdateConversion();
            UpdateManualUi();
        }

        private void ShowPage(bool measure)
        {
            if (_measurePage == null) return;
            _measurePage.Visibility = measure ? Visibility.Visible : Visibility.Collapsed;
            _convertPage.Visibility = measure ? Visibility.Collapsed : Visibility.Visible;
            _navMeasure.IsChecked = measure;
            _navConvert.IsChecked = !measure;
            if (!measure) UpdateConversion();
            var target = measure ? _measurePage : _convertPage;
            if (!_initializing)
            {
                target.Opacity = 0;
                target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
            }
        }
    }
}
