using Hexoria.Core.Hex;
using UnityEngine;

namespace Hexoria.Presentation.Board
{
    /// <summary>Shows a thin frame on the hovered tile and a stronger one on the selected tile.</summary>
    public sealed class TileHighlighter : MonoBehaviour
    {
        [SerializeField] private TileSelector selector;
        [SerializeField] private BoardView view;
        [SerializeField] private Material hoverMaterial;
        [SerializeField] private Material selectedMaterial;
        [SerializeField, Min(0f)] private float lift = 0.004f;

        private Transform _hover;
        private Transform _selected;

        private void Awake()
        {
            _hover = CreateFrame("HoverFrame", hoverMaterial);
            _selected = CreateFrame("SelectedFrame", selectedMaterial);
        }

        private void OnEnable()
        {
            selector.HoverChanged += OnChanged;
            selector.SelectionChanged += OnChanged;
            Refresh();
        }

        private void OnDisable()
        {
            selector.HoverChanged -= OnChanged;
            selector.SelectionChanged -= OnChanged;
        }

        private void OnChanged(HexCoord? _) => Refresh();

        private void Refresh()
        {
            Place(_selected, selector.Selected);
            Place(_hover, selector.Hovered == selector.Selected ? null : selector.Hovered);
        }

        private void Place(Transform frame, HexCoord? hex)
        {
            frame.gameObject.SetActive(hex.HasValue);
            if (hex.HasValue) frame.position = view.WorldCenter(hex.Value, view.Theme.TileTop + lift);
        }

        private Transform CreateFrame(string objectName, Material material)
        {
            GameObject frame = Instantiate(view.Theme.HexFrame, transform);
            frame.name = objectName;
            var frameRenderer = frame.GetComponentInChildren<MeshRenderer>();
            frameRenderer.sharedMaterial = material;
            frameRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            frame.SetActive(false);
            return frame.transform;
        }
    }
}
