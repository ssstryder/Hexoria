using System;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using Hexoria.Presentation.Input;
using UnityEngine;

namespace Hexoria.Presentation.Board
{
    /// <summary>
    /// Finds the land tile under the pointer and tracks hover and selection. The ray is tested against the tile models, so
    /// pointing at a mountain top picks the mountain and not the tile behind it. The grid then names the hex.
    /// </summary>
    public sealed class TileSelector : MonoBehaviour
    {
        [SerializeField] private BoardSession session;
        [SerializeField] private BoardView view;
        [SerializeField] private BoardInput input;
        [SerializeField] private Camera worldCamera;

        public event Action<HexCoord?> HoverChanged;
        public event Action<HexCoord?> SelectionChanged;

        /// <summary>False while clicks mean something else, such as placing a piece. Hovering keeps working.</summary>
        public bool ClicksSelect { get; set; } = true;

        public HexCoord? Hovered { get; private set; }
        public HexCoord? Selected { get; private set; }

        private void OnEnable()
        {
            input.Clicked += OnClicked;
            session.BoardChanged += Clear;
        }

        private void OnDisable()
        {
            input.Clicked -= OnClicked;
            session.BoardChanged -= Clear;
        }

        private void Update()
        {
            HexCoord? hovered = null;
            if (input.PointerOverBoard && !input.IsPanning && TryPick(input.PointerPosition, out HexCoord hex)) hovered = hex;
            if (hovered == Hovered) return;
            Hovered = hovered;
            HoverChanged?.Invoke(hovered);
        }

        public bool TryPick(Vector2 screenPosition, out HexCoord hex)
        {
            hex = default;
            if (session.Board == null || view.Assembly.Playing) return false;
            Ray ray = worldCamera.ScreenPointToRay(screenPosition);
            if (!Physics.Raycast(ray, out RaycastHit hit, worldCamera.farClipPlane)) return false;
            // Models never leave their hex footprint (the Blender export checks this), so the hit point identifies the hex.
            Vector3 local = view.transform.InverseTransformPoint(hit.point);
            hex = view.Layout.HexAt(local.x, local.z);
            return session.Board.Topology.Contains(hex);
        }

        public void Select(HexCoord? hex)
        {
            if (hex == Selected) return;
            if (hex.HasValue && !session.Board.Topology.Contains(hex.Value))
                throw new ArgumentException($"{hex} is not a land tile.", nameof(hex));
            Selected = hex;
            SelectionChanged?.Invoke(hex);
        }

        private void OnClicked(Vector2 position)
        {
            if (view.Assembly.Playing)
            {
                view.Assembly.Skip(); // a click skips the show
                return;
            }
            if (!ClicksSelect) return;
            // Clicking the selected tile again, or anything that is not land, clears the selection.
            bool hit = TryPick(position, out HexCoord hex);
            Select(hit && Selected != hex ? hex : (HexCoord?)null);
        }

        private void Clear()
        {
            // Both values are cleared first: listeners read them together and must never see a tile of the old board.
            Hovered = null;
            Selected = null;
            HoverChanged?.Invoke(null);
            SelectionChanged?.Invoke(null);
        }
    }
}
