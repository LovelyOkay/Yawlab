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
    public sealed class MainWindow : Window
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

        private enum PageKind
        {
            Measure,
            Convert,
            Library,
            Settings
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
        private RadioButton _navLibrary;
        private RadioButton _navSettings;
        private Grid _measurePage;
        private Grid _convertPage;
        private Grid _libraryPage;
        private Grid _settingsPage;
        private TextBox _searchBox;
        private TextBox _gameSearchBox;
        private TextBlock _gameSearchPlaceholder;
        private TextBlock _searchPlaceholder;
        private TextBlock _calibrationStepText;
        private ProgressBar _calibrationProgress;
        private TextBlock _versionText;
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
        private ComboBox _gameFpsBox;
        private TextBlock _framePacingText;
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
            ShowPage(PageKind.Measure);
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
            Width = 1440;
            Height = 940;
            MinWidth = 1320;
            MinHeight = 760;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.CanResize;
            Background = Brush("#0A0A0A");
            Foreground = Brush("#FFFFFF");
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
            _navLibrary = N<RadioButton>("NavLibrary");
            _navSettings = N<RadioButton>("NavSettings");
            _measurePage = N<Grid>("MeasurePage");
            _convertPage = N<Grid>("ConvertPage");
            _libraryPage = N<Grid>("LibraryPage");
            _settingsPage = N<Grid>("SettingsPage");
            _searchBox = N<TextBox>("SearchBox");
            _gameSearchBox = N<TextBox>("GameSearchBox");
            _gameSearchPlaceholder = N<TextBlock>("GameSearchPlaceholder");
            _searchPlaceholder = N<TextBlock>("SearchPlaceholder");
            _calibrationStepText = N<TextBlock>("CalibrationStepText");
            _calibrationProgress = N<ProgressBar>("CalibrationProgress");
            _versionText = N<TextBlock>("VersionText");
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
            _gameFpsBox = N<ComboBox>("GameFpsBox");
            _framePacingText = N<TextBlock>("FramePacingText");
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

            try
            {
                var version = Assembly.GetExecutingAssembly().GetName().Version;
                if (version != null)
                    _versionText.Text = "YawLab " + version.ToString(3);
            }
            catch { }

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

            _navMeasure.Checked += delegate { ShowPage(PageKind.Measure); };
            _navConvert.Checked += delegate { ShowPage(PageKind.Convert); };
            _navLibrary.Checked += delegate { ShowPage(PageKind.Library); };
            _navSettings.Checked += delegate { ShowPage(PageKind.Settings); };
            _searchBox.TextChanged += delegate { OnSearchTextChanged(); };
            _gameSearchBox.TextChanged += delegate { RebuildGamesList(); };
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
            _gameFpsBox.SelectionChanged += delegate { OnGameFpsChanged(); };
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
            _rawStatusText.Text = parts[0];
            string hotkeyStatus = failed.Count == 0
                ? "F3–F10 热键就绪"
                : "热键冲突：" + string.Join("、", failed.Select(b => b.KeyText));
            _rawStatusText.ToolTip = (_recorder.IsRegistered
                ? "手动录制优先用 WM_INPUT 读取物理鼠标相对位移；后台独占到游戏时自动改用全局低级鼠标钩子。试转通过 SendInput 发送相对移动。\n"
                : "Raw Input 未就绪，手动录制将使用全局低级鼠标钩子；试转仍可尝试。\n") + hotkeyStatus;

            _dataPathText.Text = "数据：" + AppPaths.Root + (AppPaths.IsPortable ? "（便携模式）" : string.Empty);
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
            _hudButton.Content = _hudEnabled ? "悬浮窗：开  F3" : "悬浮窗：关  F3";
            _hudButton.Foreground = Brush(_hudEnabled ? "#60CDFF" : "#8A8A8A");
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
            else if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control && _searchBox != null)
            {
                _searchBox.Focus();
                _searchBox.SelectAll();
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
                InitializeGameFpsBox();
                UpdateFramePacingText();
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

        private void ShowPage(PageKind page)
        {
            if (_measurePage == null) return;

            _measurePage.Visibility = page == PageKind.Measure ? Visibility.Visible : Visibility.Collapsed;
            _convertPage.Visibility = page == PageKind.Convert ? Visibility.Visible : Visibility.Collapsed;
            _libraryPage.Visibility = page == PageKind.Library ? Visibility.Visible : Visibility.Collapsed;
            _settingsPage.Visibility = page == PageKind.Settings ? Visibility.Visible : Visibility.Collapsed;

            _navMeasure.IsChecked = page == PageKind.Measure;
            _navConvert.IsChecked = page == PageKind.Convert;
            _navLibrary.IsChecked = page == PageKind.Library;
            _navSettings.IsChecked = page == PageKind.Settings;

            if (page == PageKind.Convert) UpdateConversion();
            if (page == PageKind.Library) RebuildGamesList();

            var target = page == PageKind.Measure ? _measurePage
                : page == PageKind.Convert ? _convertPage
                : page == PageKind.Library ? _libraryPage
                : (FrameworkElement)_settingsPage;
            if (!_initializing && target != null)
            {
                target.Opacity = 0;
                target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
            }
        }

        private void OnSearchTextChanged()
        {
            if (_searchPlaceholder != null)
                _searchPlaceholder.Visibility = string.IsNullOrWhiteSpace(_searchBox.Text)
                    ? Visibility.Visible : Visibility.Collapsed;

            string query = (_searchBox.Text ?? "").Trim();
            if (query.Length == 0) return;

            if (query.Contains("标定") || query.Contains("测量") || query.Contains("yaw"))
            {
                ShowPage(PageKind.Measure);
            }
            else if (query.Contains("换算") || query.Contains("灵敏"))
            {
                ShowPage(PageKind.Convert);
            }
            else if (query.Contains("设置") || query.Contains("悬浮") || query.Contains("HUD", StringComparison.OrdinalIgnoreCase))
            {
                ShowPage(PageKind.Settings);
            }
            else if (query.Contains("游戏") || query.Contains("库"))
            {
                ShowPage(PageKind.Library);
            }
            else
            {
                ShowPage(PageKind.Library);
                if (_gameSearchBox != null)
                {
                    _gameSearchBox.Text = query;
                    RebuildGamesList();
                }
            }
        }

        // ------------------------------------------------------------------ measurement

        private void UpdateMeasureUi()
        {
            if (_countBig == null) return;
            long counts = _state.CountsPerTurn;
            double dpi = ReadDouble(_dpiBox, _settings.Dpi);
            double sens = ReadDouble(_measureSensBox, _settings.MeasureSensitivity);
            if (dpi <= 0) dpi = 800;
            if (sens <= 0) sens = 1.0;

            double yaw = counts > 0 ? 360.0 / (counts * sens) : 0;
            double cm = counts > 0 ? (2.54 * counts) / dpi : 0;

            _countBig.Text = counts.ToString("N0", CultureInfo.InvariantCulture);
            _yawValue.Text = counts > 0 ? Format(yaw, 6) : "—";
            _cmValue.Text = counts > 0 ? Format(cm, 2) : "—";
            _stepValue.Text = _state.Step.ToString("N0", CultureInfo.InvariantCulture);
            _addCountText.Text = "+" + _state.Step.ToString("N0", CultureInfo.InvariantCulture);
            _subtractCountText.Text = "−" + _state.Step.ToString("N0", CultureInfo.InvariantCulture);
            _roundText.Text = "第 " + _round + " 轮";
            _directionText.Text = _settings.DirectionRight ? "向右" : "向左";

            if (counts <= 0)
            {
                _countHintText.Text = "还没有初始 count：先试转一圈，或用 F4 手动录一圈作为估计。";
                _roundHintText.Text = "测量前请在游戏里把腰射灵敏度设为 1.00（或在下方填写实际值）。";
            }
            else
            {
                _countHintText.Text = "当前累计 count；yaw = 360 ÷ (count × 测量灵敏度)。";
                _roundHintText.Text = "没回到原点按 F7 加量；转过头按 F8 减量。反复到准星精确回正。";
            }

            if (Math.Abs(sens - 1.0) < 0.0000001)
            {
                _formulaMeasureText.Text = counts > 0
                    ? "yaw = 360 ÷ " + counts.ToString("N0", CultureInfo.InvariantCulture) + " = " + Format(yaw, 8) +
                      " °/count\ncm/360° = 2.54 × " + counts.ToString("N0", CultureInfo.InvariantCulture) +
                      " ÷ " + Format(dpi, 0) + " = " + Format(cm, 2) + " cm"
                    : "yaw = 360 ÷ count；cm/360° = 2.54 × count ÷ DPI。先得到一个初始 count。";
            }
            else
            {
                _formulaMeasureText.Text = counts > 0
                    ? "yaw = 360 ÷ (" + counts.ToString("N0", CultureInfo.InvariantCulture) + " × " + Format(sens, 3) +
                      ") = " + Format(yaw, 8) + " °/count\ncm/360° = 2.54 × count ÷ DPI = " + Format(cm, 2) +
                      " cm（归一化到灵敏度 1.00 的 yaw）"
                    : "yaw = 360 ÷ (count × 测量灵敏度)。先得到一个初始 count。";
            }

            double duration = 0;
            if (counts > 0)
            {
                int chunk = Math.Max(1, _settings.ChunkCounts);
                int delay = Math.Max(0, _settings.InterChunkDelayMs);
                long frames = (counts + chunk - 1) / chunk;
                int settle = Math.Max(Math.Max(0, _settings.PostDelayMs), Math.Max(3, 3 * delay));
                duration = (_settings.PreDelayMs + frames * delay + settle) / 1000.0 + 0.15;
            }
            _testHint.Text = counts > 0
                ? "发送 " + counts.ToString("N0", CultureInfo.InvariantCulture) + " counts · 约 " +
                  duration.ToString("0.0", CultureInfo.InvariantCulture) + " 秒 · 建议在游戏内按 F6"
                : "先在游戏内把灵敏度设为 1.00，再按 F6 或 F4。";

            bool canAct = !_busy && !_recording && counts > 0;
            _testTurnButton.IsEnabled = canAct;
            _addButton.IsEnabled = canAct;
            _subtractButton.IsEnabled = canAct;
            _correctButton.IsEnabled = !_busy && !_recording && counts > 0;
            _verifyButton.IsEnabled = canAct;
            _recordButton.IsEnabled = !_busy;
            _savePresetButton.IsEnabled = !_busy && (counts > 0 || _samples.Count > 0);
            _clearSamplesButton.IsEnabled = !_busy && _samples.Count > 0;
            _deleteSampleButton.IsEnabled = !_busy && _samplesList.SelectedItem is SampleRow;

            if (_calibrationStepText != null)
            {
                int step = counts <= 0 ? 1 : (_samples.Count >= 2 ? 4 : (_samples.Count > 0 ? 3 : 2));
                string label = step == 1 ? "对准固定地标"
                    : step == 2 ? "试转微调"
                    : step == 3 ? "多轮取样"
                    : "保存预设";
                _calibrationStepText.Text = "第 " + step + " 步，共 4 步 · " + label;
                if (_calibrationProgress != null)
                    _calibrationProgress.Value = step * 25;
            }

            UpdateManualUi();
            UpdateStateChip();
            UpdateHud(counts, yaw, cm);
        }

        private void UpdateStateChip()
        {
            if (_stateChip == null) return;
            string background;
            string foreground;
            string label;
            if (_busy)
            {
                background = "#0E2A3A";
                foreground = "#60CDFF";
                label = "正在试转";
            }
            else if (_recording)
            {
                background = "#3A1E24";
                foreground = "#FF99A4";
                label = "手动录制中";
            }
            else if (_state.CountsPerTurn <= 0)
            {
                background = "#332A0E";
                foreground = "#FCE100";
                label = "待初始估计";
            }
            else
            {
                background = "#173A2A";
                foreground = "#6CCB5F";
                label = "待试转";
            }
            _stateChip.Background = Brush(background);
            _stateChip.BorderBrush = Brush(foreground);
            _stateDot.Fill = Brush(foreground);
            _stateText.Text = label;
            _stateText.Foreground = Brush(foreground);
        }

        private void UpdateManualUi()
        {
            if (_recordButton == null) return;
            _recordButton.Content = _recording ? "停止并回填    F4" : "开始手动录一圈    F4";
            _cancelRecordButton.Visibility = _recording ? Visibility.Visible : Visibility.Collapsed;
            _cancelRecordButton.IsEnabled = _recording;
            if (_recording)
            {
                _recordStateText.Text = "录制中：用鼠标在游戏里转一圈，回正后按 F4 停止。";
                _manualCountsText.Text = _recorder == null
                    ? "Raw Input 未就绪"
                    : _recorder.LiveCounts.ToString("N0", CultureInfo.InvariantCulture) + " counts · " +
                      _recorder.LiveDuration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";
                _manualCountsText.Foreground = Brush("#FF9FA9");
            }
            else if (_manual != null)
            {
                _recordStateText.Text = "录制完成：确认无误后回填为初始 count。";
                _manualCountsText.Text = _manual.Counts.ToString("N0", CultureInfo.InvariantCulture) +
                    " counts · " + _manual.Duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";
                _manualCountsText.Foreground = Brush("#72E0A6");
            }
            else
            {
                _recordStateText.Text = "手动兜底：按 F4 开始，转一圈回正，再按 F4 停止。";
                _manualCountsText.Text = "Raw Input 未开始";
                _manualCountsText.Foreground = Brush("#5F7189");
            }
            _applyManualButton.IsEnabled = !_busy && !_recording && _manual != null && _manual.Counts > 0;
        }

        private void OnStepTextChanged()
        {
            if (_initializing) return;
            int step;
            if (int.TryParse(_stepBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out step) && step > 0)
            {
                _state.SetStep(step);
                _settings.Step = _state.Step;
                UpdateMeasureUi();
                ScheduleSave();
            }
        }

        private void OnDpiTextChanged()
        {
            if (_initializing) return;
            double dpi;
            if (TryParseDouble(_dpiBox.Text, out dpi) && dpi > 0 && dpi <= 100000)
            {
                _settings.Dpi = dpi;
                UpdateMeasureUi();
                ScheduleSave();
            }
        }

        private void OnMeasureSensChanged()
        {
            if (_initializing) return;
            double sens;
            if (TryParseDouble(_measureSensBox.Text, out sens) && sens > 0)
            {
                _settings.MeasureSensitivity = sens;
                UpdateMeasureUi();
                ScheduleSave();
            }
        }

        private void OnVerifyTurnsChanged()
        {
            if (_initializing) return;
            int turns;
            if (int.TryParse(_verifyTurnsBox.Text.Trim(), out turns))
            {
                _settings.VerifyTurns = Math.Max(2, Math.Min(20, turns));
                ScheduleSave();
            }
        }

        // One small constant payload per rendered frame. Choosing the game's actual refresh
        // rate keeps the cadence aligned instead of piling two batches into one frame.
        private static readonly int[] GameFpsChoices = { 30, 60, 90, 120, 144, 165, 240 };

        private void InitializeGameFpsBox()
        {
            if (_gameFpsBox == null || _settings == null) return;

            _gameFpsBox.Items.Clear();
            int selectedIndex = -1;
            for (int i = 0; i < GameFpsChoices.Length; i++)
            {
                int fps = GameFpsChoices[i];
                _gameFpsBox.Items.Add(fps.ToString(CultureInfo.InvariantCulture) + " fps");
                if (fps == _settings.GameFps) selectedIndex = i;
            }

            if (selectedIndex < 0)
            {
                _settings.GameFps = AppSettings.DefaultGameFps;
                _settings.ChunkCounts = AppSettings.FrameChunkCounts;
                _settings.InterChunkDelayMs = AppSettings.FrameIntervalMs(_settings.GameFps);
                selectedIndex = Array.IndexOf(GameFpsChoices, _settings.GameFps);
            }

            _gameFpsBox.SelectedIndex = selectedIndex;
        }

        private void OnGameFpsChanged()
        {
            if (_initializing || _settings == null || _gameFpsBox == null || _gameFpsBox.SelectedItem == null) return;

            string text = _gameFpsBox.SelectedItem.ToString();
            int space = text.IndexOf(' ');
            int fps;
            if (space <= 0 || !int.TryParse(text.Substring(0, space), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out fps))
                return;

            _settings.GameFps = fps;
            _settings.ChunkCounts = AppSettings.FrameChunkCounts;
            _settings.InterChunkDelayMs = AppSettings.FrameIntervalMs(fps);
            UpdateFramePacingText();
            UpdateMeasureUi();
            ScheduleSave();
        }

        private void UpdateFramePacingText()
        {
            if (_framePacingText == null || _settings == null) return;

            int fps = _settings.GameFps;
            int delay = _settings.InterChunkDelayMs;
            int hz = delay > 0 ? (int)Math.Round(1000.0 / delay) : 0;
            _framePacingText.Text = "当前：" + fps.ToString(CultureInfo.InvariantCulture) + " fps · 每帧 " +
                _settings.ChunkCounts.ToString("N0", CultureInfo.InvariantCulture) + " counts · 帧间隔 " +
                delay.ToString(CultureInfo.InvariantCulture) + " ms（≈" +
                hz.ToString(CultureInfo.InvariantCulture) + " Hz）";
        }

        private void OnAutoStepChanged()
        {
            if (_initializing) return;
            _state.AutoStep = _autoStepCheck.IsChecked == true;
            _settings.AutoStep = _state.AutoStep;
            ScheduleSave();
        }

        private void OnDirectionChanged(bool right)
        {
            if (_initializing) return;
            if (!right && _dirRight.IsChecked == true) return;
            _settings.DirectionRight = right;
            _directionText.Text = right ? "向右" : "向左";
            ScheduleSave();
        }

        private void AdjustCount(int sign)
        {
            if (_busy || _recording) return;
            if (_state.CountsPerTurn <= 0 && sign > 0)
            {
                ShowToast("先试转或手动录一圈，得到初始 count 后再加减。");
                return;
            }
            var result = _state.Adjust(sign);
            if (!result.Changed) return;
            _settings.CountsPerTurn = result.Counts;
            _settings.Step = result.Step;
            _stepBox.Text = result.Step.ToString(CultureInfo.InvariantCulture);
            _settings.DirectionRight = result.Direction > 0;
            _dirRight.IsChecked = _settings.DirectionRight;
            _dirLeft.IsChecked = !_settings.DirectionRight;
            UpdateMeasureUi();
            ScheduleSave();
            string message = "count → " + result.Counts.ToString("N0", CultureInfo.InvariantCulture);
            if (result.SteppedDown) message += "，步长自动减半为 " + result.Step;
            ShowToast(message);
        }

        private void OnCorrectClicked(object sender, RoutedEventArgs e)
        {
            if (_busy || _recording) return;
            RecordCurrentSample();
        }

        private void RecordCurrentSample()
        {
            long counts = _state.CountsPerTurn;
            if (counts <= 0) return;
            double dpi = ReadDouble(_dpiBox, _settings.Dpi);
            double sens = ReadDouble(_measureSensBox, _settings.MeasureSensitivity);
            if (dpi <= 0) dpi = 800;
            if (sens <= 0) sens = 1.0;
            double yaw = 360.0 / (counts * sens);
            double cm = 2.54 * counts / dpi;
            var sample = new MeasurementSample
            {
                Timestamp = DateTime.Now,
                Counts = counts,
                Yaw = yaw,
                Dpi = dpi,
                Cm360 = cm,
                Note = "第 " + _round + " 轮 · 测量灵敏度 " + Format(sens, 4)
            };
            int recordedRound = _round;
            _samples.Add(sample);
            RebuildSamples();
            SaveSamples();
            _round++;
            _roundText.Text = "第 " + _round + " 轮";
            UpdateStats();
            ShowToast("已记录第 " + recordedRound + " 轮：yaw " + Format(yaw, 6) + "，cm/360° " + Format(cm, 2));
        }

        private void RebuildSamples()
        {
            _sampleRows.Clear();
            foreach (var sample in _samples.OrderByDescending(s => s.Timestamp))
                _sampleRows.Add(new SampleRow(sample));
            if (_samplesEmptyText != null)
                _samplesEmptyText.Visibility = _samples.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_clearSamplesButton != null)
                _clearSamplesButton.IsEnabled = !_busy && _samples.Count > 0;
            if (_deleteSampleButton != null)
                _deleteSampleButton.IsEnabled = !_busy && _samplesList.SelectedItem is SampleRow;
        }

        private void UpdateStats()
        {
            if (_statsCount == null) return;
            var stats = SensitivityMath.ComputeStatistics(_samples);
            if (_samples.Count == 0)
            {
                _statsCount.Text = "0";
                _statsYaw.Text = "—";
                _statsCm.Text = "—";
                _statsSigma.Text = "—";
                return;
            }
            _statsCount.Text = _samples.Count.ToString(CultureInfo.InvariantCulture);
            _statsYaw.Text = Format(stats.MeanYaw, 6);
            _statsCm.Text = Format(stats.MeanCm360, 2);
            _statsSigma.Text = Format(stats.StdDevCounts, 1);
        }

        private void OnDeleteSampleClicked(object sender, RoutedEventArgs e)
        {
            var row = _samplesList.SelectedItem as SampleRow;
            if (row == null || _busy) return;
            _samples.Remove(row.Sample);
            RebuildSamples();
            SaveSamples();
            UpdateStats();
            ShowToast("已删除该样本。");
        }

        private void OnClearSamplesClicked(object sender, RoutedEventArgs e)
        {
            if (_samples.Count == 0) return;
            ShowConfirm(OverlayMode.ConfirmClearSamples, "清空全部样本？",
                "将删除 " + _samples.Count + " 个测量样本，但不会清除当前 count 或自定义游戏预设。",
                "清空样本", "取消");
        }

        private void OnApplyManualClicked(object sender, RoutedEventArgs e)
        {
            if (_busy || _recording || _manual == null || _manual.Counts <= 0) return;
            long counts = _manual.Counts;
            int step = Math.Max(1, (int)Math.Round(counts * 0.005));
            _state.SetCounts(counts, step, true);
            _settings.CountsPerTurn = counts;
            _settings.Step = step;
            _settings.LastManualCounts = counts;
            _stepBox.Text = step.ToString(CultureInfo.InvariantCulture);
            _manual = null;
            _round = 1;
            UpdateMeasureUi();
            UpdateManualUi();
            ScheduleSave();
            ShowToast("已用 " + counts.ToString("N0", CultureInfo.InvariantCulture) + " counts 作为初始估计；现在按 F6 复核。");
        }

        private void ToggleManualRecording()
        {
            if (_busy) return;
            if (_recording)
            {
                StopManualRecording();
                return;
            }
            bool rawReady = _recorder != null && _recorder.IsRegistered;
            bool hookReady = _lowRecorder != null && _lowRecorder.IsInstalled;
            if (!rawReady && !hookReady)
            {
                ShowToast("手动录制不可用：Raw Input 与全局鼠标钩子都未就绪。");
                return;
            }
            try
            {
                if (rawReady) _recorder.Start();
                if (hookReady) _lowRecorder.Start();
                _recording = true;
                _manual = null;
                _recordTimer.Start();
                UpdateMeasureUi();
                UpdateManualUi();
                ShowToast(hookReady && !rawReady
                    ? "开始录制（钩子兜底）：用鼠标在游戏里转一圈，回正后按 F4 停止。"
                    : "开始录制：用鼠标在游戏里转一圈，回正后按 F4 停止。");
            }
            catch (Exception ex)
            {
                _store.AppendError("StartManualRecord", ex);
                ShowToast(ex.Message);
            }
        }

        private void StopManualRecording()
        {
            if (!_recording) return;
            _recording = false;
            _recordTimer.Stop();

            ManualCaptureResult raw = null;
            ManualCaptureResult hook = null;
            try { if (_recorder != null && _recorder.IsRegistered) raw = _recorder.Stop(); } catch { }
            try { if (_lowRecorder != null) hook = _lowRecorder.Stop(); } catch { }

            // Raw Input is the physical-count source; the global hook is only a fallback for
            // games that keep raw input exclusively in the background.
            if (raw != null && raw.Counts > 0) _manual = raw;
            else if (hook != null && hook.Counts > 0) _manual = hook;
            else _manual = null;

            UpdateMeasureUi();
            UpdateManualUi();
            if (_manual != null)
                ShowToast("录到 " + _manual.Counts.ToString("N0", CultureInfo.InvariantCulture) +
                    " counts" + (raw != null && raw.Counts > 0 ? "" : "（钩子估算）") +
                    "；点「应用为初始 count」或再按 F6 复核。");
            else
                ShowToast("没有录到有效鼠标位移，请重试。");
        }

        private void CancelManualRecording()
        {
            if (!_recording) return;
            _recording = false;
            _recordTimer.Stop();
            try { if (_recorder != null) _recorder.Cancel(); } catch { }
            try { if (_lowRecorder != null) _lowRecorder.Cancel(); } catch { }
            _manual = null;
            UpdateMeasureUi();
            UpdateManualUi();
            ShowToast("已取消手动录制。");
        }

        private void OnRecordTimerTick(object sender, EventArgs e)
        {
            if (!_recording) return;
            long counts = 0;
            TimeSpan duration = TimeSpan.Zero;
            if (_recorder != null && _recorder.IsRegistered)
            {
                counts = _recorder.LiveCounts;
                duration = _recorder.LiveDuration;
            }
            if (counts == 0 && _lowRecorder != null && _lowRecorder.IsInstalled)
            {
                counts = _lowRecorder.LiveCounts;
                duration = _lowRecorder.LiveDuration;
            }
            _manualCountsText.Text = counts.ToString("N0", CultureInfo.InvariantCulture) +
                " counts · " + duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";
        }

        private async void OnTestTurnClicked(object sender, RoutedEventArgs e)
        {
            await SendTurnAsync(_state.CountsPerTurn, "1 圈");
        }

        private async void OnVerifyClicked(object sender, RoutedEventArgs e)
        {
            if (_busy || _recording || _state.CountsPerTurn <= 0) return;
            int turns = 5;
            int.TryParse(_verifyTurnsBox.Text.Trim(), out turns);
            turns = Math.Max(2, Math.Min(20, turns));
            _verifyTurnsBox.Text = turns.ToString(CultureInfo.InvariantCulture);
            long total = _state.CountsPerTurn * turns;
            if (total > MeasurementLimits.MaxCounts)
            {
                ShowToast("连转总量超过安全上限 " + MeasurementLimits.MaxCounts.ToString("N0", CultureInfo.InvariantCulture) + "。");
                return;
            }
            await SendTurnAsync(total, "连续 " + turns + " 圈");
        }

        private async Task SendTurnAsync(long counts, string label)
        {
            if (_busy || _recording) return;
            if (counts <= 0)
            {
                ShowToast("count 为空：先试转或手动录一圈。");
                return;
            }
            if (counts > MeasurementLimits.MaxCounts)
            {
                ShowToast("单次发送超过安全上限 " + MeasurementLimits.MaxCounts.ToString("N0", CultureInfo.InvariantCulture) + "。");
                return;
            }

            _busy = true;
            _testProgress.Value = 0;
            _testProgressText.Text = "准备发送 " + label + "…";
            UpdateMeasureUi();

            _sendCts = new CancellationTokenSource();
            var token = _sendCts.Token;
            bool completed = false;
            try
            {
                if (!await WaitForGameForegroundAsync(token)) return;

                int signed = _settings.DirectionRight ? 1 : -1;
                long signedCounts = checked(counts * signed);
                _testProgressText.Text = "正在发送 " + label + " · " + counts.ToString("N0", CultureInfo.InvariantCulture) + " counts…";
                await Task.Delay(Math.Max(0, _settings.PreDelayMs), token);

                var progress = new Progress<InjectionProgress>(p =>
                {
                    _testProgress.Value = Math.Round(p.Fraction * 100, 1);
                    _testProgressText.Text = "发送中 " + Math.Round(p.Fraction * 100, 1).ToString("0.0", CultureInfo.InvariantCulture) +
                        "% · " + p.Sent.ToString("N0", CultureInfo.InvariantCulture) + " / " +
                        p.Total.ToString("N0", CultureInfo.InvariantCulture);
                });

                var result = await MouseInjector.SendAsync(signedCounts, _settings.ChunkCounts,
                    _settings.InterChunkDelayMs, progress, token);

                // The last SendInput may still be sitting in the game's input queue. Wait for
                // several frame intervals (never less than the configured settle time) so the
                // view is stationary before the run is declared finished.
                int settleMs = Math.Max(Math.Max(0, _settings.PostDelayMs),
                    Math.Max(3, 3 * Math.Max(0, _settings.InterChunkDelayMs)));
                _testProgress.Value = 99;
                _testProgressText.Text = "发送完成 · 等待视角静止…";
                await Task.Delay(settleMs, token);

                _testProgress.Value = 100;
                double totalSeconds = result.Elapsed.TotalSeconds + settleMs / 1000.0;
                _testProgressText.Text = "已静止 · " + result.Counts.ToString("N0", CultureInfo.InvariantCulture) +
                    " counts · " + totalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s";
                completed = true;
                ShowToast("试转完成：准星回到原点了吗？没回到按 F7，转过头按 F8。");
            }
            catch (OperationCanceledException)
            {
                _testProgressText.Text = "已取消发送。";
            }
            catch (InjectionException ex)
            {
                _store.AppendError("MouseInjector", ex);
                _testProgressText.Text = "发送失败：" + ex.Message;
                ShowToast(ex.Message);
            }
            catch (Exception ex)
            {
                _store.AppendError("SendTurn", ex);
                _testProgressText.Text = "发送失败：" + ex.Message;
                ShowToast("发送失败：" + ex.Message);
            }
            finally
            {
                if (!completed && _testProgress.Value == 100) _testProgress.Value = 0;
                _busy = false;
                _sendCts.Dispose();
                _sendCts = null;
                UpdateMeasureUi();
            }
        }

        private async Task<bool> WaitForGameForegroundAsync(CancellationToken token)
        {
            string current = SystemChecks.ForegroundProcessName(out _);
            if (!IsBlockedForeground(current)) return true;

            _testProgressText.Text = "请切回游戏窗口：3 秒后自动发送…";
            for (int i = 30; i > 0; i--)
            {
                token.ThrowIfCancellationRequested();
                _testProgressText.Text = "请切回游戏窗口：" + i + " 秒后自动发送…";
                await Task.Delay(100, token);
                current = SystemChecks.ForegroundProcessName(out _);
                if (!IsBlockedForeground(current)) return true;
            }
            _testProgressText.Text = "未检测到游戏窗口，已取消发送。";
            ShowToast("请先切回游戏窗口；否则鼠标移动会落在桌面/本程序上。");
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

        // ------------------------------------------------------------------ manual recording / hotkeys

        private void OnHotkeyPressed(object sender, HotkeyAction action)
        {
            if (_closing) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (action == HotkeyAction.ToggleHud)
                {
                    ToggleHud();
                    return;
                }
                if (_busy)
                {
                    if (action == HotkeyAction.Record && _recording) StopManualRecording();
                    return;
                }
                switch (action)
                {
                    case HotkeyAction.Record:
                        ToggleManualRecording();
                        break;
                    case HotkeyAction.Test:
                        if (!_recording) _ = SendTurnAsync(_state.CountsPerTurn, "1 圈");
                        break;
                    case HotkeyAction.Add:
                        if (!_recording) AdjustCount(1);
                        break;
                    case HotkeyAction.Subtract:
                        if (!_recording) AdjustCount(-1);
                        break;
                    case HotkeyAction.Verify:
                        if (!_recording) OnVerifyClicked(this, new RoutedEventArgs());
                        break;
                    case HotkeyAction.Reset:
                        if (!_recording) ResetMeasurement();
                        break;
                }
            }));
        }

        private void ResetMeasurement()
        {
            if (_busy || _recording) return;
            long start = _state.CountsPerTurn > 0
                ? _state.CountsPerTurn
                : (_settings.CountsPerTurn > 0 ? _settings.CountsPerTurn : AppSettings.DefaultCountsPerTurn);
            _state.SetCounts(start, 50, true);
            _settings.CountsPerTurn = start;
            _settings.Step = 50;
            _stepBox.Text = "50";
            _round = 1;
            UpdateMeasureUi();
            ScheduleSave();
            ShowToast("已重置本轮：从 " + start.ToString("N0", CultureInfo.InvariantCulture) + " counts 重新开始，步长回到 50。样本未清除。");
        }

        // ------------------------------------------------------------------ conversion

        private void RebuildGameChoices()
        {
            string sourceId = SelectedPreset(_sourceCombo) != null
                ? SelectedPreset(_sourceCombo).Id
                : _settings.SourceGameId;
            string targetId = SelectedPreset(_targetCombo) != null
                ? SelectedPreset(_targetCombo).Id
                : _settings.TargetGameId;

            _suppress = true;
            try
            {
                _choices.Clear();
                foreach (var preset in _catalog.All) _choices.Add(new GameChoice(preset));
                _sourceCombo.ItemsSource = null;
                _targetCombo.ItemsSource = null;
                _sourceCombo.ItemsSource = _choices;
                _targetCombo.ItemsSource = _choices;
                _sourceCombo.SelectedItem = FindChoice(sourceId) ?? _choices.FirstOrDefault();
                _targetCombo.SelectedItem = FindChoice(targetId) ?? _choices.Skip(1).FirstOrDefault() ?? _choices.FirstOrDefault();
            }
            finally
            {
                _suppress = false;
            }
            RebuildGamesList();
            UpdateGameInfo();
            UpdateConversion();
        }

        private GameChoice FindChoice(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            return _choices.FirstOrDefault(c => string.Equals(c.Preset.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        private static GamePreset SelectedPreset(ComboBox combo)
        {
            if (combo == null) return null;
            var choice = combo.SelectedItem as GameChoice;
            return choice == null ? null : choice.Preset;
        }

        private void SelectGame(ComboBox combo, string id)
        {
            var choice = FindChoice(id);
            if (choice != null)
            {
                _suppress = true;
                combo.SelectedItem = choice;
                _suppress = false;
            }
        }

        private void OnSourceComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppress) return;
            var preset = SelectedPreset(_sourceCombo);
            if (preset == null) return;
            _settings.SourceGameId = preset.Id;
            _sourceAdsMultBox.Text = FormatSetting(preset.AdsMultiplier > 0 ? preset.AdsMultiplier : 1.0);
            UpdateGameInfo();
            UpdateConversion();
            ScheduleSave();
        }

        private void OnTargetComboChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppress) return;
            var preset = SelectedPreset(_targetCombo);
            if (preset == null) return;
            _settings.TargetGameId = preset.Id;
            _targetAdsMultBox.Text = FormatSetting(preset.AdsMultiplier > 0 ? preset.AdsMultiplier : 1.0);
            UpdateGameInfo();
            UpdateConversion();
            ScheduleSave();
        }

        private void UpdateGameInfo()
        {
            var source = SelectedPreset(_sourceCombo);
            var target = SelectedPreset(_targetCombo);
            if (source != null)
            {
                _sourceGameNote.Text = BuildNote(source);
                _sourceGameNote.ToolTip = _sourceGameNote.Text;
            }
            if (target != null)
            {
                _targetGameNote.Text = BuildNote(target);
                _targetGameNote.ToolTip = _targetGameNote.Text;
            }
            _gameCountText.Text = _catalog.All.Count + " 款 · 自定义 " + _catalog.Custom.Count;
        }

        private static string BuildNote(GamePreset preset)
        {
            var builder = new StringBuilder();
            builder.Append(preset.SourceLabel);
            builder.Append(" · 腰射 yaw ").Append(preset.HipYawText);
            if (!string.IsNullOrWhiteSpace(preset.Engine)) builder.Append(" · ").Append(preset.Engine);
            if (!string.IsNullOrWhiteSpace(preset.SourceNote)) builder.Append("\n").Append(preset.SourceNote);
            if (preset.IsCustom && !string.IsNullOrWhiteSpace(preset.MeasuredText))
                builder.Append("\n").Append(preset.MeasuredText);
            if (!string.IsNullOrWhiteSpace(preset.AdsNote)) builder.Append("\nADS：").Append(preset.AdsNote);
            return builder.ToString();
        }

        private void UpdateConversion()
        {
            if (_targetSensBig == null) return;
            var source = SelectedPreset(_sourceCombo);
            var target = SelectedPreset(_targetCombo);
            if (source == null || target == null) return;

            bool ads = _adsModeCheck.IsChecked == true;
            int precision = ReadPrecision();
            double sourceSens = ReadDouble(ads ? _sourceAdsBox : _sourceHipBox, ads ? 0.4 : 0.4);
            double targetDpi = ReadDouble(_targetDpiBox, 800);
            double sourceDpi = ReadDouble(_sourceDpiBox, 800);
            double sourceMultiplier = ReadDouble(_sourceAdsMultBox, 1.0);
            double targetMultiplier = ReadDouble(_targetAdsMultBox, 1.0);
            if (sourceDpi <= 0) sourceDpi = 800;
            if (targetDpi <= 0) targetDpi = 800;
            if (sourceMultiplier <= 0) sourceMultiplier = 1.0;
            if (targetMultiplier <= 0) targetMultiplier = 1.0;

            double sourceYaw = ads ? source.HipYaw * sourceMultiplier : source.HipYaw;
            double targetYaw = ads ? target.HipYaw * targetMultiplier : target.HipYaw;
            double targetSens = 0;
            double sourceCm = 0;
            double targetCm = 0;
            if (sourceSens > 0 && sourceYaw > 0 && targetYaw > 0)
            {
                targetSens = SensitivityMath.ConvertSensitivity(sourceSens, sourceYaw, sourceDpi, targetYaw, targetDpi);
                sourceCm = SensitivityMath.Cm360(sourceYaw, sourceSens, sourceDpi);
                if (targetSens > 0) targetCm = SensitivityMath.Cm360(targetYaw, targetSens, targetDpi);
            }
            double delta = targetCm - sourceCm;

            _resultModeText.Text = ads ? "ADS 开镜 · 当前结果" : "腰射 · 当前结果";
            _targetSensBig.Text = targetSens > 0 ? Format(targetSens, precision) : "—";
            _targetSensRounded.Text = targetSens > 0
                ? "取整到 " + precision + " 位 → " + Format(SensitivityMath.RoundTo(targetSens, precision), precision)
                : "请输入有效的灵敏度 / DPI";
            _sourceYawText.Text = Format(sourceYaw, 6) + " °/count";
            _sourceCmText.Text = sourceCm > 0 ? Format(sourceCm, 2) + " cm/360°" : "—";
            _targetYawText.Text = Format(targetYaw, 6) + " °/count";
            _targetCmText.Text = targetCm > 0 ? Format(targetCm, 2) + " cm/360°" : "—";
            _resultSourceCm.Text = sourceCm > 0 ? Format(sourceCm, 2) + " cm" : "—";
            _resultTargetCm.Text = targetCm > 0 ? Format(targetCm, 2) + " cm" : "—";
            _resultDeltaText.Text = targetSens > 0
                ? "差值 " + (delta >= 0 ? "+" : string.Empty) + Format(delta, 2) + " cm"
                : "无法计算";
            _sourceModeText.Text = ads
                ? "开镜灵敏度 " + Format(sourceSens, 4) + " · 倍率 " + Format(sourceMultiplier, 4) + "×"
                : "腰射灵敏度 " + Format(sourceSens, 4);
            _targetModeText.Text = ads
                ? "目标开镜 yaw = 腰射 yaw × " + Format(targetMultiplier, 4) + "×"
                : "目标腰射 yaw";

            bool consistent = targetSens > 0 && Math.Abs(delta) < 0.02;
            _cmMatchChip.Background = Brush(targetSens <= 0 ? "#1A2230" : (consistent ? "#142A25" : "#341F1A"));
            _cmMatchChip.BorderBrush = Brush(targetSens <= 0 ? "#2A3A50" : (consistent ? "#2B6A58" : "#77452F"));
            _cmMatchText.Text = targetSens <= 0 ? "无法计算" : (consistent ? "cm/360 一致" : "cm/360 不一致");
            _cmMatchText.Foreground = Brush(targetSens <= 0 ? "#7E8CA3" : (consistent ? "#72E0A6" : "#F2B45C"));

            _formulaYawText.Text = "源 yaw = " + Format(sourceYaw, 6) + " °/count   ·   目标 yaw = " + Format(targetYaw, 6) + " °/count";
            _formulaCmText.Text = sourceSens > 0 && sourceYaw > 0
                ? "源 cm/360° = 2.54 × 360 ÷ (" + Format(sourceSens, 4) + " × " + Format(sourceYaw, 6) + " × " + Format(sourceDpi, 0) + ") = " + Format(sourceCm, 3)
                : "源 cm/360°：请输入源灵敏度";
            _formulaConvertText.Text = "目标灵敏度 = 源灵敏度 × (源 yaw × 源 DPI) ÷ (目标 yaw × 目标 DPI)";
            _formulaSubstitutionText.Text = targetSens > 0
                ? Format(sourceSens, 4) + " × (" + Format(sourceYaw, 6) + " × " + Format(sourceDpi, 0) + ") ÷ (" +
                  Format(targetYaw, 6) + " × " + Format(targetDpi, 0) + ") = " + Format(targetSens, 8)
                : "填入源灵敏度、两边 DPI 后在此显示逐项代入。";
            _formulaCheckText.Text = targetSens > 0
                ? "核对：源 cm/360° " + Format(sourceCm, 3) + " ，目标 cm/360° " + Format(targetCm, 3) + " ，差值 " + Format(delta, 3) + " cm。"
                : "核对：两边 cm/360° 相等时，换算正确。";
            _precisionHintText.Text = "显示精度 " + precision + " 位；复制按钮复制完整数值。数据库里的 yaw 是灵敏度 1.00 下的 °/count。";
        }

        private int ReadPrecision()
        {
            int precision;
            if (_precisionBox != null && int.TryParse(_precisionBox.Text.Trim(), out precision))
                return Math.Max(0, Math.Min(6, precision));
            return Math.Max(0, Math.Min(6, _settings.ResultPrecision));
        }

        private void OnPrecisionChanged()
        {
            if (_initializing) return;
            int precision;
            if (int.TryParse(_precisionBox.Text.Trim(), out precision))
            {
                precision = Math.Max(0, Math.Min(6, precision));
                _settings.ResultPrecision = precision;
                UpdateConversion();
                ScheduleSave();
            }
        }

        private void OnConversionInputChanged()
        {
            if (_initializing) return;
            if (TryParseDouble(_sourceHipBox.Text, out _)) _settings.SourceHipSens = ReadDouble(_sourceHipBox, _settings.SourceHipSens);
            if (TryParseDouble(_sourceAdsBox.Text, out _)) _settings.SourceAdsSens = ReadDouble(_sourceAdsBox, _settings.SourceAdsSens);
            if (TryParseDouble(_sourceDpiBox.Text, out _)) _settings.SourceDpi = ReadDouble(_sourceDpiBox, _settings.SourceDpi);
            if (TryParseDouble(_targetDpiBox.Text, out _)) _settings.TargetDpi = ReadDouble(_targetDpiBox, _settings.TargetDpi);
            if (TryParseDouble(_sourceAdsMultBox.Text, out _)) _settings.SourceAdsMultiplier = ReadDouble(_sourceAdsMultBox, _settings.SourceAdsMultiplier);
            if (TryParseDouble(_targetAdsMultBox.Text, out _)) _settings.TargetAdsMultiplier = ReadDouble(_targetAdsMultBox, _settings.TargetAdsMultiplier);
            UpdateConversion();
            ScheduleSave();
        }

        private void OnAdsModeChanged()
        {
            if (_initializing) return;
            _settings.AdsMode = _adsModeCheck.IsChecked == true;
            UpdateConversion();
            ScheduleSave();
        }

        private void OnSwapClicked(object sender, RoutedEventArgs e)
        {
            var source = SelectedPreset(_sourceCombo);
            var target = SelectedPreset(_targetCombo);
            if (source == null || target == null) return;
            string sourceId = source.Id;
            string targetId = target.Id;
            double sourceDpi = ReadDouble(_sourceDpiBox, 800);
            double targetDpi = ReadDouble(_targetDpiBox, 800);
            SelectGame(_sourceCombo, targetId);
            SelectGame(_targetCombo, sourceId);
            _suppress = true;
            _sourceDpiBox.Text = FormatSetting(targetDpi);
            _targetDpiBox.Text = FormatSetting(sourceDpi);
            _sourceAdsMultBox.Text = FormatSetting(target.AdsMultiplier > 0 ? target.AdsMultiplier : 1.0);
            _targetAdsMultBox.Text = FormatSetting(source.AdsMultiplier > 0 ? source.AdsMultiplier : 1.0);
            _suppress = false;
            _settings.SourceGameId = targetId;
            _settings.TargetGameId = sourceId;
            UpdateGameInfo();
            UpdateConversion();
            ScheduleSave();
            ShowToast("已交换源/目标游戏与两边 DPI；源灵敏度保持不变。");
        }

        private void OnCopyResultClicked(object sender, RoutedEventArgs e)
        {
            var target = SelectedPreset(_targetCombo);
            if (target == null) return;
            string text = "YawLab · " + (target.DisplayName) + " · " +
                (_adsModeCheck.IsChecked == true ? "ADS" : "腰射") +
                " 灵敏度 " + _targetSensBig.Text + "\n" +
                _formulaSubstitutionText.Text;
            try
            {
                Clipboard.SetText(text);
                ShowToast("结果已复制到剪贴板。");
            }
            catch (Exception ex)
            {
                ShowToast("复制失败：" + ex.Message);
            }
        }

        private void RebuildGamesList()
        {
            _gameRows.Clear();
            string filter = (_gameSearchBox != null ? _gameSearchBox.Text : null) ?? "";
            filter = filter.Trim();

            if (_gameSearchPlaceholder != null)
                _gameSearchPlaceholder.Visibility = filter.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

            foreach (var preset in _catalog.All)
            {
                if (filter.Length == 0 || MatchesGame(preset, filter))
                    _gameRows.Add(new GameRow(preset));
            }

            if (_gameCountText != null)
            {
                _gameCountText.Text = filter.Length == 0
                    ? _catalog.All.Count + " 款 · 自定义 " + _catalog.Custom.Count
                    : _gameRows.Count + " / " + _catalog.All.Count + " 款";
            }
        }

        private static bool MatchesGame(GamePreset preset, string filter)
        {
            if (preset == null) return false;
            if ((preset.Name ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if ((preset.NameZh ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if ((preset.Id ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (preset.Aliases != null)
            {
                foreach (string alias in preset.Aliases)
                {
                    if (!string.IsNullOrWhiteSpace(alias) &&
                        alias.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
            }
            return false;
        }

        private void OnGameSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var row = _gamesList.SelectedItem as GameRow;
            if (row == null)
            {
                _gameSelectionText.Text = "选择一款游戏，可一键设为源或目标。";
                _useSourceButton.IsEnabled = false;
                _useTargetButton.IsEnabled = false;
                _deletePresetButton.IsEnabled = false;
                return;
            }
            _useSourceButton.IsEnabled = true;
            _useTargetButton.IsEnabled = true;
            _deletePresetButton.IsEnabled = row.Preset.IsCustom && !_busy;
            _gameSelectionText.Text = "选中：" + row.Name + "  ·  腰射 " + row.HipYaw + "  ·  ADS " +
                row.AdsYaw + "  ·  " + row.SourceLabel;
        }

        private void UseSelectedAsSource()
        {
            var row = _gamesList.SelectedItem as GameRow;
            if (row == null) return;
            SelectGame(_sourceCombo, row.Preset.Id);
            _settings.SourceGameId = row.Preset.Id;
            _sourceAdsMultBox.Text = FormatSetting(row.Preset.AdsMultiplier > 0 ? row.Preset.AdsMultiplier : 1.0);
            UpdateGameInfo();
            UpdateConversion();
            ShowToast("源游戏已设为 " + row.Preset.DisplayName);
        }

        private void UseSelectedAsTarget()
        {
            var row = _gamesList.SelectedItem as GameRow;
            if (row == null) return;
            SelectGame(_targetCombo, row.Preset.Id);
            _settings.TargetGameId = row.Preset.Id;
            _targetAdsMultBox.Text = FormatSetting(row.Preset.AdsMultiplier > 0 ? row.Preset.AdsMultiplier : 1.0);
            UpdateGameInfo();
            UpdateConversion();
            ShowToast("目标游戏已设为 " + row.Preset.DisplayName);
        }

        private void OnDeletePresetClicked(object sender, RoutedEventArgs e)
        {
            var row = _gamesList.SelectedItem as GameRow;
            if (row == null || !row.Preset.IsCustom) return;
            _pendingDelete = row.Preset;
            ShowConfirm(OverlayMode.ConfirmDeletePreset, "删除自定义预设？",
                "将从数据库删除「" + row.Preset.DisplayName + "」。内置游戏与测量样本不受影响。",
                "删除预设", "取消");
        }

        // ------------------------------------------------------------------ preset save

        private void OnSavePresetClicked(object sender, RoutedEventArgs e)
        {
            double yaw = CurrentYaw();
            if (yaw <= 0)
            {
                ShowToast("还没有可保存的 yaw：先测一轮或记录一个样本。");
                return;
            }
            _overlayMode = OverlayMode.SavePreset;
            _overlayTitle.Text = "保存为自定义游戏预设";
            _overlayMessage.Text = "把实测 yaw 写入本地数据库，之后在「换算」页的两个下拉框里都能直接选用。";
            _overlayFieldsPanel.Visibility = Visibility.Visible;
            _presetNameBox.Text = string.IsNullOrWhiteSpace(_settings.LastPresetName)
                ? "我的游戏 " + DateTime.Now.ToString("MMdd")
                : _settings.LastPresetName;
            _presetYawBox.Text = Format(yaw, 6);
            _presetAdsBox.Text = "1.000";
            _presetNoteBox.Text = "本机实测：count " + _state.CountsPerTurn.ToString("N0", CultureInfo.InvariantCulture) +
                " · DPI " + Format(ReadDouble(_dpiBox, _settings.Dpi), 0) +
                " · 测量灵敏度 " + Format(ReadDouble(_measureSensBox, _settings.MeasureSensitivity), 4);
            _presetMeasuredText.Text = "当前 count " + _state.CountsPerTurn.ToString("N0", CultureInfo.InvariantCulture) +
                " · 样本 " + _samples.Count + " 个 · 平均 yaw " + Format(CurrentYaw(), 6) + " °/count";
            _overlayErrorText.Visibility = Visibility.Collapsed;
            _overlayPrimaryButton.Content = "保存预设";
            _overlayPrimaryButton.Background = Brush("#66E3C4");
            _overlayPrimaryButton.Foreground = Brush("#07140F");
            _overlaySecondaryButton.Content = "取消";
            _overlay.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(new Action(() => { _presetNameBox.Focus(); _presetNameBox.SelectAll(); }));
        }

        private double CurrentYaw()
        {
            if (_state.CountsPerTurn > 0)
            {
                double sens = ReadDouble(_measureSensBox, _settings.MeasureSensitivity);
                if (sens <= 0) sens = 1.0;
                return 360.0 / (_state.CountsPerTurn * sens);
            }
            var stats = SensitivityMath.ComputeStatistics(_samples);
            return stats.MeanYaw;
        }

        private void ShowConfirm(OverlayMode mode, string title, string message, string primaryText, string secondaryText)
        {
            _overlayMode = mode;
            _overlayTitle.Text = title;
            _overlayMessage.Text = message;
            _overlayFieldsPanel.Visibility = Visibility.Collapsed;
            _overlayErrorText.Visibility = Visibility.Collapsed;
            _overlayPrimaryButton.Content = primaryText;
            _overlayPrimaryButton.Background = Brush("#FF7F8E");
            _overlayPrimaryButton.Foreground = Brush("#1A070B");
            _overlaySecondaryButton.Content = secondaryText;
            _overlay.Visibility = Visibility.Visible;
        }

        private void HideOverlay()
        {
            _overlay.Visibility = Visibility.Collapsed;
            _overlayMode = OverlayMode.None;
            _pendingDelete = null;
        }

        private void OnOverlayPrimaryClicked(object sender, RoutedEventArgs e)
        {
            if (_overlayMode == OverlayMode.SavePreset)
            {
                SavePresetFromOverlay();
                return;
            }
            if (_overlayMode == OverlayMode.ConfirmClearSamples)
            {
                _samples.Clear();
                RebuildSamples();
                SaveSamples();
                UpdateStats();
                _round = 1;
                HideOverlay();
                ShowToast("样本已清空。");
                return;
            }
            if (_overlayMode == OverlayMode.ConfirmDeletePreset)
            {
                if (_pendingDelete == null) return;
                string name = _pendingDelete.DisplayName;
                _catalog.RemoveCustom(_pendingDelete.Id);
                _store.SaveCustom(_catalog);
                _pendingDelete = null;
                HideOverlay();
                RebuildGameChoices();
                ShowToast("已删除自定义预设：" + name);
            }
        }

        private void SavePresetFromOverlay()
        {
            string name = (_presetNameBox.Text ?? string.Empty).Trim();
            double yaw;
            double ads;
            if (string.IsNullOrWhiteSpace(name))
            {
                ShowOverlayError("请填写游戏名称。");
                return;
            }
            if (name.Length > 40)
            {
                ShowOverlayError("名称最多 40 个字符。");
                return;
            }
            if (!TryParseDouble(_presetYawBox.Text, out yaw) || yaw <= 0 || yaw > 10)
            {
                ShowOverlayError("yaw 必须在 0 到 10 之间（°/count）。");
                return;
            }
            if (!TryParseDouble(_presetAdsBox.Text, out ads) || ads <= 0 || ads > 100)
            {
                ShowOverlayError("ADS 倍率必须大于 0（通常填 1.0）。");
                return;
            }
            if (_catalog.IsNameTaken(name, null))
            {
                ShowOverlayError("数据库里已有同名游戏，请换一个名称。");
                return;
            }

            try
            {
                long? counts = _state.CountsPerTurn > 0 ? (long?)_state.CountsPerTurn : null;
                var preset = _catalog.AddCustom(name, yaw, ads, _presetNoteBox.Text, DateTime.Now, counts);
                _store.SaveCustom(_catalog);
                _settings.LastPresetName = name;
                HideOverlay();
                RebuildGameChoices();
                SelectGame(_sourceCombo, preset.Id);
                _settings.SourceGameId = preset.Id;
                UpdateGameInfo();
                UpdateConversion();
                ScheduleSave();
                ShowToast("已保存：「" + name + "」；上方源游戏已切换为它。");
            }
            catch (Exception ex)
            {
                _store.AppendError("SaveCustomPreset", ex);
                ShowOverlayError("保存失败：" + ex.Message);
            }
        }

        private void ShowOverlayError(string message)
        {
            _overlayErrorText.Text = message;
            _overlayErrorText.Visibility = Visibility.Visible;
        }

        // ------------------------------------------------------------------ helper / persistence

        private void UpdateAccelerationChip()
        {
            bool enabled;
            try { enabled = SystemChecks.IsMouseAccelerationEnabled(); }
            catch { enabled = false; }
            _accelText.Text = enabled ? "鼠标加速：开 · 建议关闭" : "鼠标加速：已关闭";
            _accelChip.Background = Brush(enabled ? "#332619" : "#15271F");
            _accelChip.BorderBrush = Brush(enabled ? "#73512C" : "#24443A");
            _accelDot.Fill = Brush(enabled ? "#F2B45C" : "#72E0A6");
        }

        private void CaptureSettings()
        {
            if (_settings == null) return;
            _settings.Dpi = ReadDouble(_dpiBox, _settings.Dpi);
            _settings.MeasureSensitivity = ReadDouble(_measureSensBox, _settings.MeasureSensitivity);
            _settings.CountsPerTurn = _state == null ? 0 : _state.CountsPerTurn;
            _settings.Step = _state == null ? _settings.Step : _state.Step;
            _settings.AutoStep = _state == null ? _settings.AutoStep : _state.AutoStep;
            _settings.DirectionRight = _dirRight != null
                ? _dirRight.IsChecked == true
                : _settings.DirectionRight;
            _settings.VerifyTurns = Math.Max(2, Math.Min(20, ReadInt(_verifyTurnsBox, _settings.VerifyTurns)));
            _settings.ResultPrecision = ReadPrecision();
            _settings.AdsMode = _adsModeCheck.IsChecked == true;
            _settings.HudEnabled = _hudEnabled;
            _settings.SourceHipSens = ReadDouble(_sourceHipBox, _settings.SourceHipSens);
            _settings.SourceAdsSens = ReadDouble(_sourceAdsBox, _settings.SourceAdsSens);
            _settings.SourceDpi = ReadDouble(_sourceDpiBox, _settings.SourceDpi);
            _settings.TargetDpi = ReadDouble(_targetDpiBox, _settings.TargetDpi);
            _settings.SourceAdsMultiplier = ReadDouble(_sourceAdsMultBox, _settings.SourceAdsMultiplier);
            _settings.TargetAdsMultiplier = ReadDouble(_targetAdsMultBox, _settings.TargetAdsMultiplier);
            var source = SelectedPreset(_sourceCombo);
            var target = SelectedPreset(_targetCombo);
            if (source != null) _settings.SourceGameId = source.Id;
            if (target != null) _settings.TargetGameId = target.Id;
        }

        private void SaveSettings()
        {
            try
            {
                CaptureSettings();
                _store.SaveSettings(_settings);
            }
            catch (Exception ex)
            {
                _store.AppendError("SaveSettings", ex);
            }
        }

        private void ScheduleSave()
        {
            if (_initializing || _closing || _saveTimer == null) return;
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void SaveSamples()
        {
            try { _store.SaveSamples(_samples); }
            catch (Exception ex)
            {
                _store.AppendError("SaveSamples", ex);
                ShowToast("样本保存失败：" + ex.Message);
            }
        }

        private void ShowToast(string message)
        {
            if (_toast == null) return;
            _toastText.Text = message;
            _toast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private static double ReadDouble(TextBox box, double fallback)
        {
            if (box == null) return fallback;
            double value;
            return TryParseDouble(box.Text, out value) ? value : fallback;
        }

        private static int ReadInt(TextBox box, int fallback)
        {
            if (box == null) return fallback;
            int value;
            return int.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                ? value : fallback;
        }

        private static bool TryParseDouble(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string cleaned = text.Trim().Replace(",", string.Empty).Replace("，", string.Empty);
            return double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || double.TryParse(cleaned, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
        }

        private static string Format(double value, int digits)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "—";
            digits = Math.Max(0, Math.Min(8, digits));
            return value.ToString("F" + digits, CultureInfo.InvariantCulture);
        }

        private static string FormatSetting(double value)
        {
            return value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        private static Brush Brush(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
