using System;
using System.Globalization;

namespace YawLab.Core
{
    /// <summary>Parsing and formatting of the numbers typed into and shown by the UI.</summary>
    public static class NumberText
    {
        /// <summary>
        /// Accepts invariant numbers ("0.4"), thousands separators ("5,143", "5，143") and,
        /// as a fallback, the current culture's format.
        /// </summary>
        public static bool TryParse(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string cleaned = text.Trim().Replace(",", string.Empty).Replace("，", string.Empty);
            return double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || double.TryParse(cleaned, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
        }

        /// <summary>Fixed decimals (0–8); NaN and infinity show as an em dash.</summary>
        public static string Format(double value, int digits)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "—";
            digits = Math.Max(0, Math.Min(8, digits));
            return value.ToString("F" + digits, CultureInfo.InvariantCulture);
        }

        /// <summary>Compact form used to put a saved setting back into a text box.</summary>
        public static string FormatSetting(double value)
        {
            return value.ToString("0.####", CultureInfo.InvariantCulture);
        }
    }
}
