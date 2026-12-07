using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using YawLab.Core;

namespace YawLab.UI
{
    /// <summary>Lightweight immutable rows for the WPF bindings.</summary>
    public sealed class GameChoice
    {
        public GameChoice(GamePreset preset)
        {
            Preset = preset;
        }

        public GamePreset Preset { get; private set; }

        public string Display
        {
            get { return Preset == null ? string.Empty : Preset.DisplayName; }
        }

        public override string ToString()
        {
            return Display;
        }
    }

    public sealed class SampleRow
    {
        public SampleRow(MeasurementSample sample)
        {
            Sample = sample;
            TimeText = sample.Timestamp.ToString("MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            CountsText = sample.Counts.ToString("N0", CultureInfo.InvariantCulture);
            YawText = sample.Yaw.ToString("0.000000", CultureInfo.InvariantCulture);
            CmText = sample.Cm360.ToString("0.00", CultureInfo.InvariantCulture) + " cm";
        }

        public MeasurementSample Sample { get; private set; }
        public string TimeText { get; private set; }
        public string CountsText { get; private set; }
        public string YawText { get; private set; }
        public string CmText { get; private set; }
    }

    public sealed class GameRow
    {
        public GameRow(GamePreset preset)
        {
            Preset = preset;
            ShortName = preset.ShortName;
            Name = preset.DisplayName;
            HipYaw = preset.HipYaw.ToString("0.######", CultureInfo.InvariantCulture);
            AdsYaw = preset.EffectiveAdsYaw.ToString("0.######", CultureInfo.InvariantCulture);
            SourceLabel = preset.SourceLabel;
            SourceBrush = ToneBrush(preset.SourceTone);
            CustomBadgeVisibility = preset.IsCustom ? Visibility.Visible : Visibility.Collapsed;
            Note = BuildNote(preset);
        }

        public GamePreset Preset { get; private set; }
        public string ShortName { get; private set; }
        public string Name { get; private set; }
        public string HipYaw { get; private set; }
        public string AdsYaw { get; private set; }
        public string SourceLabel { get; private set; }
        public Brush SourceBrush { get; private set; }
        public Visibility CustomBadgeVisibility { get; private set; }
        public string Note { get; private set; }

        private static string BuildNote(GamePreset preset)
        {
            string note = preset.SourceNote;
            if (string.IsNullOrWhiteSpace(note)) note = preset.AdsNote;
            if (string.IsNullOrWhiteSpace(note)) note = "未提供额外说明";
            if (preset.IsCustom && !string.IsNullOrWhiteSpace(preset.MeasuredText))
                note = preset.MeasuredText + " · " + note;
            return note;
        }

        private static Brush ToneBrush(string tone)
        {
            switch ((tone ?? string.Empty).ToLowerInvariant())
            {
                case "good": return Frozen("#6FD3B2");
                case "info": return Frozen("#66B5F0");
                case "warn": return Frozen("#E8C37A");
                case "accent": return Frozen("#9F8CFF");
                default: return Frozen("#7E8CA3");
            }
        }

        private static Brush Frozen(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
