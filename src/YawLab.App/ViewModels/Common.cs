using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using YawLab.Core;
using YawLab.Localization;

namespace YawLab.ViewModels
{
    /// <summary>A game in a picker or list, named in the interface language.</summary>
    public sealed class GameItem
    {
        public GameItem(GamePreset preset)
        {
            Preset = preset;
        }

        public GamePreset Preset { get; private set; }
        public string Id { get { return Preset.Id; } }

        public string Name
        {
            get
            {
                string zh = Preset.NameZh;
                string en = Preset.Name;
                if (L.IsChinese) return string.IsNullOrWhiteSpace(zh) ? en : zh;
                return string.IsNullOrWhiteSpace(en) ? zh : en;
            }
        }

        public string SourceText { get { return SourceLabel(Preset); } }

        /// <summary>Source label with a symbol, so the source is not told apart by colour alone.</summary>
        public string SourceBadge { get { return SourceSymbol(Preset) + " " + SourceText; } }
        public string HipYawText { get { return Preset.HipYawText; } }
        public string AdsYawText { get { return Preset.AdsYawText; } }

        public string AddedText
        {
            get
            {
                if (!Preset.IsCustom) return L.Get("Library_BuiltIn");
                return Preset.MeasuredAt.HasValue
                    ? Preset.MeasuredAt.Value.ToString("d", CultureInfo.CurrentCulture)
                    : L.Get("Library_Custom");
            }
        }

        public string Summary
        {
            get { return SourceText + " · yaw " + HipYawText; }
        }

        /// <summary>Source remark from the yaw database (data, shown as written).</summary>
        public string NoteText { get { return Preset.SourceNote ?? string.Empty; } }

        /// <summary>Full description for pickers: source, yaw, engine, remarks and ADS note.</summary>
        public string Detail
        {
            get
            {
                string line = Summary;
                if (!string.IsNullOrWhiteSpace(Preset.Engine)) line += " · " + Preset.Engine;
                if (!string.IsNullOrWhiteSpace(Preset.SourceNote)) line += "\n" + Preset.SourceNote;
                if (!string.IsNullOrWhiteSpace(Preset.AdsNote)) line += "\nADS: " + Preset.AdsNote;
                return line;
            }
        }

        public static string SourceLabel(GamePreset preset)
        {
            switch ((preset.Source ?? string.Empty).ToLowerInvariant())
            {
                case "verified": return L.Get("Source_Verified");
                case "community": return L.Get("Source_Community");
                case "pending": return L.Get("Source_Pending");
                case "measured": return L.Get("Source_Measured");
                default: return L.Get("Source_Unknown");
            }
        }

        public static string SourceSymbol(GamePreset preset)
        {
            switch ((preset.Source ?? string.Empty).ToLowerInvariant())
            {
                case "verified": return "\u2713";   // ✓
                case "community": return "\u2248";  // ≈
                case "pending": return "?";
                case "measured": return "\u2605";   // ★
                default: return "\u2013";           // –
            }
        }

        public override string ToString()
        {
            return Name;
        }
    }

    public static class Num
    {
        public static string F(double value, int digits)
        {
            return NumberText.Format(value, digits);
        }

        public static string Counts(long value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        public static double Positive(double? value, double fallback)
        {
            return value.HasValue && value.Value > 0 && !double.IsNaN(value.Value) ? value.Value : fallback;
        }
    }

    public static class ThemeHelper
    {
        public const string System = "";
        public const string Light = "light";
        public const string Dark = "dark";

        public static bool FollowsSystem(string theme)
        {
            return string.IsNullOrEmpty(theme);
        }

        private static bool SystemIsLight()
        {
            switch (ApplicationThemeManager.GetSystemTheme())
            {
                case SystemTheme.Light:
                case SystemTheme.Flow:
                case SystemTheme.Sunrise:
                case SystemTheme.HCWhite:
                    return true;
                default:
                    return false;
            }
        }

        public static void Apply(string theme)
        {
            switch ((theme ?? string.Empty).ToLowerInvariant())
            {
                case Light:
                    ApplicationThemeManager.Apply(ApplicationTheme.Light, WindowBackdropType.Mica, true);
                    break;
                case Dark:
                    ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.Mica, true);
                    break;
                default:
                    ApplicationThemeManager.Apply(SystemIsLight() ? ApplicationTheme.Light : ApplicationTheme.Dark,
                        WindowBackdropType.Mica, true);
                    break;
            }
        }
    }

    public sealed class InverseBooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is bool b && b ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Visible when the bound step number equals the converter parameter.</summary>
    public sealed class StepToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            int step = value is int i ? i : 0;
            int wanted;
            int.TryParse(System.Convert.ToString(parameter, CultureInfo.InvariantCulture), out wanted);
            return step == wanted ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
