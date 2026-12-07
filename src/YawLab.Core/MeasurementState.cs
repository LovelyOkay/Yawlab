using System;

namespace YawLab.Core
{
    /// <summary>
    /// Pure, testable state for the "software turns, human judges" calibration loop.
    /// </summary>
    public sealed class MeasurementState
    {
        public const long MaxCounts = 2000000;

        public long CountsPerTurn { get; private set; }
        public int Step { get; private set; }
        public bool AutoStep { get; set; }
        public int LastAdjustSign { get; private set; }

        public MeasurementState(long counts, int step, bool autoStep)
        {
            AutoStep = autoStep;
            Step = ClampStep(step);
            CountsPerTurn = ClampCounts(counts);
        }

        public void SetCounts(long counts, int step, bool resetDirection)
        {
            CountsPerTurn = ClampCounts(counts);
            Step = ClampStep(step);
            if (resetDirection) LastAdjustSign = 0;
        }

        public void SetStep(int step)
        {
            Step = ClampStep(step);
        }

        public AdjustResult Adjust(int sign)
        {
            var result = new AdjustResult();
            if (sign == 0 || CountsPerTurn <= 0)
            {
                result.Counts = CountsPerTurn;
                result.Step = Step;
                result.Changed = false;
                return result;
            }

            result.PreviousCounts = CountsPerTurn;
            result.PreviousStep = Step;
            result.Direction = sign > 0 ? 1 : -1;

            if (AutoStep && LastAdjustSign != 0 && LastAdjustSign != result.Direction)
            {
                Step = Math.Max(1, Step / 2);
                result.SteppedDown = Step != result.PreviousStep;
            }

            long next = CountsPerTurn + (long)result.Direction * Step;
            if (next < 1) next = 1;
            if (next > MaxCounts) next = MaxCounts;
            CountsPerTurn = next;
            LastAdjustSign = result.Direction;

            result.Counts = CountsPerTurn;
            result.Step = Step;
            result.Changed = CountsPerTurn != result.PreviousCounts;
            return result;
        }

        /// <summary>Used by the manual one-turn recording fallback.</summary>
        public void ApplyManualCount(long counts, int directionSign)
        {
            long clamped = ClampCounts(Math.Abs(counts));
            CountsPerTurn = clamped;
            Step = Math.Max(1, (int)Math.Round(clamped * 0.005, MidpointRounding.AwayFromZero));
            LastAdjustSign = 0;
            if (directionSign < 0) LastAdjustSign = 0;
        }

        public void Reset()
        {
            CountsPerTurn = 0;
            Step = 50;
            LastAdjustSign = 0;
        }

        public static int ClampStep(int step)
        {
            if (step < 1) return 1;
            if (step > 100000) return 100000;
            return step;
        }

        public static long ClampCounts(long counts)
        {
            if (counts < 0) return 0;
            if (counts > MaxCounts) return MaxCounts;
            return counts;
        }

        public MeasurementState Clone()
        {
            return new MeasurementState(CountsPerTurn, Step, AutoStep)
            {
                LastAdjustSign = LastAdjustSign
            };
        }
    }

    public sealed class AdjustResult
    {
        public bool Changed { get; set; }
        public bool SteppedDown { get; set; }
        public int Direction { get; set; }
        public long PreviousCounts { get; set; }
        public long Counts { get; set; }
        public int PreviousStep { get; set; }
        public int Step { get; set; }
    }
}
