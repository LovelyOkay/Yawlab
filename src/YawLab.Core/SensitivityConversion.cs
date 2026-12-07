using System;

namespace YawLab.Core
{
    /// <summary>Inputs of the convert page, already parsed from the text boxes.</summary>
    public sealed class ConversionInput
    {
        public GamePreset Source { get; set; }
        public GamePreset Target { get; set; }
        public bool Ads { get; set; }
        public double SourceSensitivity { get; set; }
        public double SourceDpi { get; set; }
        public double TargetDpi { get; set; }
        public double SourceAdsMultiplier { get; set; }
        public double TargetAdsMultiplier { get; set; }
    }

    /// <summary>Everything the convert page shows, computed in one place so it can be unit tested.</summary>
    public sealed class ConversionResult
    {
        /// <summary>cm/360 values closer than this are reported as matching.</summary>
        public const double MatchToleranceCm = 0.02;

        public bool Ads { get; set; }
        public double SourceSensitivity { get; set; }
        public double SourceDpi { get; set; }
        public double TargetDpi { get; set; }
        public double SourceAdsMultiplier { get; set; }
        public double TargetAdsMultiplier { get; set; }
        public double SourceYaw { get; set; }
        public double TargetYaw { get; set; }
        public double TargetSensitivity { get; set; }
        public double SourceCm360 { get; set; }
        public double TargetCm360 { get; set; }

        public bool IsValid { get { return TargetSensitivity > 0; } }
        public double DeltaCm { get { return TargetCm360 - SourceCm360; } }
        public bool CmMatches { get { return IsValid && Math.Abs(DeltaCm) < MatchToleranceCm; } }
    }

    public static class SensitivityConversion
    {
        /// <summary>
        /// Same rules as v1.x: non-positive DPI falls back to 800, non-positive ADS multipliers to 1,
        /// and in ADS mode each side's yaw is hip yaw × that side's multiplier.
        /// </summary>
        public static ConversionResult Compute(ConversionInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (input.Source == null || input.Target == null) return null;

            var result = new ConversionResult
            {
                Ads = input.Ads,
                SourceSensitivity = input.SourceSensitivity,
                SourceDpi = input.SourceDpi > 0 ? input.SourceDpi : 800,
                TargetDpi = input.TargetDpi > 0 ? input.TargetDpi : 800,
                SourceAdsMultiplier = input.SourceAdsMultiplier > 0 ? input.SourceAdsMultiplier : 1.0,
                TargetAdsMultiplier = input.TargetAdsMultiplier > 0 ? input.TargetAdsMultiplier : 1.0
            };
            result.SourceYaw = input.Ads ? input.Source.HipYaw * result.SourceAdsMultiplier : input.Source.HipYaw;
            result.TargetYaw = input.Ads ? input.Target.HipYaw * result.TargetAdsMultiplier : input.Target.HipYaw;

            if (result.SourceSensitivity > 0 && result.SourceYaw > 0 && result.TargetYaw > 0)
            {
                result.TargetSensitivity = SensitivityMath.ConvertSensitivity(
                    result.SourceSensitivity, result.SourceYaw, result.SourceDpi, result.TargetYaw, result.TargetDpi);
                result.SourceCm360 = SensitivityMath.Cm360(result.SourceYaw, result.SourceSensitivity, result.SourceDpi);
                if (result.TargetSensitivity > 0)
                    result.TargetCm360 = SensitivityMath.Cm360(result.TargetYaw, result.TargetSensitivity, result.TargetDpi);
            }
            return result;
        }
    }
}
