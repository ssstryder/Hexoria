using System;
using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using Hexoria.Core.Util;

namespace Hexoria.Core.Generation
{
    public sealed class MapGenerationResult
    {
        public MapGenerationResult(BoardState board, FairnessReport fairness, int attempts)
        {
            Board = board;
            Fairness = fairness;
            Attempts = attempts;
        }

        public BoardState Board { get; }
        public FairnessReport Fairness { get; }
        public int Attempts { get; }
    }

    /// <summary>
    /// Builds a map from settings and a seed. The same settings and seed always give the same map: only integer maths and
    /// sorted collections are used. Terrain and numbers are shuffled, then improved by swaps until the map is fair.
    /// If no attempt is fair, the best one is returned with Fairness.IsFair == false so the caller can decide.
    /// </summary>
    public static class MapGenerator
    {
        public static MapGenerationResult Generate(MapGenerationSettings settings, ulong seed)
        {
            string problem = settings.Validate();
            if (problem != null) throw new ArgumentException(problem, nameof(settings));

            var random = new DeterministicRandom(seed);
            var topology = new BoardTopology(settings.LandHexes());
            IReadOnlyList<Harbor> harbors = PlaceHarbors(settings, topology, random);

            Draft best = null;
            int attempts = 0;
            while (attempts < settings.MaxAttempts)
            {
                attempts++;
                var draft = new Draft(settings, topology, random);
                draft.Improve(settings.SwapsPerAttempt, random);
                if (best == null || draft.Penalty < best.Penalty) best = draft;
                if (best.Penalty == 0) break;
            }

            var board = new BoardState(seed, best.ToTiles(), harbors);
            return new MapGenerationResult(board, FairnessReport.Evaluate(board, settings.Fairness), attempts);
        }

        private static IReadOnlyList<Harbor> PlaceHarbors(
            MapGenerationSettings settings, BoardTopology topology, DeterministicRandom random)
        {
            // The longest coastline is the outer shore; lakes never receive harbours.
            IReadOnlyList<EdgeCoord> shore = null;
            foreach (IReadOnlyList<EdgeCoord> loop in topology.Coastlines())
                if (shore == null || loop.Count > shore.Count) shore = loop;

            int count = settings.HarborCount;
            if (count == 0) return Array.Empty<Harbor>();
            // Two edges per harbour guarantees that no two harbours share a corner.
            if (count * 2 > shore.Count)
                throw new ArgumentException($"{count} harbours do not fit on a coast of {shore.Count} edges.");

            // One harbour per resource while there is room; the rest are general.
            var kinds = new List<ResourceId>();
            List<ResourceId> resources = DistinctResources(settings);
            int special = Math.Min(resources.Count, Math.Max(0, count - settings.MinGenericHarbors));
            random.Shuffle(resources);
            for (int i = 0; i < count; i++) kinds.Add(i < special ? resources[i] : ResourceId.None);
            random.Shuffle(kinds);

            int offset = random.NextInt(shore.Count);
            var harbors = new List<Harbor>(count);
            for (int i = 0; i < count; i++)
            {
                EdgeCoord edge = shore[(offset + i * shore.Count / count) % shore.Count];
                harbors.Add(new Harbor(edge, kinds[i],
                    kinds[i].IsNone ? settings.GenericHarborRatio : settings.ResourceHarborRatio));
            }
            return harbors;
        }

        private static List<ResourceId> DistinctResources(MapGenerationSettings settings)
        {
            var list = new List<ResourceId>();
            foreach (TerrainShare t in settings.Terrains)
                if (t.Weight > 0 && !list.Contains(t.Resource)) list.Add(t.Resource);
            return list;
        }

        /// <summary>A candidate map held as flat arrays, so swaps can be scored quickly.</summary>
        private sealed class Draft
        {
            private readonly FairnessLimits _limits;
            private readonly IReadOnlyList<HexCoord> _hexes;
            private readonly int[][] _neighbors;
            private readonly int[][] _sites;
            private readonly TerrainShare[] _shares;
            private readonly int[] _terrain; // index into _shares; the last index is barren
            private readonly int[] _number;
            private readonly int _barren;
            private readonly bool[] _visited;
            private readonly int[] _stack;
            private readonly int[] _pipsByTerrain;
            private readonly int[] _countByTerrain;

            public Draft(MapGenerationSettings settings, BoardTopology topology, DeterministicRandom random)
            {
                _limits = settings.Fairness;
                _hexes = topology.Hexes;
                int n = _hexes.Count;

                var index = new Dictionary<HexCoord, int>(n);
                for (int i = 0; i < n; i++) index.Add(_hexes[i], i);

                _neighbors = new int[n][];
                var scratch = new List<int>();
                for (int i = 0; i < n; i++)
                {
                    scratch.Clear();
                    foreach (HexCoord c in topology.LandNeighbors(_hexes[i])) scratch.Add(index[c]);
                    _neighbors[i] = scratch.ToArray();
                }

                _sites = new int[topology.Vertices.Count][];
                for (int i = 0; i < _sites.Length; i++)
                {
                    scratch.Clear();
                    foreach (HexCoord c in topology.Vertices[i].TouchingHexes())
                        if (index.TryGetValue(c, out int hex)) scratch.Add(hex);
                    _sites[i] = scratch.ToArray();
                }

                _barren = settings.Terrains.Count;
                _shares = new TerrainShare[_barren + 1];
                var weights = new int[_barren];
                for (int i = 0; i < _barren; i++)
                {
                    _shares[i] = settings.Terrains[i];
                    weights[i] = settings.Terrains[i].Weight;
                }
                _shares[_barren] = new TerrainShare(settings.BarrenTerrain, ResourceId.None, 0);

                int producing = n - settings.BarrenCount;
                _terrain = Expand(Apportionment.Split(producing, weights), n, _barren);
                random.Shuffle(_terrain);

                var numberWeights = new int[settings.Numbers.Count];
                for (int i = 0; i < numberWeights.Length; i++) numberWeights[i] = settings.Numbers[i].Weight;
                int[] numbers = Expand(Apportionment.Split(producing, numberWeights), producing, 0);
                random.Shuffle(numbers);
                _number = new int[n];
                for (int i = 0, next = 0; i < n; i++)
                    if (_terrain[i] != _barren) _number[i] = settings.Numbers[numbers[next++]].Number;

                _visited = new bool[n];
                _stack = new int[n];
                _pipsByTerrain = new int[_shares.Length];
                _countByTerrain = new int[_shares.Length];
                Penalty = Score();
            }

            public int Penalty { get; private set; }

            public void Improve(int swaps, DeterministicRandom random)
            {
                for (int i = 0; i < swaps && Penalty > 0; i++)
                {
                    int a = random.NextInt(_hexes.Count);
                    int b = random.NextInt(_hexes.Count);
                    if (a == b) continue;

                    // Swapping only numbers is impossible with a barren hex, so those swaps always move the terrain.
                    bool barrenInvolved = _terrain[a] == _barren || _terrain[b] == _barren;
                    bool moveTerrain = barrenInvolved || random.NextInt(2) == 0;
                    bool moveNumber = barrenInvolved || !moveTerrain;
                    Swap(a, b, moveTerrain, moveNumber);
                    int score = Score();
                    if (score <= Penalty) Penalty = score; // equal scores are kept, to cross plateaus
                    else Swap(a, b, moveTerrain, moveNumber);
                }
            }

            public List<BoardTile> ToTiles()
            {
                var tiles = new List<BoardTile>(_hexes.Count);
                for (int i = 0; i < _hexes.Count; i++)
                {
                    TerrainShare share = _shares[_terrain[i]];
                    tiles.Add(new BoardTile(_hexes[i], share.Terrain, share.Resource, _number[i]));
                }
                return tiles;
            }

            private void Swap(int a, int b, bool terrain, bool number)
            {
                if (terrain) (_terrain[a], _terrain[b]) = (_terrain[b], _terrain[a]);
                if (number) (_number[a], _number[b]) = (_number[b], _number[a]);
            }

            /// <summary>Zero exactly when the map meets every fairness limit.</summary>
            private int Score()
            {
                int penalty = 0;
                for (int i = 0; i < _neighbors.Length; i++)
                    foreach (int j in _neighbors[i])
                    {
                        if (j < i || _number[i] == 0 || _number[j] == 0) continue;
                        if (DiceOdds.IsHot(_number[i]) && DiceOdds.IsHot(_number[j])) penalty += 100;
                        if (_number[i] == _number[j]) penalty += 60;
                    }

                foreach (int[] site in _sites)
                {
                    int pips = 0;
                    foreach (int hex in site) pips += DiceOdds.Pips(_number[hex]);
                    if (pips > _limits.MaxSitePips) penalty += (pips - _limits.MaxSitePips) * 30;
                }
                return penalty + ClusterPenalty() + DeviationPenalty();
            }

            private int ClusterPenalty()
            {
                int penalty = 0;
                Array.Clear(_visited, 0, _visited.Length);
                for (int i = 0; i < _terrain.Length; i++)
                {
                    if (_visited[i]) continue;
                    int size = 0, top = 0;
                    _visited[i] = true;
                    _stack[top++] = i;
                    while (top > 0)
                    {
                        int hex = _stack[--top];
                        size++;
                        foreach (int n in _neighbors[hex])
                            if (!_visited[n] && _terrain[n] == _terrain[i])
                            {
                                _visited[n] = true;
                                _stack[top++] = n;
                            }
                    }
                    if (size > _limits.MaxTerrainCluster) penalty += (size - _limits.MaxTerrainCluster) * 40;
                }
                return penalty;
            }

            private int DeviationPenalty()
            {
                Array.Clear(_pipsByTerrain, 0, _pipsByTerrain.Length);
                Array.Clear(_countByTerrain, 0, _countByTerrain.Length);
                int totalPips = 0, totalCount = 0;
                for (int i = 0; i < _terrain.Length; i++)
                {
                    if (_terrain[i] == _barren) continue;
                    // Terrains that share a resource are balanced together.
                    int key = ResourceKey(_terrain[i]);
                    int pips = DiceOdds.Pips(_number[i]);
                    _pipsByTerrain[key] += pips;
                    _countByTerrain[key]++;
                    totalPips += pips;
                    totalCount++;
                }

                int penalty = 0;
                for (int i = 0; i < _barren; i++)
                {
                    if (_countByTerrain[i] == 0) continue;
                    int deviation = FairnessReport.DeviationPercent(_pipsByTerrain[i], _countByTerrain[i], totalPips, totalCount);
                    if (deviation > _limits.MaxResourceDeviationPercent)
                        penalty += deviation - _limits.MaxResourceDeviationPercent;
                }
                return penalty;
            }

            private int ResourceKey(int terrain)
            {
                for (int i = 0; i < terrain; i++)
                    if (_shares[i].Resource == _shares[terrain].Resource) return i;
                return terrain;
            }

            private static int[] Expand(int[] counts, int size, int filler)
            {
                var result = new int[size];
                int at = 0;
                for (int kind = 0; kind < counts.Length; kind++)
                    for (int i = 0; i < counts[kind]; i++) result[at++] = kind;
                while (at < size) result[at++] = filler;
                return result;
            }
        }
    }
}
