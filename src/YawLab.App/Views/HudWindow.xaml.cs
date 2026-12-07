using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using YawLab.Core;
using YawLab.Localization;
using YawLab.Services;

namespace YawLab.Views
{
    public enum HudState
    {
        NoCount,
        Waiting,
        Sending,
        Recording,
        Converged
    }

    /// <summary>
    /// Small always-on-top readout for the game. It is click-through and never takes focus,
    /// which is why it is the one window that does not use the Fluent controls.
    /// </summary>
    public partial class HudWindow : Window
    {
        private static readonly Brush Caution = Frozen("#FCE100");
        private static readonly Brush Accent = Frozen("#60CDFF");
        private static readonly Brush Success = Frozen("#6CCB5F");
        private static readonly Brush Critical = Frozen("#FF99A4");
        private int _corner = 1;

        public HudWindow()
        {
            InitializeComponent();
            SourceInitialized += OnSourceInitialized;
            SizeChanged += delegate { Position(); };
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            exStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT;
            NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
            KeepTopmost();
        }

        public void ShowHud(int corner)
        {
            _corner = corner;
            if (!IsVisible) Show();
            Position();
            KeepTopmost();
        }

        public void HideHud()
        {
            if (IsVisible) Hide();
        }

        public void Update(HudState state, string game, long counts, int step, double yaw, double cm)
        {
            GameText.Text = game;
            CountText.Text = counts > 0 ? counts.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : "—";
            StepText.Text = L.F("Hud_Step", Math.Max(1, step));
            ValuesText.Text = counts > 0 ? "yaw " + NumberText.Format(yaw, 6) + "   cm/360 " + NumberText.Format(cm, 2) : string.Empty;
            switch (state)
            {
                case HudState.Recording:
                    Set(Critical, "Hud_Recording", "Hud_RecordingHint");
                    break;
                case HudState.Sending:
                    Set(Accent, "Hud_Sending", "Hud_SendingHint");
                    break;
                case HudState.NoCount:
                    Set(Caution, "Hud_NoCount", "Hud_NoCountHint");
                    break;
                case HudState.Converged:
                    Set(Success, "Hud_Converged", "Hud_ConvergedHint");
                    break;
                default:
                    Set(Caution, "Hud_Waiting", "Hud_WaitingHint");
                    break;
            }
        }

        private void Set(Brush brush, string titleKey, string hintKey)
        {
            StateDot.Fill = brush;
            StateText.Text = L.Get(titleKey);
            HintText.Text = L.Get(hintKey);
        }

        private void Position()
        {
            if (!IsVisible) return;
            Rect area = SystemParameters.WorkArea;
            double width = ActualWidth > 0 ? ActualWidth : Width;
            double height = ActualHeight > 0 ? ActualHeight : 180;
            const double margin = 16;
            bool right = _corner == 1 || _corner == 3;
            bool bottom = _corner == 2 || _corner == 3;
            Left = right ? Math.Max(area.Left, area.Right - width - margin) : area.Left + margin;
            Top = bottom ? Math.Max(area.Top, area.Bottom - height - margin) : area.Top + margin;
        }

        private void KeepTopmost()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        private static Brush Frozen(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
