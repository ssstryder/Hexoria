using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hexoria.Presentation.Input
{
    /// <summary>
    /// Turns device input into board intentions. A press that barely moves is a click; anything longer is a drag, so one
    /// button can both select and pan.
    /// </summary>
    public sealed class BoardInput : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField, Min(1f)] private float clickTolerance = 6f;

        private InputAction _point, _primary, _secondary, _zoom, _move, _turn, _focus, _recenter, _menu;
        private Vector2 _pressedAt;
        private Vector2 _lastPointer;
        private bool _pressIsOnBoard;
        private bool _turnIsOnBoard;

        public event Action<Vector2> Clicked;
        public event Action FocusRequested;
        public event Action RecenterRequested;

        /// <summary>The menu key. It works at any time, also while the board does not listen to the keyboard.</summary>
        public event Action MenuRequested;

        /// <summary>Set by the UI: true when a screen position is covered by a panel.</summary>
        public Func<Vector2, bool> PointerBlocked { get; set; }

        /// <summary>Set by the UI: true while a text field has the keyboard.</summary>
        public Func<bool> KeyboardBlocked { get; set; }

        public Vector2 PointerPosition { get; private set; }
        public Vector2 PreviousPointerPosition { get; private set; }
        public bool PointerOverBoard { get; private set; }
        public bool IsPanning { get; private set; }
        public float TurnDrag { get; private set; }
        public float Zoom { get; private set; }
        public Vector2 Move { get; private set; }
        public float Turn { get; private set; }

        private void Awake()
        {
            InputActionMap map = actions.FindActionMap("Board", true);
            _point = map.FindAction("Point", true);
            _primary = map.FindAction("Primary", true);
            _secondary = map.FindAction("Secondary", true);
            _zoom = map.FindAction("Zoom", true);
            _move = map.FindAction("Move", true);
            _turn = map.FindAction("Turn", true);
            _focus = map.FindAction("Focus", true);
            _recenter = map.FindAction("Recenter", true);
            _menu = map.FindAction("Menu", true);
        }

        private void OnEnable() => actions.FindActionMap("Board", true).Enable();

        private void OnDisable()
        {
            actions.FindActionMap("Board", true).Disable();
            IsPanning = _pressIsOnBoard = _turnIsOnBoard = false;
            Move = Vector2.zero;
            Turn = TurnDrag = Zoom = 0f;
        }

        private void Update()
        {
            PreviousPointerPosition = _lastPointer;
            PointerPosition = _lastPointer = _point.ReadValue<Vector2>();
            bool insideWindow = PointerPosition.x >= 0 && PointerPosition.y >= 0
                                && PointerPosition.x < Screen.width && PointerPosition.y < Screen.height;
            PointerOverBoard = insideWindow && !(PointerBlocked?.Invoke(PointerPosition) ?? false);

            ReadPrimary();
            ReadSecondary();
            // Wheel units differ by platform and device, so only a bounded amount per frame is used.
            Zoom = PointerOverBoard ? Mathf.Clamp(_zoom.ReadValue<float>(), -1f, 1f) : 0f;
            ReadKeyboard();
        }

        private void ReadPrimary()
        {
            if (_primary.WasPressedThisFrame())
            {
                _pressIsOnBoard = PointerOverBoard;
                _pressedAt = PointerPosition;
            }
            if (_pressIsOnBoard && _primary.IsPressed() && !IsPanning)
                IsPanning = (PointerPosition - _pressedAt).sqrMagnitude > clickTolerance * clickTolerance;
            if (!_primary.WasReleasedThisFrame()) return;

            bool click = _pressIsOnBoard && !IsPanning;
            _pressIsOnBoard = IsPanning = false;
            if (click) Clicked?.Invoke(PointerPosition);
        }

        private void ReadSecondary()
        {
            if (_secondary.WasPressedThisFrame()) _turnIsOnBoard = PointerOverBoard;
            if (!_secondary.IsPressed()) _turnIsOnBoard = false;
            TurnDrag = _turnIsOnBoard ? PointerPosition.x - PreviousPointerPosition.x : 0f;
        }

        private void ReadKeyboard()
        {
            if (_menu.WasPressedThisFrame()) MenuRequested?.Invoke();
            bool blocked = KeyboardBlocked?.Invoke() ?? false;
            Move = blocked ? Vector2.zero : _move.ReadValue<Vector2>();
            Turn = blocked ? 0f : _turn.ReadValue<float>();
            if (blocked) return;
            if (_focus.WasPressedThisFrame()) FocusRequested?.Invoke();
            if (_recenter.WasPressedThisFrame()) RecenterRequested?.Invoke();
        }
    }
}
