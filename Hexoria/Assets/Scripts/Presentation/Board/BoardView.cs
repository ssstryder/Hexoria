using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using Hexoria.Core.Util;
using Hexoria.Data;
using UnityEngine;

namespace Hexoria.Presentation.Board
{
    /// <summary>Draws the session's board. Holds no game state and makes no rule decisions.</summary>
    [RequireComponent(typeof(BoardAssembly))]
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] private BoardSession session;
        [SerializeField] private BoardTheme theme;

        private readonly List<Transform> _labels = new List<Transform>();
        private readonly List<HexCoord> _openWater = new List<HexCoord>();
        private readonly List<Vector3> _framePoints = new List<Vector3>();
        private PrefabPool _pool;
        private readonly Mesh[] _seaMeshes = new Mesh[2];
        private Transform _water, _beach;
        private SeaMeshBuilder _seaBuilder;
        private float _labelYaw;

        public BoardTheme Theme => theme;
        public HexLayout Layout { get; private set; }
        public int PieceCount => _pool.ActiveCount;

        /// <summary>Where the land of this map ends.</summary>
        public SeaShape Sea { get; private set; }

        /// <summary>Plays when a new map appears.</summary>
        public BoardAssembly Assembly { get; private set; }

        /// <summary>Turn at which labels face the viewer.</summary>
        public float LabelYaw => _labelYaw;

        /// <summary>World bounds of the land tiles.</summary>
        public Bounds LandBounds { get; private set; }

        /// <summary>World points that must be visible when the whole board is on screen: land and harbour signs.</summary>
        public IReadOnlyList<Vector3> FramePoints => _framePoints;

        /// <summary>Sea hexes beside the coast with neither rocks nor a harbour, where something may float.</summary>
        public IReadOnlyList<HexCoord> OpenWater => _openWater;

        public event System.Action Rebuilt;

        private void Awake()
        {
            Layout = new HexLayout(theme.HexOuterRadius);
            _pool = new PrefabPool(transform);
            Assembly = GetComponent<BoardAssembly>();
            _seaBuilder = new SeaMeshBuilder(theme);
            _water = SeaPart("Water", theme.Sea.Water, 0);
            _beach = SeaPart("Beach", theme.Sea.Beach, 1);
        }

        private Transform SeaPart(string part, Material material, int index)
        {
            var go = new GameObject(part, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            _seaMeshes[index] = new Mesh { name = part };
            go.GetComponent<MeshFilter>().sharedMesh = _seaMeshes[index];
            var drawn = go.GetComponent<MeshRenderer>();
            drawn.sharedMaterial = material;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in _seaMeshes) Destroy(mesh);
        }

        private void OnEnable()
        {
            session.BoardChanged += Rebuild;
            if (session.Board == null) return;
            Rebuild();
            Assembly.Finish(); // not a new map
        }

        private void OnDisable() => session.BoardChanged -= Rebuild;

        public Vector3 WorldCenter(HexCoord hex, float height) => transform.TransformPoint(Local(Layout.Center(hex), height));

        public Vector3 WorldPoint(VertexCoord vertex, float height) => transform.TransformPoint(Local(Layout.Position(vertex), height));
        public Vector3 WorldPoint(EdgeCoord edge, float height) => transform.TransformPoint(Local(Layout.Midpoint(edge), height));

        /// <summary>Keeps numbers and signs upright for the viewer when the camera turns.</summary>
        public void SetLabelYaw(float yaw)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, _labelYaw)) < 0.05f) return;
            _labelYaw = yaw;
            foreach (Transform label in _labels) label.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private void Rebuild()
        {
            BoardState board = session.Board;
            Assembly.Clear();
            _pool.ReleaseAll();
            _labels.Clear();
            _framePoints.Clear();
            _openWater.Clear();

            // Cosmetic choices also come from the seed, so every player sees the same board.
            var random = new DeterministicRandom(board.Seed ^ 0x5EEDFACEUL);
            PlaceLand(board, random);
            PlaceSea(board, random);
            PlaceHarbors(board);
            Physics.SyncTransforms(); // tiles just moved, and picking may happen before the next physics step
            Rebuilt?.Invoke();
            Assembly.Play();
        }

        private void PlaceLand(BoardState board, DeterministicRandom random)
        {
            var bounds = new Bounds();
            float[] order = FromTheMiddle(board);
            for (int i = 0; i < board.Tiles.Count; i++)
            {
                BoardTile tile = board.Tiles[i];
                PlanePoint center = Layout.Center(tile.Coord);
                TerrainDefinition terrain = session.Catalog.GetTerrain(tile.Terrain);
                Assembly.Add(Place(Pick(terrain.TilePrefabs, random), center, 0f, RandomTurn(random)), PartKind.Tile, order[i]);

                Vector3 world = WorldCenter(tile.Coord, 0f);
                AddFramePoints(world, theme.HexOuterRadius);
                if (i == 0) bounds = new Bounds(world, Vector3.zero);
                bounds.Encapsulate(new Bounds(world, new Vector3(2f, 0f, 2f) * theme.HexOuterRadius));

                if (!tile.IsProducing) continue;
                Transform token = PlaceLabel(theme.NumberToken, center, theme.TileTop);
                token.GetComponent<NumberTokenView>().Show(tile.Number);
                Assembly.Add(token, PartKind.Number, order[i]);
            }
            LandBounds = bounds;
        }

        /// <summary>Order of arrival, 0 to 1 per tile: ring by ring from the middle, each ring in turn.</summary>
        private float[] FromTheMiddle(BoardState board)
        {
            var middle = Vector3.zero;
            foreach (BoardTile tile in board.Tiles) middle += Local(Layout.Center(tile.Coord), 0f) / board.Tiles.Count;
            var keys = new float[board.Tiles.Count];
            var tiles = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                Vector3 from = Local(Layout.Center(board.Tiles[i].Coord), 0f) - middle;
                int ring = Mathf.RoundToInt(from.magnitude / (1.6f * theme.HexOuterRadius));
                keys[i] = ring + (Mathf.Atan2(from.z, from.x) + Mathf.PI) / (2f * Mathf.PI + 0.01f);
                tiles[i] = i;
            }
            System.Array.Sort(keys, tiles);
            var order = new float[keys.Length];
            for (int place = 0; place < tiles.Length; place++) order[tiles[place]] = place / Mathf.Max(1f, tiles.Length - 1f);
            return order;
        }

        private void PlaceSea(BoardState board, DeterministicRandom random)
        {
            Sea = new SeaShape(board.Topology, Layout);
            _seaBuilder.BuildWater(_seaMeshes[0], Sea);
            _seaBuilder.BuildBeach(_seaMeshes[1], board.Topology, Layout);
            Assembly.Add(_beach, PartKind.Beach, 0f);

            var harborWaters = new HashSet<HexCoord>();
            foreach (Harbor harbor in board.Harbors) harborWaters.Add(SeaSide(board, harbor.Edge));
            foreach (HexCoord hex in board.Topology.SurroundingSea(1))
            {
                if (harborWaters.Contains(hex)) continue;
                bool reef = theme.Reefs.Count > 0 && random.NextInt(100) < theme.ReefPercent;
                if (reef) Assembly.Add(Place(Pick(theme.Reefs, random), Layout.Center(hex), theme.SeaTop, RandomTurn(random)), PartKind.Reef, 0f);
                else _openWater.Add(hex);
            }
        }

        private static HexCoord SeaSide(BoardState board, EdgeCoord edge) =>
            board.Topology.Contains(edge.Hex) ? edge.OppositeHex : edge.Hex;

        private void PlaceHarbors(BoardState board)
        {
            for (int i = 0; i < board.Harbors.Count; i++)
            {
                Harbor harbor = board.Harbors[i];
                float order = i / Mathf.Max(1f, board.Harbors.Count - 1f);
                HexCoord sea = SeaSide(board, harbor.Edge);
                HexCoord land = sea == harbor.Edge.Hex ? harbor.Edge.OppositeHex : harbor.Edge.Hex;
                Vector3 outward = Local(Layout.Center(sea), 0f) - Local(Layout.Center(land), 0f);

                GameObject pier = _pool.Spawn(theme.Harbor, Local(Layout.Midpoint(harbor.Edge), 0f), Quaternion.LookRotation(outward, Vector3.up));
                Assembly.Add(pier.transform, PartKind.Harbor, order);

                // The sign floats just past the end of the pier.
                PlanePoint edge = Layout.Midpoint(harbor.Edge);
                Vector3 sign = Local(edge, theme.SeaTop) + outward.normalized * (0.84f * theme.HexOuterRadius);
                GameObject plaque = _pool.Spawn(theme.HarborPlaque, sign, Quaternion.Euler(0f, _labelYaw, 0f));
                _labels.Add(plaque.transform);
                Assembly.Add(plaque.transform, PartKind.Sign, order);
                AddFramePoints(plaque.transform.position, 0.3f);
                plaque.GetComponent<HarborPlaqueView>().Show(harbor, harbor.IsGeneric ? null : session.Catalog.GetResource(harbor.Resource));
            }
        }

        private void AddFramePoints(Vector3 center, float radius)
        {
            _framePoints.Add(center + Vector3.left * radius);
            _framePoints.Add(center + Vector3.right * radius);
            _framePoints.Add(center + Vector3.forward * radius);
            _framePoints.Add(center + Vector3.back * radius);
        }

        private Transform PlaceLabel(GameObject prefab, PlanePoint at, float height)
        {
            Transform label = _pool.Spawn(prefab, Local(at, height), Quaternion.Euler(0f, _labelYaw, 0f)).transform;
            _labels.Add(label);
            return label;
        }

        private Transform Place(GameObject prefab, PlanePoint at, float height, Quaternion rotation) =>
            _pool.Spawn(prefab, Local(at, height), rotation).transform;

        private static Vector3 Local(PlanePoint point, float height) => new Vector3(point.X, height, point.Y);
        private static Quaternion RandomTurn(DeterministicRandom random) => Quaternion.Euler(0f, 60f * random.NextInt(6), 0f);
        private static GameObject Pick(IReadOnlyList<GameObject> options, DeterministicRandom random) => options[random.NextInt(options.Count)];
    }
}
