using Xunit;
using YawLab.Core;

namespace YawLab.Core.Tests
{
    public class MeasurementStateTests
    {
        [Fact(DisplayName = "add step")]
        public void AddStep()
        {
            var loop = new MeasurementState(5143, 50, true);
            var add = loop.Adjust(1);
            Assert.True(add.Counts == 5193 && add.Step == 50 && !add.SteppedDown);
        }

        [Fact(DisplayName = "reversal halves step")]
        public void ReversalHalvesStep()
        {
            var loop = new MeasurementState(5143, 50, true);
            loop.Adjust(1);
            var subtract = loop.Adjust(-1);
            Assert.True(subtract.Counts == 5168 && subtract.Step == 25 && subtract.SteppedDown);
        }

        [Fact(DisplayName = "manual initial count")]
        public void ManualInitialCount()
        {
            var manual = new MeasurementState(0, 50, true);
            manual.ApplyManualCount(1000, 1);
            Assert.True(manual.CountsPerTurn == 1000 && manual.Step == 5);
        }

        [Fact(DisplayName = "reset")]
        public void Reset()
        {
            var manual = new MeasurementState(0, 50, true);
            manual.ApplyManualCount(1000, 1);
            manual.Reset();
            Assert.True(manual.CountsPerTurn == 0 && manual.Step == 50);
        }

        [Fact(DisplayName = "clamp count")]
        public void ClampCount() =>
            Assert.Equal(MeasurementState.MaxCounts, MeasurementState.ClampCounts(MeasurementState.MaxCounts + 10));
    }
}
