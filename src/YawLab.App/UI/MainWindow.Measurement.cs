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
                double chunks = Math.Ceiling((double)counts / chunk);
                duration = (_settings.PreDelayMs + _settings.PostDelayMs + chunks * delay) / 1000.0 + 0.15;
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
                background = "#23252A";
                foreground = "#A6D1FF";
                label = "正在试转";
            }
            else if (_recording)
            {
                background = "#23252A";
                foreground = "#F5A3A3";
                label = "手动录制中";
            }
            else if (_state.CountsPerTurn <= 0)
            {
                background = "#1A1B1E";
                foreground = "#F2C94C";
                label = "待初始估计";
            }
            else
            {
                background = "#1A1B1E";
                foreground = "#4CB782";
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
                _manualCountsText.Foreground = Brush("#F5A3A3");
            }
            else if (_manual != null)
            {
                _recordStateText.Text = "录制完成：确认无误后回填为初始 count。";
                _manualCountsText.Text = _manual.Counts.ToString("N0", CultureInfo.InvariantCulture) +
                    " counts · " + _manual.Duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";
                _manualCountsText.Foreground = Brush("#4CB782");
            }
            else
            {
                _recordStateText.Text = "手动兜底：按 F4 开始，转一圈回正，再按 F4 停止。";
                _manualCountsText.Text = "Raw Input 未开始";
                _manualCountsText.Foreground = Brush("#62666D");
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

                await Task.Delay(Math.Max(0, _settings.PostDelayMs), token);
                _testProgress.Value = 100;
                _testProgressText.Text = "发送完成 · " + result.Counts.ToString("N0", CultureInfo.InvariantCulture) +
                    " counts · " + result.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s";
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
    }
}
