using System;

namespace YawLab.Core
{
    /// <summary>How consistent the recorded samples are, judged from the standard deviation of their counts.</summary>
    public enum SampleStability
    {
        /// <summary>Fewer than two samples: no spread can be computed yet.</summary>
        NotEnoughSamples,
        Stable,
        Fair,
        Unstable
    }

    /// <summary>Formulas of the calibration page, kept here so they can be unit tested.</summary>
    public static class Calibration
    {
        public const double StableSigma = 2.0;
        public const double FairSigma = 10.0;
        public const int DefaultStep = 50;

        /// <summary>yaw = 360 ÷ (count × measurement sensitivity). Non-positive sensitivity counts as 1.</summary>
        public static double Yaw(long counts, double measureSensitivity)
        {
            if (counts <= 0) return 0;
            if (measureSensitivity <= 0) measureSensitivity = 1.0;
            return 360.0 / (counts * measureSensitivity);
        }

        /// <summary>cm/360 = 2.54 × count ÷ DPI. Non-positive DPI counts as 800.</summary>
        public static double Cm360(long counts, double dpi)
        {
            if (counts <= 0) return 0;
            if (dpi <= 0) dpi = 800;
            return SensitivityMath.CmPerInch * counts / dpi;
        }

        /// <summary>
        /// First guess for counts per 360° from a known yaw: 360 ÷ (yaw × sensitivity), rounded.
        /// Returns 0 when the yaw is unknown so the caller can fall back to its own default.
        /// </summary>
        public static long EstimateCounts(double hipYaw, double measureSensitivity)
        {
            if (hipYaw <= 0) return 0;
            if (measureSensitivity <= 0) measureSensitivity = 1.0;
            double counts = 360.0 / (hipYaw * measureSensitivity);
            if (double.IsNaN(counts) || double.IsInfinity(counts)) return 0;
            return MeasurementState.ClampCounts((long)Math.Round(counts, MidpointRounding.AwayFromZero));
        }

        public static SampleStability Classify(SampleStatistics stats)
        {
            if (stats == null || stats.Count < 2) return SampleStability.NotEnoughSamples;
            if (stats.StdDevCounts < StableSigma) return SampleStability.Stable;
            if (stats.StdDevCounts <= FairSigma) return SampleStability.Fair;
            return SampleStability.Unstable;
        }

        /// <summary>
        /// Sensitivity in another game that gives the same cm/360 at the same DPI:
        /// sourceSens × sourceYaw ÷ targetYaw.
        /// </summary>
        public static double EquivalentSensitivity(double sourceSensitivity, double sourceYaw, double targetYaw)
        {
            return SensitivityMath.ConvertSensitivity(sourceSensitivity, sourceYaw, 1, targetYaw, 1);
        }
    }
}
