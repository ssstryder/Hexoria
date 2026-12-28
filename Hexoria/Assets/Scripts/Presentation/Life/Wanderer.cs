using UnityEngine;

namespace Hexoria.Presentation.Life
{
    /// <summary>
    /// Goes round a fixed route on its tile and rests at every stop: a sheep that grazes, a cart on its track, a tumbleweed.
    /// Routes come from Blender, where the obstacles are known.
    /// </summary>
    public sealed class Wanderer : LifePart
    {
        [Tooltip("A closed round, in the space of the parent. Empty: stays where it is.")]
        [SerializeField] private Vector3[] route = System.Array.Empty<Vector3>();
        [Tooltip("Points from one stop to the next.")]
        [SerializeField, Min(1)] private int stepsPerLeg = 1;
        [SerializeField, Min(0.001f)] private float speed = 0.08f;
        [SerializeField] private Vector2 rest = new Vector2(3f, 8f);
        [Tooltip("Sets off and arrives gently.")]
        [SerializeField] private bool ease;
        [Tooltip("Keeps facing the way it first went, as on rails.")]
        [SerializeField] private bool fixedHeading;

        [Header("Hops")]
        [SerializeField, Min(0f)] private float hopHeight;
        [SerializeField, Min(0.001f)] private float hopLength = 0.05f;

        [Header("Grazing")]
        [SerializeField] private Transform head;
        [SerializeField, Range(0f, 120f)] private float grazeAngle = 62f;

        [Header("Rolling")]
        [SerializeField] private Transform ball;
        [SerializeField, Min(0f)] private float ballRadius;

        private const float TurnTime = 0.7f, NodTime = 0.6f;

        private float[] _rests, _lengths, _headings;
        private float _total, _roundLength;

        public int Stops => route.Length / stepsPerLeg;

        protected override void Prepare()
        {
            int stops = Stops;
            _rests = new float[stops];
            _lengths = new float[stops];
            _headings = new float[stops];
            for (int i = 0; i < stops; i++)
            {
                _rests[i] = Mathf.Lerp(rest.x, rest.y, Chance(i + Home.x * 31f + Home.z * 57f));
                for (int s = 0; s < stepsPerLeg; s++) _lengths[i] += Vector3.Distance(At(i * stepsPerLeg + s), At(i * stepsPerLeg + s + 1));
                Vector3 way = At((i + 1) * stepsPerLeg) - At(i * stepsPerLeg);
                _headings[i] = fixedHeading && i > 0 ? _headings[0] : Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                _total += _rests[i] + _lengths[i] / speed;
                _roundLength += _lengths[i];
            }
        }

        private Vector3 At(int point) => route[point % route.Length];

        public override void Pose(float time)
        {
            if (_total <= 0f)
            {
                Graze(time + Offset * 20f, float.MaxValue, Offset);
                return;
            }
            float left = time + Offset * _total, gone = _roundLength * Mathf.Floor(left / _total);
            left = Mathf.Repeat(left, _total);
            for (int leg = 0; leg < _rests.Length; leg++)
            {
                if (left < _rests[leg])
                {
                    float before = _headings[(leg + _headings.Length - 1) % _headings.Length];
                    float turned = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_rests[leg] - TurnTime, _rests[leg], left));
                    Stand(At(leg * stepsPerLeg), Mathf.LerpAngle(before, _headings[leg], turned), gone, 0f);
                    Graze(left, _rests[leg] - TurnTime, Chance(leg + Offset * 10f));
                    return;
                }
                left -= _rests[leg];
                float walk = _lengths[leg] / speed;
                if (left < walk)
                {
                    float share = ease ? Mathf.SmoothStep(0f, 1f, left / walk) : left / walk;
                    float place = share * stepsPerLeg;
                    int step = Mathf.Min((int)place, stepsPerLeg - 1);
                    Vector3 at = Vector3.Lerp(At(leg * stepsPerLeg + step), At(leg * stepsPerLeg + step + 1), place - step);
                    float walked = share * _lengths[leg];
                    // A whole number of hops per leg, so that it always stops with its feet on the ground.
                    float hops = Mathf.Max(1f, Mathf.Round(_lengths[leg] / hopLength));
                    Stand(at, _headings[leg], gone + walked, Mathf.Abs(Mathf.Sin(share * hops * Mathf.PI)));
                    if (head) head.localRotation = Quaternion.identity;
                    return;
                }
                left -= walk;
                gone += _lengths[leg];
            }
        }

        private void Stand(Vector3 at, float heading, float gone, float hop)
        {
            transform.SetLocalPositionAndRotation(at + Vector3.up * (hop * hopHeight + ballRadius), Quaternion.Euler(0f, heading, 0f));
            if (ball) ball.localRotation = Quaternion.Euler(gone / ballRadius * Mathf.Rad2Deg % 360f, 0f, 0f);
        }

        /// <summary>Head down soon after stopping and up again before leaving, with small bites. Now and then it only looks around.</summary>
        private void Graze(float since, float until, float mood)
        {
            if (!head) return;
            if (mood > 0.75f)
            {
                head.localRotation = Quaternion.Euler(0f, 28f * Mathf.Sin(since * 0.8f) * Mathf.Clamp01(since / NodTime) * Mathf.Clamp01((until - since) / NodTime), 0f);
                return;
            }
            float down = Mathf.SmoothStep(0f, 1f, since / NodTime) * Mathf.SmoothStep(0f, 1f, (until - since) / NodTime);
            head.localRotation = Quaternion.Euler(down * (grazeAngle + 7f * Mathf.Sin(since * 7f)), 0f, 0f);
        }
    }
}
