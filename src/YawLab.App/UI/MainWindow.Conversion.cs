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
            var conversion = SensitivityConversion.Compute(new ConversionInput
            {
                Source = source,
                Target = target,
                Ads = ads,
                SourceSensitivity = sourceSens,
                SourceDpi = ReadDouble(_sourceDpiBox, 800),
                TargetDpi = ReadDouble(_targetDpiBox, 800),
                SourceAdsMultiplier = ReadDouble(_sourceAdsMultBox, 1.0),
                TargetAdsMultiplier = ReadDouble(_targetAdsMultBox, 1.0)
            });
            double sourceDpi = conversion.SourceDpi;
            double targetDpi = conversion.TargetDpi;
            double sourceMultiplier = conversion.SourceAdsMultiplier;
            double targetMultiplier = conversion.TargetAdsMultiplier;
            double sourceYaw = conversion.SourceYaw;
            double targetYaw = conversion.TargetYaw;
            double targetSens = conversion.TargetSensitivity;
            double sourceCm = conversion.SourceCm360;
            double targetCm = conversion.TargetCm360;
            double delta = conversion.DeltaCm;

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

            bool consistent = conversion.CmMatches;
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
            foreach (var preset in _catalog.All) _gameRows.Add(new GameRow(preset));
            if (_gameCountText != null)
                _gameCountText.Text = _catalog.All.Count + " 款 · 自定义 " + _catalog.Custom.Count;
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
    }
}
