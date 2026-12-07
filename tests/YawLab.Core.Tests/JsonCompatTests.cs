using System;
using System.Collections.Generic;
using Xunit;
using YawLab.Core;

namespace YawLab.Core.Tests
{
    /// <summary>
    /// Files written by v1.x (JavaScriptSerializer) must still load, and files written now must
    /// still load in v1.x. These fixtures are copied from the v1.x on-disk format.
    /// </summary>
    public class JsonCompatTests
    {
        [Fact(DisplayName = "v1.x samples file loads")]
        public void ReadsLegacySamples()
        {
            const string json = "[{\"Id\":\"a1\",\"Timestamp\":\"\\/Date(1765094400000)\\/\",\"Counts\":5143," +
                                "\"Yaw\":0.069998,\"Dpi\":800,\"Cm360\":16.33,\"Note\":\"\"}]";
            var samples = JsonCompat.Deserialize<List<MeasurementSample>>(json);
            Assert.Single(samples);
            Assert.Equal(5143, samples[0].Counts);
            Assert.Equal(new DateTime(2025, 12, 7, 8, 0, 0, DateTimeKind.Utc), samples[0].Timestamp);
            Assert.Equal(DateTimeKind.Utc, samples[0].Timestamp.Kind);
        }

        [Fact(DisplayName = "dates are written in v1.x format")]
        public void WritesLegacyDates()
        {
            var sample = new MeasurementSample
            {
                Id = "a1",
                Timestamp = new DateTime(2025, 12, 7, 8, 0, 0, DateTimeKind.Utc),
                Counts = 5143
            };
            string json = JsonCompat.Serialize(sample);
            Assert.Contains("\"Timestamp\":\"\\/Date(1765094400000)\\/\"", json);
            Assert.Contains("\"Counts\":5143", json);
        }

        [Fact(DisplayName = "nullable dates round-trip")]
        public void NullableDatesRoundTrip()
        {
            var preset = new GamePreset { Id = "custom-1", Name = "X", HipYaw = 0.02, MeasuredAt = null };
            var back = JsonCompat.Deserialize<GamePreset>(JsonCompat.Serialize(preset));
            Assert.Null(back.MeasuredAt);

            preset.MeasuredAt = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            back = JsonCompat.Deserialize<GamePreset>(JsonCompat.Serialize(preset));
            Assert.Equal(preset.MeasuredAt, back.MeasuredAt);
        }

        [Fact(DisplayName = "ISO dates are accepted")]
        public void ReadsIsoDates()
        {
            var sample = JsonCompat.Deserialize<MeasurementSample>("{\"Timestamp\":\"2026-01-02T03:04:05Z\",\"Counts\":1}");
            Assert.Equal(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), sample.Timestamp);
        }

        [Fact(DisplayName = "v1.x settings file loads")]
        public void ReadsLegacySettings()
        {
            const string json = "{\"Dpi\":1600,\"MeasureSensitivity\":1,\"CountsPerTurn\":5143,\"Step\":50," +
                                "\"AutoStep\":true,\"DirectionRight\":true,\"VerifyTurns\":5,\"LastManualCounts\":null," +
                                "\"SourceGameId\":\"valorant\",\"TargetGameId\":\"cs2\",\"SourceHipSens\":0.4," +
                                "\"HudEnabled\":false,\"ResultPrecision\":3,\"LastPresetName\":\"\"}";
            var settings = JsonCompat.Deserialize<AppSettings>(json);
            Assert.Equal(1600, settings.Dpi);
            Assert.False(settings.HudEnabled);
            Assert.Null(settings.LastManualCounts);
            Assert.Equal(800, settings.SourceDpi); // missing keys keep their defaults
        }

        [Fact(DisplayName = "non-ASCII text is written unescaped")]
        public void WritesChineseUnescaped()
        {
            string json = JsonCompat.Serialize(new GamePreset { Name = "测试" });
            Assert.Contains("测试", json);
        }
    }
}
