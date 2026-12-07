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
    public sealed partial class MainWindow
    {
        // ------------------------------------------------------------------ helper / persistence

        private void UpdateAccelerationChip()
        {
            bool enabled;
            try { enabled = SystemChecks.IsMouseAccelerationEnabled(); }
            catch { enabled = false; }
            _accelText.Text = enabled ? "鼠标加速：开 · 建议关闭" : "鼠标加速：已关闭";
            _accelChip.Background = Brush(enabled ? "#23252A" : "#1A1B1E");
            _accelChip.BorderBrush = Brush(enabled ? "#3E4148" : "#2E3036");
            _accelDot.Fill = Brush(enabled ? "#F2C94C" : "#4CB782");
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
            return NumberText.TryParse(text, out value);
        }

        private static string Format(double value, int digits)
        {
            return NumberText.Format(value, digits);
        }

        private static string FormatSetting(double value)
        {
            return NumberText.FormatSetting(value);
        }

        private static Brush Brush(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
