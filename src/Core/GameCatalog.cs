using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace YawLab.Core
{
    /// <summary>Built-in yaw table plus user-measured presets. No network access is ever used.</summary>
    public sealed class GameCatalog
    {
        private readonly List<GamePreset> _builtins = new List<GamePreset>();
        private readonly List<GamePreset> _custom = new List<GamePreset>();

        public IReadOnlyList<GamePreset> Builtins { get { return _builtins; } }
        public IReadOnlyList<GamePreset> Custom { get { return _custom; } }

        public IReadOnlyList<GamePreset> All
        {
            get
            {
                var all = new List<GamePreset>(_builtins.Count + _custom.Count);
                all.AddRange(_builtins);
                all.AddRange(_custom);
                return all;
            }
        }

        public void LoadBuiltins(string json)
        {
            _builtins.Clear();
            if (string.IsNullOrWhiteSpace(json))
                throw new InvalidOperationException("内置 yaw 数据库为空。");

            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 8 * 1024 * 1024;
            GameCatalogFile file;
            try
            {
                file = serializer.Deserialize<GameCatalogFile>(json);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("无法解析内置 yaw 数据库：" + ex.Message, ex);
            }

            if (file == null || file.Games == null || file.Games.Count == 0)
                throw new InvalidOperationException("内置 yaw 数据库没有游戏条目。");

            foreach (var game in file.Games)
            {
                Normalize(game, false);
                if (string.IsNullOrWhiteSpace(game.Id))
                    throw new InvalidOperationException("内置 yaw 数据库存在缺少 id 的条目。");
                if (game.HipYaw <= 0)
                    throw new InvalidOperationException("游戏 " + game.DisplayName + " 的 yaw 必须大于 0。");
                if (_builtins.Any(g => string.Equals(g.Id, game.Id, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("内置 yaw 数据库存在重复 id：" + game.Id);
                _builtins.Add(game);
            }
        }

        public void LoadCustom(string json)
        {
            _custom.Clear();
            if (string.IsNullOrWhiteSpace(json)) return;

            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 8 * 1024 * 1024;
            CustomPresetFile file;
            try
            {
                file = serializer.Deserialize<CustomPresetFile>(json);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("无法解析自定义预设：" + ex.Message, ex);
            }

            if (file == null || file.Presets == null) return;
            foreach (var game in file.Presets)
            {
                if (game == null) continue;
                Normalize(game, true);
                if (string.IsNullOrWhiteSpace(game.Id)) game.Id = NewCustomId();
                if (game.HipYaw <= 0) continue;
                if (_custom.Any(g => string.Equals(g.Id, game.Id, StringComparison.OrdinalIgnoreCase))) continue;
                _custom.Add(game);
            }
        }

        public string SerializeCustom()
        {
            var file = new CustomPresetFile { Version = 1, Presets = _custom };
            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 8 * 1024 * 1024;
            return serializer.Serialize(file);
        }

        public GamePreset FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            return _builtins.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase))
                ?? _custom.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        public bool IsNameTaken(string name, string exceptId)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            return All.Any(g =>
                !string.Equals(g.Id, exceptId, StringComparison.OrdinalIgnoreCase) &&
                (string.Equals(g.DisplayName, name.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(g.Name, name.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(g.NameZh, name.Trim(), StringComparison.OrdinalIgnoreCase)));
        }

        public GamePreset AddCustom(string name, double hipYaw, double adsMultiplier, string note,
            DateTime? measuredAt, long? measuredCounts)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("名称不能为空。", "name");
            if (hipYaw <= 0 || hipYaw > 10) throw new ArgumentOutOfRangeException("hipYaw", "yaw 必须在 0 到 10 之间。");
            if (adsMultiplier <= 0 || adsMultiplier > 100) throw new ArgumentOutOfRangeException("adsMultiplier", "ADS 倍率必须大于 0。");

            var preset = new GamePreset
            {
                Id = NewCustomId(),
                Name = name.Trim(),
                NameZh = name.Trim(),
                Aliases = new string[0],
                Engine = "自定义",
                HipYaw = hipYaw,
                AdsMultiplier = adsMultiplier,
                AdsNote = "ADS 倍率由用户设置；如该游戏使用独立瞄准灵敏度，请按实际倍率填写。",
                Source = "measured",
                SourceNote = string.IsNullOrWhiteSpace(note)
                    ? (measuredAt.HasValue ? "本机实测并保存" : "用户手动创建")
                    : note.Trim(),
                IsCustom = true,
                MeasuredAt = measuredAt,
                MeasuredCounts = measuredCounts
            };
            _custom.Add(preset);
            return preset;
        }

        public bool RemoveCustom(string id)
        {
            var preset = _custom.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));
            if (preset == null) return false;
            return _custom.Remove(preset);
        }

        public void ReplaceCustom(IEnumerable<GamePreset> presets)
        {
            _custom.Clear();
            if (presets == null) return;
            foreach (var preset in presets)
            {
                if (preset == null) continue;
                Normalize(preset, true);
                _custom.Add(preset);
            }
        }

        private static void Normalize(GamePreset game, bool custom)
        {
            if (game == null) return;
            game.Name = game.Name == null ? string.Empty : game.Name.Trim();
            game.NameZh = game.NameZh == null ? string.Empty : game.NameZh.Trim();
            if (game.Aliases == null) game.Aliases = new string[0];
            if (game.HipYaw < 0) game.HipYaw = 0;
            if (game.AdsMultiplier <= 0) game.AdsMultiplier = 1.0;
            if (game.Source == null) game.Source = custom ? "measured" : "community";
            if (game.SourceNote == null) game.SourceNote = string.Empty;
            if (game.AdsNote == null) game.AdsNote = string.Empty;
            game.IsCustom = custom;
            if (string.IsNullOrWhiteSpace(game.Name)) game.Name = game.NameZh;
            if (string.IsNullOrWhiteSpace(game.NameZh)) game.NameZh = game.Name;
        }

        private static string NewCustomId()
        {
            return "custom-" + Guid.NewGuid().ToString("N").Substring(0, 12);
        }
    }
}
