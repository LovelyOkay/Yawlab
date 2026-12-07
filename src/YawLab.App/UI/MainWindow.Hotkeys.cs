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
    }
}
