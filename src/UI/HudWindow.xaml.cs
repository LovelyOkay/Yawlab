using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using YawLab.Services;

namespace YawLab.UI
{
    /// <summary>
    /// Small, always-on-top readout for the game. It is deliberately click-through
    /// and non-activating so it never steals focus from the game or blocks clicks.
    /// </summary>
    public sealed class HudWindow : Window
    {
        private const string XamlResource = "YawLab.UI.HudWindow.xaml";

        private static readonly Brush Good = Brush("#72E0A6");
        private static readonly Brush Blue = Brush("#7FC7FF");
        private static readonly Brush Pink = Brush("#FF9FA9");
        private static readonly Brush Amber = Brush("#F2B45C");

        private Grid _root;
        private Border _stateBorder;
        private Ellipse _stateDot;
        private TextBlock _stateText;
        private TextBlock _countText;
        private TextBlock _yawText;
        private TextBlock _cmText;
        private TextBlock _hintText;
        private TextBlock _metaText;

        public HudWindow()
        {
            Title = "YawLab HUD";
            Width = 330;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Focusable = false;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            LoadXaml();
            Content = _root;

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
        }

        private void LoadXaml()
        {
            var assembly = typeof(HudWindow).Assembly;
            using (Stream stream = assembly.GetManifestResourceStream(XamlResource))
            {
                if (stream == null)
                    throw new InvalidOperationException("缺少嵌入资源：" + XamlResource);
                _root = (Grid)XamlReader.Load(stream);
            }

            _stateBorder = Find<Border>("HudStateBorder");
            _stateDot = Find<Ellipse>("HudStateDot");
            _stateText = Find<TextBlock>("HudStateText");
            _countText = Find<TextBlock>("HudCountText");
            _yawText = Find<TextBlock>("HudYawText");
            _cmText = Find<TextBlock>("HudCmText");
            _hintText = Find<TextBlock>("HudHintText");
            _metaText = Find<TextBlock>("HudMetaText");
        }

        private T Find<T>(string name) where T : class
        {
            var value = _root.FindName(name) as T;
            if (value == null) throw new InvalidOperationException("HUD 界面缺少控件：" + name);
            return value;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            exStyle |= NativeMethods.WS_EX_TOOLWINDOW |
                       NativeMethods.WS_EX_NOACTIVATE |
                       NativeMethods.WS_EX_TRANSPARENT;
            NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
            KeepTopmost();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            PositionTopRight();
            KeepTopmost();
        }

        public void ShowHud()
        {
            PositionTopRight();
            if (!IsVisible) Show();
            KeepTopmost();
        }

        public void HideHud()
        {
            if (IsVisible) Hide();
        }

        public void Update(long counts, double yaw, double cm, int step, bool right,
            int round, int samples, bool busy, bool recording)
        {
            if (_countText == null) return;

            long safeCounts = Math.Max(0, counts);
            _countText.Text = safeCounts > 0
                ? safeCounts.ToString("N0", CultureInfo.InvariantCulture)
                : "—";
            _yawText.Text = safeCounts > 0 ? Format(yaw, 6) : "—";
            _cmText.Text = safeCounts > 0 ? Format(cm, 2) : "—";

            if (recording)
            {
                SetState("录制中", Pink, "#341C22", "#7A3040");
                _hintText.Text = "录制中：慢慢转一圈，回正后按 F4 停止并回填。";
            }
            else if (busy)
            {
                SetState("正在发送", Blue, "#16283C", "#2B4D70");
                _hintText.Text = "正在发送横向 count，别动鼠标，只盯准星。";
            }
            else if (safeCounts <= 0)
            {
                SetState("待初始 count", Amber, "#2C2517", "#66502A");
                _hintText.Text = "先按 F4 手动录一圈作估计，或直接按 F6 试转。";
            }
            else
            {
                SetState("调整中", Good, "#142A25", "#2F6B56");
                _hintText.Text = "没回正 F7 加量；转过头 F8 减量。回正后按“回正了”。";
            }

            _metaText.Text = "第 " + Math.Max(1, round) + " 轮 · 步长 " +
                Math.Max(1, step).ToString("N0", CultureInfo.InvariantCulture) +
                " · " + (right ? "向右" : "向左") + " · 样本 " + Math.Max(0, samples);
        }

        private void SetState(string label, Brush foreground, string background, string border)
        {
            _stateText.Text = label;
            _stateText.Foreground = foreground;
            _stateDot.Fill = foreground;
            _stateBorder.Background = Brush(background);
            _stateBorder.BorderBrush = Brush(border);
        }

        private void PositionTopRight()
        {
            Rect area = SystemParameters.WorkArea;
            double width = Width > 0 ? Width : 330;
            Left = Math.Max(area.Left + 8, area.Right - width - 16);
            Top = area.Top + 16;
        }

        private void KeepTopmost()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE |
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        private static string Format(double value, int decimals)
        {
            return value.ToString("0." + new string('0', Math.Max(0, decimals)), CultureInfo.InvariantCulture);
        }

        private static Brush Brush(string hex)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
