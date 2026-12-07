using System;
using System.IO;
using Xunit;
using YawLab.Core;

namespace YawLab.Core.Tests
{
    public class GameCatalogTests
    {
        private static readonly string GamesJson =
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "games.json"));

        private static GameCatalog Load()
        {
            var catalog = new GameCatalog();
            catalog.LoadBuiltins(GamesJson);
            return catalog;
        }

        [Fact(DisplayName = "built-in game count")]
        public void BuiltinCount() => Assert.Equal(10, Load().Builtins.Count);

        [Theory(DisplayName = "built-in yaw values")]
        [InlineData("valorant", 0.07)]
        [InlineData("cs2", 0.022)]
        [InlineData("tarkov", 0.125)]
        [InlineData("fortnite", 0.005555)]
        public void BuiltinYaw(string id, double yaw) => Assert.Equal(yaw, Load().FindById(id).HipYaw, 1e-12);

        [Fact(DisplayName = "Delta Force pending")]
        public void DeltaForcePending() => Assert.Equal("pending", Load().FindById("delta-force").Source);

        [Fact(DisplayName = "Delta Force label")]
        public void DeltaForceLabel() => Assert.Equal("待实测", Load().FindById("delta-force").SourceLabel);

        [Fact(DisplayName = "custom preset added")]
        public void CustomAdded()
        {
            var catalog = Load();
            var custom = catalog.AddCustom("Test Gun", 0.031, 0.8, "self-test", DateTime.Now, 11613);
            Assert.True(custom.IsCustom);
            Assert.Equal(11, catalog.All.Count);
        }

        [Fact(DisplayName = "custom ADS yaw")]
        public void CustomAdsYaw()
        {
            var custom = Load().AddCustom("Test Gun", 0.031, 0.8, "self-test", DateTime.Now, 11613);
            Assert.Equal(0.0248, custom.EffectiveAdsYaw, 1e-12);
        }

        [Fact(DisplayName = "custom name collision")]
        public void CustomNameCollision()
        {
            var catalog = Load();
            catalog.AddCustom("Test Gun", 0.031, 0.8, "self-test", DateTime.Now, 11613);
            Assert.True(catalog.IsNameTaken("Test Gun", null));
        }

        [Fact(DisplayName = "custom JSON round-trip")]
        public void CustomRoundTrip()
        {
            var catalog = Load();
            catalog.AddCustom("Test Gun", 0.031, 0.8, "self-test", DateTime.Now, 11613);
            var catalog2 = Load();
            catalog2.LoadCustom(catalog.SerializeCustom());
            Assert.Single(catalog2.Custom);
            Assert.Equal(0.031, catalog2.Custom[0].HipYaw, 1e-12);
        }

        [Fact(DisplayName = "custom removed")]
        public void CustomRemoved()
        {
            var catalog = Load();
            var custom = catalog.AddCustom("Test Gun", 0.031, 0.8, "self-test", DateTime.Now, 11613);
            Assert.True(catalog.RemoveCustom(custom.Id));
            Assert.Empty(catalog.Custom);
        }
    }
}
