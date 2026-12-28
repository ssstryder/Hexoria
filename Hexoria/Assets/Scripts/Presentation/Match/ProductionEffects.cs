using System;
using System.Collections;
using System.Collections.Generic;
using Hexoria.Core.Match;
using Hexoria.Presentation.Board;
using UnityEngine;

namespace Hexoria.Presentation.Match
{
    /// <summary>Resource symbols rise from the tiles that just produced, inside a frame of light.</summary>
    public sealed class ProductionEffects : MonoBehaviour
    {
        [SerializeField] private BoardSession session;
        [SerializeField] private MatchPresenter presenter;
        [SerializeField] private BoardView board;
        [SerializeField, Min(0.1f)] private float duration = 1.3f;
        [SerializeField, Min(0f)] private float rise = 0.75f;
        [SerializeField, Min(0.1f)] private float size = 3f;

        [Header("Frame around a producing tile")]
        [SerializeField] private Material frameMaterial;
        [SerializeField, Min(0.1f)] private float frameTime = 1.4f;
        [SerializeField, Min(0f)] private float frameLift = 0.006f;

        /// <summary>A symbol leaves its tile: which resource, and where.</summary>
        public event Action<int, Vector3> Gained;

        private void OnEnable()
        {
            presenter.Restarted += Clear;
            presenter.Presented += OnPresented;
        }

        private void OnDisable()
        {
            presenter.Restarted -= Clear;
            presenter.Presented -= OnPresented;
            Clear();
        }

        private void Clear()
        {
            StopAllCoroutines();
            foreach (Transform child in transform) Destroy(child.gameObject);
        }

        private void OnPresented(IReadOnlyList<MatchEvent> events)
        {
            if (presenter.Instant) return;
            var perTile = new Dictionary<Core.Hex.HexCoord, int>();
            foreach (MatchEvent e in events)
            {
                if (!(e is ResourcesProduced p)) continue;
                for (int r = 0; r < p.Gained.Length; r++)
                    for (int i = 0; i < p.Gained[r]; i++)
                    {
                        if (!perTile.TryGetValue(p.Hex, out int n)) StartCoroutine(Frame(board.WorldCenter(p.Hex, board.Theme.TileTop + frameLift)));
                        perTile[p.Hex] = n + 1;
                        StartCoroutine(Rise(r, session.Catalog.Resources[r].SymbolPrefab, board.WorldCenter(p.Hex, board.Theme.TileTop), n));
                    }
            }
        }

        private IEnumerator Rise(int resource, GameObject prefab, Vector3 from, int index)
        {
            yield return new WaitForSeconds(index * 0.12f);
            Gained?.Invoke(resource, from);
            Transform symbol = Instantiate(prefab, transform).transform;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float grow = Mathf.Min(1f, t / 0.18f) * Mathf.Min(1f, (1f - t) / 0.25f);
                symbol.localScale = Vector3.one * (size * Mathf.SmoothStep(0f, 1f, grow));
                symbol.SetPositionAndRotation(from + Vector3.up * (0.25f + rise * (1f - (1f - t) * (1f - t))),
                    Quaternion.Euler(0f, board.LabelYaw + t * 200f, 0f));
                yield return null;
            }
            Destroy(symbol.gameObject);
        }

        /// <summary>Opens from the middle of the tile to its edge, stays a moment and sinks away.</summary>
        private IEnumerator Frame(Vector3 at)
        {
            Transform frame = Instantiate(board.Theme.HexFrame, at, Quaternion.identity, transform).transform;
            var look = frame.GetComponentInChildren<MeshRenderer>();
            look.sharedMaterial = frameMaterial;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (float t = 0f; t < 1f; t += Time.deltaTime / frameTime)
            {
                frame.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.2f), 3f));
                frame.position = at + Vector3.down * (0.04f * Mathf.Clamp01((t - 0.75f) / 0.25f));
                yield return null;
            }
            Destroy(frame.gameObject);
        }
    }
}
