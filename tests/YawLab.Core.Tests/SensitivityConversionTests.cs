using Xunit;
using YawLab.Core;

namespace YawLab.Core.Tests
{
    public class SensitivityConversionTests
    {
        private static readonly GamePreset Valorant = new GamePreset { Id = "valorant", HipYaw = 0.07 };
        private static readonly GamePreset Cs2 = new GamePreset { Id = "cs2", HipYaw = 0.022 };

        private static ConversionInput Input(bool ads = false) => new ConversionInput
        {
            Source = Valorant, Target = Cs2, Ads = ads,
            SourceSensitivity = 0.4, SourceDpi = 800, TargetDpi = 800,
            SourceAdsMultiplier = 1.0, TargetAdsMultiplier = 1.0
        };

        [Fact(DisplayName = "hip conversion matches SensitivityMath")]
        public void HipConversion()
        {
            var r = SensitivityConversion.Compute(Input());
            Assert.Equal(1.2727272727, r.TargetSensitivity, 1e-9);
            Assert.True(r.CmMatches);
            Assert.Equal(0, r.DeltaCm, 1e-9);
        }

        [Fact(DisplayName = "ADS uses each side's multiplier")]
        public void AdsMultipliers()
        {
            var input = Input(ads: true);
            input.SourceAdsMultiplier = 0.5;
            input.TargetAdsMultiplier = 2.0;
            var r = SensitivityConversion.Compute(input);
            Assert.Equal(0.035, r.SourceYaw, 1e-12);
            Assert.Equal(0.044, r.TargetYaw, 1e-12);
            Assert.Equal(0.4 * 0.035 / 0.044, r.TargetSensitivity, 1e-12);
        }

        [Fact(DisplayName = "invalid DPI and multipliers fall back to defaults")]
        public void Fallbacks()
        {
            var input = Input(ads: true);
            input.SourceDpi = 0; input.TargetDpi = -1; input.SourceAdsMultiplier = 0; input.TargetAdsMultiplier = -2;
            var r = SensitivityConversion.Compute(input);
            Assert.Equal(800, r.SourceDpi);
            Assert.Equal(800, r.TargetDpi);
            Assert.Equal(1.0, r.SourceAdsMultiplier);
            Assert.Equal(1.0, r.TargetAdsMultiplier);
        }

        [Fact(DisplayName = "zero sensitivity is not computable")]
        public void ZeroSensitivity()
        {
            var input = Input();
            input.SourceSensitivity = 0;
            var r = SensitivityConversion.Compute(input);
            Assert.False(r.IsValid);
            Assert.False(r.CmMatches);
        }

        [Fact(DisplayName = "missing game returns null")]
        public void MissingGame()
        {
            var input = Input();
            input.Target = null;
            Assert.Null(SensitivityConversion.Compute(input));
        }
    }
}
