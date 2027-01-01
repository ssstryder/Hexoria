using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Board;
using Hexoria.Core.Generation;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.Core.Util;
using Hexoria.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hexoria.Tests
{
    /// <summary>Checks the real project assets: every board size must be playable and every model must fit the grid.</summary>
    public class ContentTests
    {
        private static ContentCatalog Catalog => AssetDatabase.LoadAssetAtPath<ContentCatalog>("Assets/ScriptableObjects/CAT_BaseGame.asset");
        private static BoardTheme Theme => AssetDatabase.LoadAssetAtPath<BoardTheme>("Assets/ScriptableObjects/THEME_Default.asset");

        private static BoardPreset Preset(int players) => Catalog.BoardPresets.Single(p => p.PlayerCount == players);

        [Test]
        public void PortugueseCoversTheBaseCatalogue()
        {
            var texts = Catalog.BoardPresets.Select(p => p.DisplayName)
                .Concat(Catalog.Resources.Select(r => r.DisplayName))
                .Concat(Catalog.Terrains.SelectMany(t => new[] { t.DisplayName, t.Description }))
                .Concat(Catalog.MatchRules.Cards.SelectMany(c => new[] { c.DisplayName, c.Description }));
            foreach (string text in texts)
                Assert.That(Lang.PortugueseName(text), Is.Not.EqualTo(text), $"Missing pt-PT translation for '{text}'");
            Assert.That(Lang.PortugueseName("Unknown expansion"), Is.EqualTo("Unknown expansion"));
        }

        /// <summary>A tool that saves with the wrong encoding turns "ã" into two or more strange characters, and it still compiles.</summary>
        [Test]
        public void AccentsInTheSourcesAreWhole()
        {
            foreach (string folder in new[] { "Scripts", "UI", "StreamingAssets" })
                foreach (string path in System.IO.Directory.GetFiles(System.IO.Path.Combine(Application.dataPath, folder), "*.*", System.IO.SearchOption.AllDirectories))
                    if (path.EndsWith(".cs") || path.EndsWith(".uxml") || path.EndsWith(".js") || path.EndsWith(".html"))
                        Assert.That(System.IO.File.ReadAllText(path), Does.Not.Match("[\u00C2\u00C3][\u0080-\u00BF\u0192\u2018-\u203A]|\u00E2\u20AC|\uFFFD"), path);
        }

        [Test]
        public void Catalog_CoversTwoToSixPlayers_WithUniqueIds()
        {
            Assert.That(Catalog.BoardPresets.Select(p => p.PlayerCount), Is.EqualTo(new[] { 2, 3, 4, 5, 6 }));
            Assert.That(Catalog.Terrains.Select(t => t.Id).Distinct().Count(), Is.EqualTo(Catalog.Terrains.Count));
            Assert.That(Catalog.Resources.Select(r => r.Id).Distinct().Count(), Is.EqualTo(5));
            Assert.That(Catalog.Terrains.All(t => t.TilePrefabs.Count > 0 && t.TilePrefabs.All(p => p)), Is.True);
            Assert.That(Catalog.Resources.All(r => r.SymbolPrefab), Is.True);
        }

        [Test]
        public void MatchRules_AreValidForEveryTable_AndCardsLineUp([Values(2, 3, 4, 5, 6)] int players)
        {
            MatchRules rules = Catalog.MatchRules.Build(Catalog, players);
            Assert.That(rules.Validate(), Is.Null);
            Assert.That(rules.Cards.Select(c => c.Id).Distinct().Count(), Is.EqualTo(rules.Cards.Count));
            for (int i = 0; i < rules.Cards.Count; i++) Assert.That(rules.Cards[i].Effect, Is.EqualTo(Catalog.MatchRules.Cards[i].Effect));
            Assert.That(rules.BankPerResource, Is.EqualTo(players >= 5 ? 24 : 19));
        }

        [Test]
        public void LargeTables_GetABiggerDeck()
        {
            int Deck(int players) => Catalog.MatchRules.Build(Catalog, players).Cards.Sum(c => c.Count);
            Assert.That(Deck(4), Is.EqualTo(Deck(2)));
            Assert.That(Deck(5), Is.GreaterThan(Deck(4)));
            Assert.That(Deck(6), Is.EqualTo(Deck(5)));
        }

        [Test]
        public void ScriptedMatches_FinishOnTheRealAssets([Values(2, 3, 4, 5, 6)] int players)
        {
            for (ulong seed = 0; seed < 4; seed++)
            {
                BoardState board = MapGenerator.Generate(Catalog.MapRules.BuildSettings(Preset(players)), seed).Board;
                var names = Enumerable.Range(0, players).Select(i => "P" + i).ToArray();
                var engine = new MatchEngine(board, Catalog.MatchRules.Build(Catalog, players), names, new SeededRandomSource(seed));
                var script = new DevTools.ScriptedPlayer(seed);
                for (int i = 0; engine.State.Phase != MatchPhase.Finished; i++)
                {
                    Assert.That(i, Is.LessThan(20000), $"seed {seed} never ends");
                    Assert.That(engine.Execute(script.Next(engine.State)).Accepted);
                }
            }
        }

        [Test]
        public void MatchTheme_HasSixDistinctTeams_AndEveryModel()
        {
            var theme = AssetDatabase.LoadAssetAtPath<MatchTheme>("Assets/ScriptableObjects/MATCHTHEME_Default.asset");
            Assert.That(theme.Teams.Select(t => t.Material).Distinct().Count(), Is.EqualTo(6));
            foreach (GameObject model in new[]
                     {
                         theme.Road, theme.Settlement, theme.City, theme.Raider, theme.Die, theme.DiceTray, theme.SiteMarker, theme.RoadMarker
                     })
                Assert.That(model, Is.Not.Null);
        }

        [Test]
        public void EveryBoardSize_IsFairForManySeeds([Values(2, 3, 4, 5, 6)] int players)
        {
            MapGenerationSettings settings = Catalog.MapRules.BuildSettings(Preset(players));
            var unfair = new List<ulong>();
            for (ulong seed = 0; seed < 150; seed++)
                if (!MapGenerator.Generate(settings, seed).Fairness.IsFair) unfair.Add(seed);
            Assert.That(unfair, Is.Empty);
        }

        [Test]
        public void EveryBoardSize_HasRoomForSettlements([Values(2, 3, 4, 5, 6)] int players)
        {
            // Careless random placement under the distance rule is the pessimistic case. Each player opens with two
            // settlements, so demand at least twice that.
            var topology = new BoardTopology(Catalog.MapRules.BuildSettings(Preset(players)).LandHexes());
            var random = new DeterministicRandom(99);
            int fewest = int.MaxValue;
            for (int run = 0; run < 200; run++)
            {
                List<VertexCoord> order = topology.Vertices.ToList();
                random.Shuffle(order);
                var used = new HashSet<VertexCoord>();
                foreach (VertexCoord v in order)
                    if (!topology.NeighborsOf(v).Any(used.Contains)) used.Add(v);
                fewest = Mathf.Min(fewest, used.Count);
            }
            Assert.That(fewest, Is.GreaterThanOrEqualTo(players * 4), $"fewest sites seen: {fewest}");
        }

        [Test]
        public void EveryBoardSize_IsOneIsland([Values(2, 3, 4, 5, 6)] int players)
        {
            var topology = new BoardTopology(Catalog.MapRules.BuildSettings(Preset(players)).LandHexes());
            Assert.That(topology.Coastlines().Count, Is.EqualTo(1));
        }

        [Test]
        public void HexModels_MatchTheGridDimensions()
        {
            float halfWidth = Mathf.Sqrt(3f) / 2f * Theme.HexOuterRadius;
            IEnumerable<GameObject> tiles = Catalog.Terrains.SelectMany(t => t.TilePrefabs).Distinct();
            foreach (GameObject tile in tiles)
            {
                Bounds b = tile.GetComponentInChildren<MeshRenderer>().bounds;
                // Pointy-top: corners on Z, flat sides on X.
                Assert.That(b.extents.x, Is.EqualTo(halfWidth).Within(0.01f), tile.name);
                Assert.That(b.extents.z, Is.EqualTo(Theme.HexOuterRadius).Within(0.01f), tile.name);
                Assert.That(tile.transform.localRotation, Is.EqualTo(Quaternion.identity), tile.name + " root rotation");
                Assert.That(Mathf.Abs(b.center.x) + Mathf.Abs(b.center.z), Is.LessThan(0.01f), tile.name + " pivot");
            }
        }

        [Test]
        public void HarborModel_ReachesOutToSea()
        {
            Bounds b = Theme.Harbor.GetComponentInChildren<MeshRenderer>().bounds;
            Assert.That(b.max.z, Is.GreaterThan(0.4f), "the pier must point along +Z");
            Assert.That(b.min.z, Is.GreaterThan(-0.12f), "the pier must not cover the tile");
        }
    }
}
