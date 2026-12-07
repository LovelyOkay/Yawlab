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
            _overlayPrimaryButton.Background = Brush("#5E6AD2");
            _overlayPrimaryButton.Foreground = Brush("#FFFFFF");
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
            _overlayPrimaryButton.Background = Brush("#F5A3A3");
            _overlayPrimaryButton.Foreground = Brush("#FFFFFF");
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
    }
}
