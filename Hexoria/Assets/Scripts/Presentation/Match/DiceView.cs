using System.Collections;
using Hexoria.Core.Hex;
using Hexoria.Data;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using UnityEngine;

namespace Hexoria.Presentation.Match
{
    /// <summary>
    /// Two dice thrown into a tray that floats on open water in view. The faces are decided by the rules before the throw; the
    /// motion only leads to them.
    /// </summary>
    public sealed class DiceView : MonoBehaviour
    {
        [SerializeField] private BoardView board;
        [SerializeField] private BoardCamera rig;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private MatchTheme theme;
        [SerializeField, Min(0.1f)] private float duration = 1.15f;
        [SerializeField, Min(0f)] private float dropHeight = 2f;
        [Tooltip("Height of a resting die's centre above the bottom of the tray.")]
        [SerializeField] private float restHeight = 0.14f;

        // Rotations that bring each face, 1 to 6, to the top. Model faces: 1 up, 6 down, 2 forward, 5 back, 3 right, 4 left.
        private static readonly Vector3[] FaceNormals =
            { Vector3.up, Vector3.forward, Vector3.right, Vector3.left, Vector3.back, Vector3.down };

        // When, in shares of the throw, a die touches the tray, and how hard. Move() below follows the same moments.
        private static readonly (float at, float strength)[] Bounces = { (0.45f, 1f), (0.75f, 0.5f), (0.92f, 0.25f) };

        private Transform _tray, _a, _b;

        public event System.Action Thrown;

        /// <summary>A die touches the tray. The number is how hard, from 0 to 1.</summary>
        public event System.Action<float, Vector3> Bounced;

        private void Awake()
        {
            _tray = Instantiate(theme.DiceTray, transform).transform;
            _a = Instantiate(theme.Die, _tray).transform;
            _b = Instantiate(theme.Die, _tray).transform;
            Hide();
        }

        public void Hide()
        {
            if (_tray) _tray.gameObject.SetActive(false);
        }

        /// <summary>Which face of a die points up. Used by tests.</summary>
        public static int TopFace(Transform die)
        {
            int best = 0;
            for (int i = 1; i < 6; i++)
                if ((die.rotation * FaceNormals[i]).y > (die.rotation * FaceNormals[best]).y) best = i;
            return best + 1;
        }

        public (Transform a, Transform b) Dice => (_a, _b);

        public void Show(int dieA, int dieB)
        {
            Place();
            Rest(_a, dieA, SpotA, 24f);
            Rest(_b, dieB, SpotB, -37f);
        }

        public IEnumerator Throw(int dieA, int dieB)
        {
            Show(dieA, dieB);
            Thrown?.Invoke();
            Quaternion endA = _a.localRotation, endB = _b.localRotation;
            // Cosmetic only, so ordinary randomness is fine.
            Vector3 spinA = Random.onUnitSphere, spinB = Random.onUnitSphere;
            float last = 0f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                Report(_a, last, t);
                Report(_b, last * SecondDie, t * SecondDie);
                last = t;
                Move(_a, SpotA, endA, spinA, t);
                Move(_b, SpotB, endB, spinB, Mathf.Clamp01(t * SecondDie));
                yield return null;
            }
            Rest(_a, dieA, SpotA, 24f);
            Rest(_b, dieB, SpotB, -37f);
        }

        private const float SecondDie = 1.08f; // lands a little earlier, or the two would move as one

        private void Report(Transform die, float from, float to)
        {
            foreach ((float at, float strength) in Bounces)
                if (from < at && to >= at) Bounced?.Invoke(strength, die.position);
        }

        private Vector3 SpotA => new Vector3(-0.19f, restHeight, 0.05f);
        private Vector3 SpotB => new Vector3(0.19f, restHeight, -0.06f);

        private void Move(Transform die, Vector3 spot, Quaternion end, Vector3 axis, float t)
        {
            // One long fall and two shrinking bounces.
            float height;
            if (t < 0.45f) height = 1f - t * t / 0.2025f;
            else if (t < 0.75f) height = 0.22f * Mathf.Sin((t - 0.45f) / 0.30f * Mathf.PI);
            else if (t < 0.92f) height = 0.05f * Mathf.Sin((t - 0.75f) / 0.17f * Mathf.PI);
            else height = 0f;
            float left = Mathf.Clamp01(1f - t / 0.92f);
            die.localPosition = spot + new Vector3(0.9f * left * left, height * dropHeight, 0.25f * left * left);
            die.localRotation = Quaternion.AngleAxis(900f * left * left, axis) * end;
        }

        private static void Rest(Transform die, int face, Vector3 spot, float turn)
        {
            die.localPosition = spot;
            die.localRotation = Quaternion.Euler(0f, turn, 0f) * Quaternion.FromToRotation(FaceNormals[face - 1], Vector3.up);
        }

        /// <summary>Chooses open water inside the visible area, preferring the lower right. Falls back to the board's front.</summary>
        private void Place()
        {
            Rect open = rig.OpenArea;
            var wish = new Vector2(Mathf.Lerp(open.xMin, open.xMax, 0.85f), Mathf.Lerp(open.yMin, open.yMax, 0.2f));
            Vector3 best = board.LandBounds.center + Quaternion.Euler(0f, rig.Yaw, 0f) * Vector3.back * (board.LandBounds.extents.z + 0.8f);
            best.y = board.transform.position.y + board.Theme.SeaTop;
            float bestDistance = float.MaxValue;
            foreach (HexCoord hex in board.OpenWater)
            {
                Vector3 world = board.WorldCenter(hex, board.Theme.SeaTop);
                Vector3 view = worldCamera.WorldToViewportPoint(world);
                bool visible = view.z > 0f && view.x > open.xMin + 0.06f && view.x < open.xMax - 0.06f
                               && view.y > open.yMin + 0.07f && view.y < open.yMax - 0.1f;
                float distance = Vector2.Distance(view, wish);
                if (!visible || distance >= bestDistance) continue;
                bestDistance = distance;
                best = world;
            }
            _tray.gameObject.SetActive(true);
            _tray.SetPositionAndRotation(best, Quaternion.Euler(0f, rig.Yaw, 0f));
        }
    }
}
