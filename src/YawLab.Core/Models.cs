using System;
using System.Collections.Generic;
using System.Globalization;

namespace YawLab.Core
{
    /// <summary>A game sensitivity preset. Yaw is degrees of view rotation per mouse count at sensitivity 1.0.</summary>
    public sealed class GamePreset
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string NameZh { get; set; }
        public string[] Aliases { get; set; }
        public string Engine { get; set; }
        public double HipYaw { get; set; }
        public double AdsMultiplier { get; set; }
        public double? AdsYawOverride { get; set; }
        public string AdsNote { get; set; }
        public string Source { get; set; }
        public string SourceNote { get; set; }
        public bool IsCustom { get; set; }
        public DateTime? MeasuredAt { get; set; }
        public long? MeasuredCounts { get; set; }

        public GamePreset()
        {
            Aliases = new string[0];
            AdsMultiplier = 1.0;
            Source = "community";
        }

        public double EffectiveAdsYaw
        {
            get
            {
                if (AdsYawOverride.HasValue && AdsYawOverride.Value > 0) return AdsYawOverride.Value;
                double multiplier = AdsMultiplier > 0 ? AdsMultiplier : 1.0;
                return HipYaw * multiplier;
            }
        }

        public string DisplayName
        {
            get
            {
                if (string.IsNullOrWhiteSpace(NameZh)) return Name;
                if (string.IsNullOrWhiteSpace(Name)) return NameZh;
                if (string.Equals(NameZh, Name, StringComparison.OrdinalIgnoreCase)) return Name;
                return NameZh + "  ·  " + Name;
            }
        }

        public string ShortName
        {
            get { return string.IsNullOrWhiteSpace(NameZh) ? Name : NameZh; }
        }

        public string HipYawText
        {
            get { return HipYaw.ToString("0.######", CultureInfo.InvariantCulture); }
        }

        public string AdsYawText
        {
            get { return EffectiveAdsYaw.ToString("0.######", CultureInfo.InvariantCulture); }
        }

        public string AdsMultiplierText
        {
            get { return (AdsMultiplier > 0 ? AdsMultiplier : 1.0).ToString("0.####", CultureInfo.InvariantCulture) + "×"; }
        }

        public string SourceLabel
        {
            get
            {
                switch ((Source ?? string.Empty).ToLowerInvariant())
                {
                    case "verified": return "已验证";
                    case "community": return "社区验证";
                    case "pending": return "待实测";
                    case "measured": return "本机实测";
                    default: return "未标注";
                }
            }
        }

        public string SourceTone
        {
            get
            {
                switch ((Source ?? string.Empty).ToLowerInvariant())
                {
                    case "verified": return "good";
                    case "community": return "info";
                    case "pending": return "warn";
                    case "measured": return "accent";
                    default: return "muted";
                }
            }
        }

        public string MeasuredText
        {
            get
            {
                if (!MeasuredCounts.HasValue) return string.Empty;
                return "实测 " + MeasuredCounts.Value.ToString("N0", CultureInfo.InvariantCulture) + " c/360°";
            }
        }
    }

    public sealed class GameCatalogFile
    {
        public int Version { get; set; }
        public string Updated { get; set; }
        public List<GamePreset> Games { get; set; }

        public GameCatalogFile()
        {
            Games = new List<GamePreset>();
        }
    }

    public sealed class CustomPresetFile
    {
        public int Version { get; set; }
        public List<GamePreset> Presets { get; set; }

        public CustomPresetFile()
        {
            Presets = new List<GamePreset>();
        }
    }

    public sealed class MeasurementSample
    {
        public string Id { get; set; }
        public DateTime Timestamp { get; set; }
        public long Counts { get; set; }
        public double Yaw { get; set; }
        public double Dpi { get; set; }
        public double Cm360 { get; set; }
        public string Note { get; set; }

        public MeasurementSample()
        {
            Id = Guid.NewGuid().ToString("N");
            Timestamp = DateTime.Now;
            Note = string.Empty;
        }
    }

    public sealed class AppSettings
    {
        public const long DefaultCountsPerTurn = 5143;
        public const int DefaultGameFps = 60;
        public const int FrameChunkCounts = 16;

        /// <summary>Rounded QPC interval for one rendered frame; never zero.</summary>
        public static int FrameIntervalMs(int fps)
        {
            if (fps <= 0) fps = DefaultGameFps;
            return Math.Max(1, (int)Math.Round(1000.0 / fps));
        }

        public double Dpi { get; set; }
        public double MeasureSensitivity { get; set; }
        public long CountsPerTurn { get; set; }
        public int Step { get; set; }
        public bool AutoStep { get; set; }
        public bool DirectionRight { get; set; }
        public int VerifyTurns { get; set; }
        public long? LastManualCounts { get; set; }
        public string SourceGameId { get; set; }
        public string TargetGameId { get; set; }
        public double SourceHipSens { get; set; }
        public double SourceAdsSens { get; set; }
        public double SourceAdsMultiplier { get; set; }
        public double TargetAdsMultiplier { get; set; }
        public double SourceDpi { get; set; }
        public double TargetDpi { get; set; }
        public bool AdsMode { get; set; }
        /// <summary>Show the always-on-top in-game HUD when the game has focus.</summary>
        public bool HudEnabled { get; set; }
        public int ResultPrecision { get; set; }
        /// <summary>Game refresh rate used to align one mouse batch per rendered frame.</summary>
        public int GameFps { get; set; }
        public int ChunkCounts { get; set; }
        public int InterChunkDelayMs { get; set; }
        public int PreDelayMs { get; set; }
        public int PostDelayMs { get; set; }
        public string LastPresetName { get; set; }
        /// <summary>"" follows Windows, otherwise "light" or "dark".</summary>
        public string Theme { get; set; }
        /// <summary>"" follows the Windows display language, otherwise a culture name such as "zh-Hans" or "en".</summary>
        public string Language { get; set; }
        /// <summary>HUD corner on the primary screen: 0 top left, 1 top right, 2 bottom left, 3 bottom right.</summary>
        public int HudCorner { get; set; }

        public AppSettings()
        {
            Dpi = 800;
            MeasureSensitivity = 1.0;
            CountsPerTurn = DefaultCountsPerTurn;
            Step = 50;
            AutoStep = true;
            DirectionRight = true;
            VerifyTurns = 5;
            SourceGameId = "valorant";
            TargetGameId = "cs2";
            SourceHipSens = 0.4;
            SourceAdsSens = 0.4;
            SourceAdsMultiplier = 1.0;
            TargetAdsMultiplier = 1.0;
            SourceDpi = 800;
            TargetDpi = 800;
            AdsMode = false;
            HudEnabled = true;
            ResultPrecision = 3;
            // One small, constant batch per rendered frame. 60 fps / 16 counts is intentionally
            // below the game's consumption rate; slower cadence avoids the tail acceleration
            // caused by a buffered input queue.
            GameFps = DefaultGameFps;
            ChunkCounts = FrameChunkCounts;
            InterChunkDelayMs = 17;
            PreDelayMs = 120;
            PostDelayMs = 160;
            LastPresetName = string.Empty;
            Theme = string.Empty;
            Language = string.Empty;
            HudCorner = 1;
        }
    }
}
