using System.Collections.Generic;
using Hexoria.Data;
using Hexoria.Online;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using Hexoria.Presentation.Input;
using Hexoria.Presentation.Match;
using Hexoria.Presentation.Settings;
using Hexoria.UI.Match;
using Hexoria.UI.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI.Menu
{
    public enum MenuPage
    {
        None,
        Main,
        Pause,
        Settings,
        Help
    }

    /// <summary>
    /// The main menu over the living island, and the same column as a menu during a match. It only opens and closes other parts
    /// of the interface. A match never stops for it, because others may be playing.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuHud : MonoBehaviour
    {
        /// <summary>The main menu is open: the other panels stay away.</summary>
        internal const string MainClass = "hud--menu";

        [SerializeField] private BoardSession board;
        [SerializeField] private MatchSession match;
        [SerializeField] private OnlineSession online;
        [SerializeField] private BoardInput input;
        [SerializeField] private BoardCamera rig;
        [SerializeField] private SettingsKeeper settings;
        [SerializeField] private MatchHud matchHud;
        [SerializeField] private OnlineHud onlineHud;

        private VisualElement _hud, _layer, _column, _page;
        private VisualElement[] _behind;
        private Label _title, _caption;
        private Button _openMenu, _openPause;
        private MenuPage _home = MenuPage.Main; // where a page of the menu goes back to

        public MenuPage Page { get; private set; } = MenuPage.None;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _hud = root.Q("hud");
            _layer = root.Q("menu-layer");
            _column = root.Q("menu-column");
            _page = root.Q("menu-page");
            _behind = new[] { root.Q("header"), root.Q("match-bottom"), root.Q("dialog-layer") };
            _title = root.Q<Label>("menu-title");
            _caption = root.Q<Label>("menu-caption");
            _openMenu = root.Q<Button>("open-menu");
            _openPause = root.Q<Button>("open-pause");
            Lang.Changed += OnLanguageChanged;
            TranslateBoard();
            _openMenu.clicked += ShowHome;
            _openPause.clicked += ShowPause;
            input.MenuRequested += OnMenuKey;
            match.Started += OnMatchStarted;
            match.Left += OnMatchLeft;
            online.Changed += OnOnlineChanged;
            Show(MenuPage.Main);
        }

        private void Start()
        {
            if (OnlineSession.NativeNetworkingAvailable) return;
            int language = BrowserBridge.Language;
            if (language >= 0 && (int)settings.Values.Language != language)
                settings.Change(s => s.Language = (GameLanguage)language);
            string code = Core.Online.WebInvite.Read(BrowserBridge.Url);
            OnlineStore.Seat seat = online.LastSeat;
            // The page was reloaded or closed in the middle of a match. An invitation to another room goes first.
            if (seat != null && !seat.Left && (code.Length == 0 || code == seat.Address))
            {
                Enter(PlayPlace.Online, online.Return);
                return;
            }
            if (code.Length > 0 && OnlineSession.InternetAvailable && Page == MenuPage.Main)
                Enter(PlayPlace.Online, () => onlineHud.OpenInvite(code));
        }

        private void OnDisable()
        {
            Lang.Changed -= OnLanguageChanged;
            _openMenu.clicked -= ShowHome;
            _openPause.clicked -= ShowPause;
            input.MenuRequested -= OnMenuKey;
            match.Started -= OnMatchStarted;
            match.Left -= OnMatchLeft;
            online.Changed -= OnOnlineChanged;
        }

        private void OnLanguageChanged()
        {
            BrowserBridge.TellLanguage(Lang.Pt);
            TranslateBoard();
            if (Page != MenuPage.None) Show(Page);
        }

        private void TranslateBoard()
        {
            _hud.EnableInClassList("hud--pt", Lang.Pt);
            _hud.Q<Label>("menu-version").text = Lang.T("Version ", "Versão ") + Application.version;
            _openMenu.text = online.Status == OnlineStatus.Offline ? Lang.T("Main menu", "Menu principal") : "Menu";
            _hud.Q<Label>("key-produces").text = Lang.T("Produces", "Produz");
            _hud.Q<Label>("key-roll").text = Lang.T("On a roll of", "Resultado dos dados");
            _hud.Q<Label>("key-odds").text = Lang.T("Chance per roll", "Probabilidade");
            _hud.Q<Label>("key-harbours").text = Lang.T("Harbour access", "Portos");
            _hud.Q<Label>("key-players").text = Lang.T("Players", "Jogadores");
            _hud.Q<Label>("key-seed").text = Lang.T("Map seed", "Semente");
            _hud.Q<Button>("tab-online").text = Lang.T("Multiplayer", "Multijogador");
            _hud.Q<Button>("fewer-players").tooltip = Lang.T("Smaller board", "Tabuleiro mais pequeno");
            _hud.Q<Button>("more-players").tooltip = Lang.T("Larger board", "Tabuleiro maior");
            _hud.Q<Button>("new-map").text = Lang.T("New map", "Novo mapa");
            _hud.Q<Toggle>("hide-hands").text = Lang.T("Hide hands between players", "Ocultar as mãos entre jogadas");
            _hud.Q<Button>("start-match").text = Lang.T("Start match", "Iniciar partida");
            _hud.Q<Button>("leave-match").text = Lang.T("Leave match", "Sair da partida");
            _hud.Q<Label>("controls-hint").text = Application.isMobilePlatform
                ? Lang.T("Drag to move   ·   Two fingers to zoom and turn", "Arrasta para mover   ·   Dois dedos para ampliar e rodar")
                : Lang.T(
                "Drag to move   ·   Right-drag or Q / E to turn   ·   Scroll to zoom   ·   F to focus   ·   R to reset",
                "Arrasta para mover   ·   Botão direito ou Q / E para rodar   ·   Roda do rato para ampliar   ·   F para centrar   ·   R para repor");
        }

        public void Close() => Show(MenuPage.None);

        /// <summary>The main menu changes the map behind the panels, and in a room the map belongs to the room.</summary>
        private void ShowHome() => Show(online.Status == OnlineStatus.Offline ? MenuPage.Main : MenuPage.Pause);

        private void ShowPause() => Show(MenuPage.Pause);

        /// <summary>Also raised when a lost connection is back. Someone reading the rules or the settings may go on.</summary>
        private void OnMatchStarted()
        {
            if (_home == MenuPage.Main) Close();
            else if (Page == MenuPage.Pause) ShowPause(); // now with the match in it
        }

        /// <summary>A match can end while its menu is open, for example when the host leaves.</summary>
        private void OnMatchLeft()
        {
            if (_home == MenuPage.Pause) Close();
        }

        private void OnOnlineChanged()
        {
            bool inRoom = online.Status != OnlineStatus.Offline;
            _openMenu.text = inRoom ? "Menu" : Lang.T("Main menu", "Menu principal");
            if (Page == MenuPage.None) return;
            if (_home == MenuPage.Main && inRoom || _home == MenuPage.Pause && !inRoom && !match.IsRunning) Close();
            else if (Page == MenuPage.Main) Show(MenuPage.Main); // a match to return to may have come or gone
        }

        private void OnMenuKey()
        {
            if (_hud.panel?.focusController?.focusedElement is VisualElement field && (field is TextField || field.GetFirstAncestorOfType<TextField>() != null))
            {
                field.Blur();
                return;
            }
            switch (Page)
            {
                case MenuPage.Main: return;
                case MenuPage.Pause: Close(); return;
                case MenuPage.Settings:
                case MenuPage.Help: Back(); return;
            }
            if (match.IsRunning)
            {
                if (!matchHud.CloseOwnDialog()) ShowPause();
            }
            else if (!onlineHud.Back()) ShowHome();
        }

        private void Back() => Show(_home);

        private void Show(MenuPage page)
        {
            Page = page;
            if (page == MenuPage.Main || page == MenuPage.Pause) _home = page;
            bool open = page != MenuPage.None, main = open && _home == MenuPage.Main;
            _hud.EnableInClassList(MainClass, main);
            _layer.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            _layer.EnableInClassList("menu-layer--shade", open && !main);
            _column.EnableInClassList("menu-column--wide", page == MenuPage.Settings || page == MenuPage.Help);
            rig.Showcase = main;
            foreach (VisualElement part in _behind) part.SetEnabled(!open); // or the keyboard could reach their buttons
            _page.Clear();
            if (!open)
            {
                if (_page.panel != null) (_page.panel.focusController?.focusedElement as VisualElement)?.Blur();
                return;
            }

            bool home = page == _home;
            _title.EnableInClassList("menu-title--small", !main || !home);
            _title.text = page == MenuPage.Settings ? Lang.T("Settings", "Definições") : page == MenuPage.Help ? Lang.T("How to play", "Como jogar") : "Hexoria";
            _caption.text = page == MenuPage.Main ? Lang.T("Settle the island. Trade well. Mind the raiders.", "Povoa a ilha. Faz boas trocas. Cuidado com o ladrão.")
                : page == MenuPage.Pause && match.IsOnline ? Lang.T("The match goes on while this is open.", "A partida continua enquanto o menu está aberto.") : "";
            _caption.style.display = _caption.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            switch (page)
            {
                case MenuPage.Main: BuildMain(); break;
                case MenuPage.Pause: BuildPause(); break;
                case MenuPage.Settings: SettingsPage.Build(_page, settings, Back); break;
                case MenuPage.Help: HelpPage.Build(_page, board.Catalog, Back); break;
            }
            _page.Q<Button>()?.Focus(); // the menu works with the keyboard alone
        }

        private void BuildMain()
        {
            if (online.CanReturn) Item("menu-return", Lang.T("Return to my match", "Voltar à minha partida"), () => Enter(PlayPlace.Online, online.Return));
            if (online.CanResume) Item("menu-resume", Lang.T("Resume the match I hosted", "Retomar a partida que criei"), () => Enter(PlayPlace.Online, online.ResumeMatch));
            Item("menu-solo", Lang.T("Single player", "Jogar a solo"), () => Enter(PlayPlace.Solo, null));
            if (OnlineSession.NativeNetworkingAvailable) Item("menu-phones", Lang.T("Local, with phones", "Local, com telemóveis"), () => Enter(PlayPlace.Phones, null));
            Item("menu-online", Lang.T("Multiplayer", "Multijogador"), () => Enter(PlayPlace.Online, null));
            Item("menu-help", Lang.T("How to play", "Como jogar"), () => Show(MenuPage.Help));
            Item("menu-settings", Lang.T("Settings", "Definições"), () => Show(MenuPage.Settings));
            if (OnlineSession.NativeNetworkingAvailable && !Application.isEditor) Item("menu-quit", Lang.T("Quit", "Sair"), Application.Quit);
        }

        private void BuildPause()
        {
            Item("menu-continue", Lang.T("Continue", "Continuar"), Close);
            Item("menu-help", Lang.T("How to play", "Como jogar"), () => Show(MenuPage.Help));
            Item("menu-settings", Lang.T("Settings", "Definições"), () => Show(MenuPage.Settings));
            if (!match.IsRunning) return; // in a waiting room, which has its own way out
            Item("menu-leave", Lang.T("Leave the match", "Sair da partida"), () =>
            {
                Close();
                matchHud.OpenLeave();
            });
        }

        private void Enter(PlayPlace place, System.Action then)
        {
            Close();
            onlineHud.Show(place);
            then?.Invoke();
        }

        private void Item(string itemName, string text, System.Action action)
        {
            var item = new Button(action) { name = itemName, text = text };
            item.AddToClassList("menu-item");
            _page.Add(item);
        }
    }
}
