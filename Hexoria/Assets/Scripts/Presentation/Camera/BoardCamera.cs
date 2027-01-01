using Hexoria.Presentation.Board;
using Hexoria.Presentation.Input;
using Unity.Cinemachine;
using UnityEngine;

namespace Hexoria.Presentation.CameraControl
{
    /// <summary>
    /// Orbit camera over the board. It moves a Cinemachine camera, so later cinematic shots can blend in and out of it.
    /// Values ease towards targets with frame-rate independent smoothing.
    /// </summary>
    public sealed class BoardCamera : MonoBehaviour
    {
        [SerializeField] private CinemachineCamera cinemachineCamera;
        [SerializeField] private Camera outputCamera;
        [SerializeField] private BoardInput input;
        [SerializeField] private BoardView view;
        [SerializeField] private TileSelector selector;

        [Header("Angle, from closest to farthest")]
        [SerializeField, Range(10f, 85f)] private float nearPitch = 34f;
        [SerializeField, Range(10f, 85f)] private float farPitch = 56f;

        [Header("Distance")]
        [SerializeField, Min(0.1f)] private float nearDistance = 4f;
        [Tooltip("Free space kept around the whole board at full zoom-out, as a share of the screen.")]
        [SerializeField, Range(0f, 0.25f)] private float margin = 0.035f;

        [Header("Speed")]
        [SerializeField] private float moveSpeed = 0.9f;
        [SerializeField] private float turnSpeed = 90f;
        [SerializeField] private float dragTurnSpeed = 0.25f;
        [SerializeField] private float zoomStep = 0.08f;
        [SerializeField, Min(0.1f)] private float sharpness = 9f;

        private Vector3 _pivot, _targetPivot;
        private float _yaw, _targetYaw;
        private float _zoom, _targetZoom; // 0 = whole board, 1 = closest
        private float _farDistance = 15f;
        private float _fittedYaw;
        private bool _framesWholeBoard = true; // until the player moves away

        [Header("Behind the main menu")]
        [SerializeField, Range(0f, 1f)] private float showcaseZoom = 0f;
        [SerializeField, Range(0f, 90f)] private float showcaseSwing = 26f;
        [Tooltip("Seconds for one swing there and back.")]
        [SerializeField, Min(1f)] private float showcasePeriod = 80f;

        private bool _showcase;
        private float _showcaseTime;

        /// <summary>Speed the player chose for moving, turning and zooming.</summary>
        public float SpeedFactor { get; set; } = 1f;

        /// <summary>For players who prefer less motion: the camera never moves by itself.</summary>
        public bool Calm { get; set; }

        /// <summary>The camera shows off the island by itself, for the main menu.</summary>
        public bool Showcase
        {
            get => _showcase;
            set
            {
                if (_showcase == value) return;
                _showcase = value;
                _showcaseTime = 0f; // starts straight on, where the camera is put below
                Recenter();
                if (value && view.FramePoints.Count > 0) Snap();
            }
        }

        private Rect _openArea = new Rect(0f, 0f, 1f, 1f);
        private bool _hasOpenArea;

        /// <summary>Part of the screen not covered by the interface, from (0, 0) at the bottom left to (1, 1).</summary>
        public Rect OpenArea
        {
            get => _openArea;
            set
            {
                if (value == _openArea) return;
                _openArea = value;
                if (view.FramePoints.Count == 0) return;
                FitBoard();
                // The first layout arrives a frame after the board. Easing there would look like the camera drifting at startup.
                if (!_hasOpenArea) Snap();
                _hasOpenArea = true;
            }
        }

        public float Yaw => _yaw;
        public Vector3 Pivot => _pivot;
        public float Zoom01 => _zoom;

        private void OnEnable()
        {
            view.Rebuilt += OnRebuilt;
            input.RecenterRequested += Recenter;
            input.FocusRequested += FocusSelected;
        }

        private void OnDisable()
        {
            view.Rebuilt -= OnRebuilt;
            input.RecenterRequested -= Recenter;
            input.FocusRequested -= FocusSelected;
        }

        /// <summary>Shows the whole board from the starting side.</summary>
        public void Recenter()
        {
            _framesWholeBoard = true;
            FitBoard();
            _targetYaw = Mathf.Round(_targetYaw / 360f) * 360f;
            _targetZoom = _showcase ? showcaseZoom : 0f;
        }

        public void Focus(Vector3 worldPoint, float zoom01)
        {
            _framesWholeBoard = false;
            _targetPivot = ClampToBoard(worldPoint);
            _targetZoom = Mathf.Clamp01(zoom01);
        }

        public void SetYaw(float yaw) => _targetYaw = yaw;

        /// <summary>Skips the easing, for cuts and tests.</summary>
        public void Snap()
        {
            _pivot = _targetPivot;
            _yaw = _targetYaw;
            FitBoard();
            if (_framesWholeBoard) _pivot = _targetPivot;
            _zoom = _targetZoom;
            Apply();
        }

        private void FocusSelected()
        {
            if (selector.Selected.HasValue) Focus(view.WorldCenter(selector.Selected.Value, 0f), 0.65f);
            else Recenter();
        }

        private void OnRebuilt()
        {
            Recenter();
            Snap();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            ReadInput(dt);
            if (_showcase && !Calm)
            {
                _showcaseTime += Mathf.Min(dt, 0.1f);
                _targetYaw = showcaseSwing * Mathf.Sin(_showcaseTime * 2f * Mathf.PI / showcasePeriod);
            }
            float k = 1f - Mathf.Exp(-sharpness * dt);
            _pivot = Vector3.Lerp(_pivot, _targetPivot, k);
            _yaw = Mathf.Lerp(_yaw, _targetYaw, k);
            if (Mathf.Abs(_yaw - _fittedYaw) > 0.25f) FitBoard();
            _zoom = Mathf.Lerp(_zoom, _targetZoom, k);
            Apply();
        }

        private void ReadInput(float dt)
        {
            _targetYaw += (input.Turn * turnSpeed * dt + input.TurnDrag * dragTurnSpeed) * SpeedFactor + input.Twist;
            _targetZoom = Mathf.Clamp01(_targetZoom + input.Zoom * zoomStep * SpeedFactor);

            if (input.Move != Vector2.zero)
            {
                _framesWholeBoard = false;
                Vector3 step = Quaternion.Euler(0f, _yaw, 0f) * new Vector3(input.Move.x, 0f, input.Move.y);
                _targetPivot = ClampToBoard(_targetPivot + step * (moveSpeed * SpeedFactor * Distance(_zoom) * dt));
            }
            if (input.IsPanning && TryGround(input.PreviousPointerPosition, out Vector3 from)
                                && TryGround(input.PointerPosition, out Vector3 to))
            {
                _framesWholeBoard = false;
                // The grabbed point stays under the pointer, so dragging has no easing.
                _targetPivot = ClampToBoard(_targetPivot + from - to);
                _pivot = _targetPivot;
            }
        }

        private void Apply()
        {
            float pitch = Mathf.Lerp(farPitch, nearPitch, _zoom);
            Quaternion rotation = Quaternion.Euler(pitch, _yaw, 0f);
            cinemachineCamera.transform.SetPositionAndRotation(_pivot - rotation * Vector3.forward * Distance(_zoom), rotation);
            view.SetLabelYaw(_yaw);
        }

        /// <summary>Exponential, so each zoom step feels the same at any distance.</summary>
        private float Distance(float zoom01) => _farDistance * Mathf.Pow(nearDistance / _farDistance, zoom01);

        /// <summary>
        /// Finds the closest distance, and the pivot, at which every frame point is inside the safe part of the screen for
        /// the current turn. The far side of a tilted board looks smaller, so its visual centre is not its real centre.
        /// </summary>
        private void FitBoard()
        {
            _fittedYaw = _yaw;
            float tanY = Mathf.Tan(cinemachineCamera.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
            var half = new Vector2(tanY * outputCamera.aspect, tanY);
            // The usable part of the screen, measured on a plane one metre from the camera.
            Vector2 low = Vector2.Scale(_openArea.min + Vector2.one * margin, half * 2f) - half;
            Vector2 high = Vector2.Scale(_openArea.max - Vector2.one * margin, half * 2f) - half;
            Vector3 pivot = view.LandBounds.center;
            float near = nearDistance, far = 200f;
            for (int i = 0; i < 20; i++)
            {
                float middle = (near + far) * 0.5f;
                if (Fits(middle, low, high, out Vector3 candidate))
                {
                    far = middle;
                    pivot = candidate;
                }
                else near = middle;
            }
            _farDistance = far;
            if (_framesWholeBoard) _targetPivot = pivot;
        }

        private bool Fits(float distance, Vector2 areaLow, Vector2 areaHigh, out Vector3 pivot)
        {
            Quaternion toCamera = Quaternion.Inverse(Quaternion.Euler(farPitch, _yaw, 0f));
            Quaternion turn = Quaternion.Euler(0f, _yaw, 0f);
            pivot = view.LandBounds.center;
            Vector2 low = default, high = default;
            for (int pass = 0; pass < 4; pass++)
            {
                low = Vector2.positiveInfinity;
                high = Vector2.negativeInfinity;
                foreach (Vector3 point in view.FramePoints)
                {
                    Vector3 p = toCamera * (point - pivot);
                    float depth = distance + p.z;
                    if (depth <= 0.01f) return false;
                    var onScreen = new Vector2(p.x / depth, p.y / depth);
                    low = Vector2.Min(low, onScreen);
                    high = Vector2.Max(high, onScreen);
                }
                // Slide the pivot over the table until the board is centred in the usable area.
                Vector2 offset = (low + high - areaLow - areaHigh) * (0.5f * distance);
                pivot += turn * new Vector3(offset.x, 0f, offset.y / Mathf.Sin(farPitch * Mathf.Deg2Rad));
            }
            return high.x - low.x <= areaHigh.x - areaLow.x && high.y - low.y <= areaHigh.y - areaLow.y;
        }

        private Vector3 ClampToBoard(Vector3 point)
        {
            Bounds land = view.LandBounds;
            return new Vector3(Mathf.Clamp(point.x, land.min.x, land.max.x), land.center.y,
                Mathf.Clamp(point.z, land.min.z, land.max.z));
        }

        private bool TryGround(Vector2 screen, out Vector3 point)
        {
            Ray ray = outputCamera.ScreenPointToRay(screen);
            bool hit = new Plane(Vector3.up, view.LandBounds.center).Raycast(ray, out float distance);
            point = hit ? ray.GetPoint(distance) : default;
            return hit;
        }
    }
}
