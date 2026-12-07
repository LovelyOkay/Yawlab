using System;
using System.Collections.Generic;
using System.Linq;

namespace YawLab.Core
{
    /// <summary>
    /// The conversion model is deliberately simple and fully visible in the UI:
    /// yaw = 360 / countsPer360
    /// cm/360 = 2.54 * 360 / (sensitivity * yaw * dpi)
    /// targetSens = sourceSens * (sourceYaw * sourceDpi) / (targetYaw * targetDpi)
    /// </summary>
    public static class SensitivityMath
    {
        public const double CmPerInch = 2.54;

        public static double YawFromCounts(long counts)
        {
            if (counts <= 0) return 0;
            return 360.0 / counts;
        }

        public static double CountsFromYaw(double yaw)
        {
            if (yaw <= 0) return 0;
            return 360.0 / yaw;
        }

        public static double Cm360(double yaw, double sensitivity, double dpi)
        {
            double denominator = yaw * sensitivity * dpi;
            if (denominator <= 0) return 0;
            return CmPerInch * 360.0 / denominator;
        }

        public static double Edpi(double sensitivity, double dpi)
        {
            return sensitivity * dpi;
        }

        public static double EffectiveYaw(GamePreset preset, bool ads)
        {
            if (preset == null) return 0;
            return ads ? preset.EffectiveAdsYaw : preset.HipYaw;
        }

        public static double ConvertSensitivity(
            double sourceSensitivity,
            double sourceYaw,
            double sourceDpi,
            double targetYaw,
            double targetDpi)
        {
            if (sourceSensitivity <= 0 || sourceYaw <= 0 || sourceDpi <= 0 || targetYaw <= 0 || targetDpi <= 0)
                return 0;
            return sourceSensitivity * (sourceYaw * sourceDpi) / (targetYaw * targetDpi);
        }

        public static double RoundTo(double value, int decimals)
        {
            if (decimals < 0) decimals = 0;
            if (decimals > 10) decimals = 10;
            return Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        }

        public static double CmDifference(double a, double b)
        {
            return a - b;
        }

        public static SampleStatistics ComputeStatistics(IReadOnlyList<MeasurementSample> samples)
        {
            var stats = new SampleStatistics();
            if (samples == null || samples.Count == 0) return stats;
            stats.Count = samples.Count;
            stats.MeanCounts = samples.Average(s => (double)s.Counts);
            stats.MeanYaw = samples.Average(s => s.Yaw);
            stats.MeanCm360 = samples.Average(s => s.Cm360);
            stats.MedianCounts = Median(samples.Select(s => (double)s.Counts).ToList());
            stats.MedianYaw = Median(samples.Select(s => s.Yaw).ToList());
            if (samples.Count > 1)
            {
                double mean = stats.MeanCounts;
                double sum = samples.Sum(s => (s.Counts - mean) * (s.Counts - mean));
                stats.StdDevCounts = Math.Sqrt(sum / (samples.Count - 1));
            }
            stats.MinCounts = samples.Min(s => s.Counts);
            stats.MaxCounts = samples.Max(s => s.Counts);
            return stats;
        }

        private static double Median(List<double> values)
        {
            if (values == null || values.Count == 0) return 0;
            values.Sort();
            int middle = values.Count / 2;
            if (values.Count % 2 == 1) return values[middle];
            return (values[middle - 1] + values[middle]) / 2.0;
        }

        public static string Format(double value, int decimals)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "—";
            return value.ToString("F" + Math.Max(0, Math.Min(10, decimals)),
                System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string FormatAdaptive(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "—";
            if (value == 0) return "0";
            if (value >= 100) return value.ToString("N2", System.Globalization.CultureInfo.InvariantCulture);
            if (value >= 10) return value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            return value.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    public sealed class SampleStatistics
    {
        public int Count { get; set; }
        public double MeanCounts { get; set; }
        public double MeanYaw { get; set; }
        public double MeanCm360 { get; set; }
        public double MedianCounts { get; set; }
        public double MedianYaw { get; set; }
        public double StdDevCounts { get; set; }
        public long MinCounts { get; set; }
        public long MaxCounts { get; set; }
    }
}
