using Xunit;
using YawLab.Core;

namespace YawLab.Core.Tests
{
    public class NumberTextTests
    {
        [Theory(DisplayName = "parses invariant numbers and thousands separators")]
        [InlineData("0.4", 0.4)]
        [InlineData(" 800 ", 800)]
        [InlineData("5,143", 5143)]
        [InlineData("5，143", 5143)]
        [InlineData("1e3", 1000)]
        public void Parses(string text, double expected)
        {
            Assert.True(NumberText.TryParse(text, out double value));
            Assert.Equal(expected, value, 1e-12);
        }

        [Theory(DisplayName = "rejects empty and non-numeric input")]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        [InlineData("abc")]
        public void Rejects(string text) => Assert.False(NumberText.TryParse(text, out _));

        [Fact(DisplayName = "Format clamps digits and handles NaN")]
        public void Format()
        {
            Assert.Equal("1.27", NumberText.Format(1.2727, 2));
            Assert.Equal("1.27270000", NumberText.Format(1.2727, 12));
            Assert.Equal("1", NumberText.Format(1.2727, -3));
            Assert.Equal("—", NumberText.Format(double.NaN, 2));
            Assert.Equal("—", NumberText.Format(double.PositiveInfinity, 2));
        }

        [Fact(DisplayName = "FormatSetting is compact")]
        public void FormatSetting()
        {
            Assert.Equal("800", NumberText.FormatSetting(800));
            Assert.Equal("0.4", NumberText.FormatSetting(0.4));
            Assert.Equal("0.1235", NumberText.FormatSetting(0.123456));
        }
    }
}
