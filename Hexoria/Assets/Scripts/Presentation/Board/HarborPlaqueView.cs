using Hexoria.Core.Board;
using Hexoria.Data;
using TMPro;
using UnityEngine;

namespace Hexoria.Presentation.Board
{
    /// <summary>Sign beside a harbour: the exchange ratio, plus the 3D symbol of the resource it favours.</summary>
    public sealed class HarborPlaqueView : MonoBehaviour
    {
        [SerializeField] private TextMeshPro ratio;
        [SerializeField] private Transform symbolAnchor;
        [SerializeField] private float ratioOffsetWithSymbol = -0.1f;

        private GameObject _symbolPrefab;
        private GameObject _symbol;

        public void Show(Harbor harbor, ResourceDefinition resource)
        {
            ratio.SetText("{0}:1", harbor.Ratio);
            GameObject prefab = resource ? resource.SymbolPrefab : null;
            Vector3 position = ratio.transform.localPosition;
            position.z = prefab ? ratioOffsetWithSymbol : 0f;
            ratio.transform.localPosition = position;

            if (prefab == _symbolPrefab) return;
            if (_symbol) Destroy(_symbol);
            _symbolPrefab = prefab;
            _symbol = prefab ? Instantiate(prefab, symbolAnchor) : null;
        }
    }
}
