using System.Collections.Generic;
using System.Globalization;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.Data;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Input;
using Hexoria.Presentation.Match;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI
{
    /// <summary>Tile details and map controls. It asks the session for changes and never edits the board.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BoardHud : MonoBehaviour
    {
        private const string HiddenClass = "tile-panel--hidden";
        private const string WarningClass = "note--warning";

        [SerializeField] private BoardSession session;
        [SerializeField] private TileSelector selector;
        [SerializeField] private BoardInput input;
        [SerializeField] private MatchPresenter presenter;
        [SerializeField] private MatchSession match;

        private VisualElement _root, _tilePanel, _swatch, _facts, _harborRow, _menu;
        private Label _mapName, _tileName, _description, _resource, _number, _odds, _harbors, _playerCount, _note;
        private Button _fewer, _more, _newMap;
        private TextField _seed;

        private void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement;
            _tilePanel = _root.Q("tile-panel");
            _swatch = _root.Q("tile-swatch");
            _menu = _root.Q("menu-layer");
            _facts = _root.Q("tile-facts");
            _harborRow = _root.Q("tile-harbor-row");
            _mapName = _root.Q<Label>("map-name");
            _tileName = _root.Q<Label>("tile-name");
            _description = _root.Q<Label>("tile-description");
            _resource = _root.Q<Label>("tile-resource");
            _number = _root.Q<Label>("tile-number");
            _odds = _root.Q<Label>("tile-odds");
            _harbors = _root.Q<Label>("tile-harbors");
            _playerCount = _root.Q<Label>("player-count");
            _note = _root.Q<Label>("map-note");
            _fewer = _root.Q<Button>("fewer-players");
            _more = _root.Q<Button>("more-players");
            _newMap = _root.Q<Button>("new-map");
            _seed = _root.Q<TextField>("seed");

            _fewer.clicked += OnFewer;
            _more.clicked += OnMore;
            _newMap.clicked += session.NewMap;
            _seed.isDelayed = true; // reports a change on Enter or when focus leaves, not on every key
            _seed.RegisterValueChangedCallback(OnSeedEntered);
            _seed.RegisterCallback<KeyDownEvent>(OnSeedKey, TrickleDown.TrickleDown);
            session.BoardChanged += ShowMap;
            Lang.Changed += RefreshLanguage;
            presenter.Presented += OnMatchChanged;
            presenter.Restarted += ShowTile;
            selector.HoverChanged += OnTileChanged;
            selector.SelectionChanged += OnTileChanged;
            input.PointerBlocked = IsOverPanel;
            input.KeyboardBlocked = () => IsTyping() || _menu.resolvedStyle.display != DisplayStyle.None;

            RefreshLanguage();
        }

        private void OnDisable()
        {
            _fewer.clicked -= OnFewer;
            _more.clicked -= OnMore;
            _newMap.clicked -= session.NewMap;
            _seed.UnregisterValueChangedCallback(OnSeedEntered);
            _seed.UnregisterCallback<KeyDownEvent>(OnSeedKey, TrickleDown.TrickleDown);
            session.BoardChanged -= ShowMap;
            Lang.Changed -= RefreshLanguage;
            presenter.Presented -= OnMatchChanged;
            presenter.Restarted -= ShowTile;
            selector.HoverChanged -= OnTileChanged;
            selector.SelectionChanged -= OnTileChanged;
            input.PointerBlocked = null;
            input.KeyboardBlocked = null;
        }

        private void OnFewer() => ChangePlayers(-1);
        private void OnMore() => ChangePlayers(1);
        private void ChangePlayers(int by) => session.Load(session.FindPreset(session.Preset.PlayerCount + by), (uint)session.Board.Seed);

        /// <summary>Enter hands the keyboard back to the camera. The delayed field commits its value as it loses focus.</summary>
        private void OnSeedKey(KeyDownEvent key)
        {
            if (key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter) _seed.schedule.Execute(_seed.Blur);
        }

        private void OnSeedEntered(ChangeEvent<string> change)
        {
            string text = change.newValue.Trim();
            if (uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out uint seed))
            {
                if (seed != session.Board.Seed) session.Load(session.Preset, seed);
                else ShowMap();
                return;
            }
            _seed.SetValueWithoutNotify(SeedText());
            ShowNote(Lang.T($"A seed is a whole number up to {uint.MaxValue}.", $"A semente é um número inteiro entre 0 e {uint.MaxValue}."), true);
        }

        private void RefreshLanguage()
        {
            if (session.Board != null) ShowMap();
            ShowTile();
        }

        private void ShowMap()
        {
            int players = session.Preset.PlayerCount;
            _mapName.text = $"{Lang.Name(session.Preset.DisplayName)}, {session.Board.Tiles.Count} " + Lang.T("regions", "regiões");
            _playerCount.text = players.ToString(CultureInfo.InvariantCulture);
            _fewer.SetEnabled(HasPreset(players - 1));
            _more.SetEnabled(HasPreset(players + 1));
            _seed.SetValueWithoutNotify(SeedText());
            if (session.Fairness.IsFair) ShowNote(Lang.T("Balanced map. Share the seed to play the same one.",
                "Mapa equilibrado. Partilha a semente para jogar no mesmo mapa."), false);
            else ShowNote(Lang.T("This seed is less balanced than usual.", "Esta semente dá um mapa menos equilibrado do que o habitual."), true);
        }

        private string SeedText() => session.Board.Seed.ToString(CultureInfo.InvariantCulture);

        private void ShowNote(string text, bool warning)
        {
            _note.text = text;
            _note.EnableInClassList(WarningClass, warning);
        }

        private bool HasPreset(int players)
        {
            foreach (BoardPreset preset in session.Catalog.BoardPresets)
                if (preset.PlayerCount == players) return true;
            return false;
        }

        private void OnTileChanged(HexCoord? _) => ShowTile();
        private void OnMatchChanged(IReadOnlyList<MatchEvent> _) => ShowTile();

        private void ShowTile()
        {
            // A selected tile stays on show; hovering previews others only while nothing is selected.
            HexCoord? hex = selector.Selected ?? selector.Hovered;
            _tilePanel.EnableInClassList(HiddenClass, !hex.HasValue);
            // A hover preview must not catch the pointer: it could cover the hovered tile, hide itself and flicker.
            PickingMode picking = selector.Selected.HasValue ? PickingMode.Position : PickingMode.Ignore;
            _tilePanel.pickingMode = picking;
            _tilePanel.Query<VisualElement>().ForEach(element => element.pickingMode = picking);
            if (!hex.HasValue) return;

            TileInfo info = TileInfo.For(session.Board, hex.Value, session.Catalog);
            _tileName.text = Lang.Name(info.Terrain.DisplayName);
            bool raided = info.Produces && match.IsRunning && match.State.Raider == hex.Value;
            _description.text = raided ? Lang.T("The raiders are here. This region produces nothing until they leave.",
                "O ladrão está aqui. Esta região só volta a produzir quando ele sair.") : Lang.Name(info.Terrain.Description);
            // Producing tiles already have facts to show; keeping the panel short leaves more of the board visible.
            _description.style.display = info.Produces && !raided ? DisplayStyle.None : DisplayStyle.Flex;
            _swatch.style.backgroundColor = info.Terrain.Resource ? info.Terrain.Resource.Color : new Color(0.85f, 0.73f, 0.52f);
            _facts.style.display = info.Produces || info.Harbors.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < _facts.childCount; i++) _facts[i].style.display = info.Produces ? DisplayStyle.Flex : DisplayStyle.None;
            _harborRow.style.display = info.Harbors.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _resource.text = info.Resource;
            _number.text = info.Number;
            _odds.text = info.Odds;
            _harbors.text = info.Harbors.Replace(" ", "\u00a0").Replace(",\u00a0", ", "); // a line may only break between harbours
        }

        private bool IsOverPanel(Vector2 screen)
        {
            IPanel panel = _root.panel;
            if (panel == null) return false;
            // Screen space starts at the bottom left, panel space at the top left.
            Vector2 position = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            return panel.Pick(position) != null;
        }

        private bool IsTyping() => _root.panel?.focusController?.focusedElement is VisualElement e
                                   && (e is TextField || e.GetFirstAncestorOfType<TextField>() != null);
    }
}
