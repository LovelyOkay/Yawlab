using System.Collections.Generic;
using Xunit;
using YawLab.Core;

namespace YawLab.Core.Tests
{
    public class CalibrationTests
    {
        [Fact]
        public void YawAndCmMatchTheFormulasShownInTheUi()
        {
            Assert.Equal(360.0 / 5143, Calibration.Yaw(5143, 1.0), 12);
            Assert.Equal(360.0 / (5143 * 0.5), Calibration.Yaw(5143, 0.5), 12);
            Assert.Equal(2.54 * 5143 / 800, Calibration.Cm360(5143, 800), 12);
        }

        [Fact]
        public void NonPositiveInputsFallBackLikeVersion1()
        {
            Assert.Equal(0, Calibration.Yaw(0, 1.0));
            Assert.Equal(Calibration.Yaw(1000, 1.0), Calibration.Yaw(1000, 0));
            Assert.Equal(Calibration.Cm360(1000, 800), Calibration.Cm360(1000, 0));
            Assert.Equal(0, Calibration.Cm360(-5, 800));
        }

        [Theory]
        [InlineData(0.07, 1.0, 5143)]
        [InlineData(0.022, 1.0, 16364)]
        [InlineData(0.022, 2.0, 8182)]
        [InlineData(0, 1.0, 0)]
        public void EstimateCountsInvertsYaw(double yaw, double sens, long expected)
        {
            Assert.Equal(expected, Calibration.EstimateCounts(yaw, sens));
        }

        [Fact]
        public void EstimateCountsIsClampedToTheSafetyLimit()
        {
            Assert.Equal(MeasurementState.MaxCounts, Calibration.EstimateCounts(0.000001, 0.001));
        }

        private static SampleStatistics Stats(params long[] counts)
        {
            var samples = new List<MeasurementSample>();
            foreach (var c in counts) samples.Add(new MeasurementSample { Counts = c, Yaw = 360.0 / c, Cm360 = 1 });
            return SensitivityMath.ComputeStatistics(samples);
        }

        [Fact]
        public void StabilityFollowsSigmaThresholds()
        {
            Assert.Equal(SampleStability.NotEnoughSamples, Calibration.Classify(Stats(5143)));
            Assert.Equal(SampleStability.Stable, Calibration.Classify(Stats(5143, 5144, 5142)));
            Assert.Equal(SampleStability.Fair, Calibration.Classify(Stats(5140, 5150)));
            Assert.Equal(SampleStability.Unstable, Calibration.Classify(Stats(5100, 5200)));
            Assert.Equal(SampleStability.NotEnoughSamples, Calibration.Classify(null));
        }

        [Fact]
        public void EquivalentSensitivityKeepsCm360()
        {
            double sens = Calibration.EquivalentSensitivity(1.0, 0.069998, 0.022);
            Assert.Equal(3.1817, sens, 4);
            Assert.Equal(SensitivityMath.Cm360(0.069998, 1.0, 800), SensitivityMath.Cm360(0.022, sens, 800), 9);
        }
    }
}
