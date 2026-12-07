using System;
using System.Collections.Generic;
using System.IO;
using YawLab.Core;

namespace YawLab.Tests
{
    internal static class Program
    {
        private static int _failed;
        private static int _passed;

        private static int Main(string[] args)
        {
            string gamesPath = args.Length > 0 ? args[0] : Path.Combine("assets", "games.json");

            Check("yaw = 360 / count", Nearly(SensitivityMath.YawFromCounts(5143), 360.0 / 5143, 1e-12));
            Check("count from yaw", Nearly(SensitivityMath.CountsFromYaw(0.07), 360.0 / 0.07, 1e-9));
            Check("invalid count returns zero", Nearly(SensitivityMath.YawFromCounts(0), 0, 1e-12));
            Check("cm/360 from counts", Nearly(SensitivityMath.Cm360(360.0 / 5143, 1.0, 800), 2.54 * 5143 / 800, 1e-9));
            Check("cm/360 known value", Nearly(SensitivityMath.Cm360(0.07, 0.4, 800), 40.8214285714, 1e-7));

            double sourceYaw = 0.07, sourceDpi = 800, sourceSens = 0.4;
            double targetYaw = 0.022, targetDpi = 800;
            double targetSens = SensitivityMath.ConvertSensitivity(sourceSens, sourceYaw, sourceDpi, targetYaw, targetDpi);
            Check("VALORANT -> CS2 conversion", Nearly(targetSens, 1.2727272727, 1e-9));
            double sourceCm = SensitivityMath.Cm360(sourceYaw, sourceSens, sourceDpi);
            double targetCm = SensitivityMath.Cm360(targetYaw, targetSens, targetDpi);
            Check("conversion preserves cm/360", Nearly(sourceCm, targetCm, 1e-9));
            Check("zero target yaw is rejected", Nearly(SensitivityMath.ConvertSensitivity(1, 0.07, 800, 0, 800), 0, 1e-12));

            var adsPreset = new GamePreset { HipYaw = 0.07, AdsMultiplier = 0.5 };
            Check("ADS multiplier", Nearly(adsPreset.EffectiveAdsYaw, 0.035, 1e-12));
            adsPreset.AdsYawOverride = 0.04;
            Check("ADS override", Nearly(adsPreset.EffectiveAdsYaw, 0.04, 1e-12));

            var samples = new List<MeasurementSample>
            {
                new MeasurementSample { Counts = 5143, Yaw = 360.0 / 5143, Cm360 = 16.32 },
                new MeasurementSample { Counts = 5168, Yaw = 360.0 / 5168, Cm360 = 16.40 },
                new MeasurementSample { Counts = 5118, Yaw = 360.0 / 5118, Cm360 = 16.24 }
            };
            var stats = SensitivityMath.ComputeStatistics(samples);
            Check("statistics count", stats.Count == 3);
            Check("statistics mean counts", Nearly(stats.MeanCounts, 5143, 1e-9));
            Check("statistics median counts", Nearly(stats.MedianCounts, 5143, 1e-9));
            Check("statistics sample sigma", Nearly(stats.StdDevCounts, 25, 1e-9));
            Check("statistics min/max", stats.MinCounts == 5118 && stats.MaxCounts == 5168);
            Check("empty statistics", SensitivityMath.ComputeStatistics(new List<MeasurementSample>()).Count == 0);

            var loop = new MeasurementState(5143, 50, true);
            var add = loop.Adjust(1);
            Check("add step", add.Counts == 5193 && add.Step == 50 && !add.SteppedDown);
            var subtract = loop.Adjust(-1);
            Check("reversal halves step", subtract.Counts == 5168 && subtract.Step == 25 && subtract.SteppedDown);

            var manual = new MeasurementState(0, 50, true);
            manual.ApplyManualCount(1000, 1);
            Check("manual initial count", manual.CountsPerTurn == 1000 && manual.Step == 5);
            manual.Reset();
            Check("reset", manual.CountsPerTurn == 0 && manual.Step == 50);
            Check("clamp count", MeasurementState.ClampCounts(MeasurementState.MaxCounts + 10) == MeasurementState.MaxCounts);

            var catalog = new GameCatalog();
            catalog.LoadBuiltins(File.ReadAllText(gamesPath));
            Check("built-in game count", catalog.Builtins.Count == 10);
            Check("VALORANT yaw", Nearly(catalog.FindById("valorant").HipYaw, 0.07, 1e-12));
            Check("CS2 yaw", Nearly(catalog.FindById("cs2").HipYaw, 0.022, 1e-12));
            Check("Tarkov yaw", Nearly(catalog.FindById("tarkov").HipYaw, 0.125, 1e-12));
            Check("Fortnite yaw", Nearly(catalog.FindById("fortnite").HipYaw, 0.005555, 1e-12));
            Check("Delta Force pending", catalog.FindById("delta-force").Source == "pending");
            Check("Delta Force label", catalog.FindById("delta-force").SourceLabel == "待实测");

            var custom = catalog.AddCustom("Test Gun", 0.031, 0.8, "self-test", DateTime.Now, 11613);
            Check("custom preset added", custom.IsCustom && catalog.All.Count == 11);
            Check("custom ADS yaw", Nearly(custom.EffectiveAdsYaw, 0.0248, 1e-12));
            Check("custom name collision", catalog.IsNameTaken("Test Gun", null));
            string customJson = catalog.SerializeCustom();
            var catalog2 = new GameCatalog();
            catalog2.LoadBuiltins(File.ReadAllText(gamesPath));
            catalog2.LoadCustom(customJson);
            Check("custom JSON round-trip", catalog2.Custom.Count == 1 && Nearly(catalog2.Custom[0].HipYaw, 0.031, 1e-12));
            Check("custom removed", catalog.RemoveCustom(custom.Id) && catalog.Custom.Count == 0);

            Check("Format fixed decimals", SensitivityMath.Format(0.0699980665, 6) == "0.069998");
            Check("Format adaptive", SensitivityMath.FormatAdaptive(1.2727272727) == "1.272727");

            Console.WriteLine();
            Console.WriteLine(_failed == 0
                ? "PASS: " + _passed + " checks"
                : "FAIL: " + _failed + " failed, " + _passed + " passed");
            return _failed == 0 ? 0 : 1;
        }

        private static void Check(string name, bool condition)
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine("  ok  " + name);
            }
            else
            {
                _failed++;
                Console.WriteLine("FAIL  " + name);
            }
        }

        private static bool Nearly(double actual, double expected, double tolerance)
        {
            return Math.Abs(actual - expected) <= tolerance;
        }
    }
}
