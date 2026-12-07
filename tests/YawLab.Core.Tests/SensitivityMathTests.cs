using System.Collections.Generic;
using Xunit;
using YawLab.Core;

namespace YawLab.Core.Tests
{
    public class SensitivityMathTests
    {
        [Fact(DisplayName = "yaw = 360 / count")]
        public void YawFromCounts() => Assert.Equal(360.0 / 5143, SensitivityMath.YawFromCounts(5143), 1e-12);

        [Fact(DisplayName = "count from yaw")]
        public void CountsFromYaw() => Assert.Equal(360.0 / 0.07, SensitivityMath.CountsFromYaw(0.07), 1e-9);

        [Fact(DisplayName = "invalid count returns zero")]
        public void InvalidCountReturnsZero() => Assert.Equal(0, SensitivityMath.YawFromCounts(0), 1e-12);

        [Fact(DisplayName = "cm/360 from counts")]
        public void Cm360FromCounts() => Assert.Equal(2.54 * 5143 / 800, SensitivityMath.Cm360(360.0 / 5143, 1.0, 800), 1e-9);

        [Fact(DisplayName = "cm/360 known value")]
        public void Cm360KnownValue() => Assert.Equal(40.8214285714, SensitivityMath.Cm360(0.07, 0.4, 800), 1e-7);

        [Fact(DisplayName = "VALORANT -> CS2 conversion")]
        public void ValorantToCs2()
        {
            double targetSens = SensitivityMath.ConvertSensitivity(0.4, 0.07, 800, 0.022, 800);
            Assert.Equal(1.2727272727, targetSens, 1e-9);
        }

        [Fact(DisplayName = "conversion preserves cm/360")]
        public void ConversionPreservesCm360()
        {
            double targetSens = SensitivityMath.ConvertSensitivity(0.4, 0.07, 800, 0.022, 800);
            double sourceCm = SensitivityMath.Cm360(0.07, 0.4, 800);
            double targetCm = SensitivityMath.Cm360(0.022, targetSens, 800);
            Assert.Equal(sourceCm, targetCm, 1e-9);
        }

        [Fact(DisplayName = "zero target yaw is rejected")]
        public void ZeroTargetYawRejected() => Assert.Equal(0, SensitivityMath.ConvertSensitivity(1, 0.07, 800, 0, 800), 1e-12);

        [Fact(DisplayName = "ADS multiplier")]
        public void AdsMultiplier()
        {
            var preset = new GamePreset { HipYaw = 0.07, AdsMultiplier = 0.5 };
            Assert.Equal(0.035, preset.EffectiveAdsYaw, 1e-12);
        }

        [Fact(DisplayName = "ADS override")]
        public void AdsOverride()
        {
            var preset = new GamePreset { HipYaw = 0.07, AdsMultiplier = 0.5, AdsYawOverride = 0.04 };
            Assert.Equal(0.04, preset.EffectiveAdsYaw, 1e-12);
        }

        private static List<MeasurementSample> Samples() => new List<MeasurementSample>
        {
            new MeasurementSample { Counts = 5143, Yaw = 360.0 / 5143, Cm360 = 16.32 },
            new MeasurementSample { Counts = 5168, Yaw = 360.0 / 5168, Cm360 = 16.40 },
            new MeasurementSample { Counts = 5118, Yaw = 360.0 / 5118, Cm360 = 16.24 }
        };

        [Fact(DisplayName = "statistics count")]
        public void StatisticsCount() => Assert.Equal(3, SensitivityMath.ComputeStatistics(Samples()).Count);

        [Fact(DisplayName = "statistics mean counts")]
        public void StatisticsMean() => Assert.Equal(5143, SensitivityMath.ComputeStatistics(Samples()).MeanCounts, 1e-9);

        [Fact(DisplayName = "statistics median counts")]
        public void StatisticsMedian() => Assert.Equal(5143, SensitivityMath.ComputeStatistics(Samples()).MedianCounts, 1e-9);

        [Fact(DisplayName = "statistics sample sigma")]
        public void StatisticsSigma() => Assert.Equal(25, SensitivityMath.ComputeStatistics(Samples()).StdDevCounts, 1e-9);

        [Fact(DisplayName = "statistics min/max")]
        public void StatisticsMinMax()
        {
            var stats = SensitivityMath.ComputeStatistics(Samples());
            Assert.Equal(5118, stats.MinCounts);
            Assert.Equal(5168, stats.MaxCounts);
        }

        [Fact(DisplayName = "empty statistics")]
        public void EmptyStatistics() => Assert.Equal(0, SensitivityMath.ComputeStatistics(new List<MeasurementSample>()).Count);

        [Fact(DisplayName = "Format fixed decimals")]
        public void FormatFixed() => Assert.Equal("0.069998", SensitivityMath.Format(0.0699980665, 6));

        [Fact(DisplayName = "Format adaptive")]
        public void FormatAdaptive() => Assert.Equal("1.272727", SensitivityMath.FormatAdaptive(1.2727272727));
    }
}
