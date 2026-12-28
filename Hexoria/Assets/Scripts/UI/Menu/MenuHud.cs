using System.Collections.Generic;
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
            root.Q<Label>("menu-version").text = "Version " + Application.version;
            _openMenu.clicked += ShowHome;
            _openPause.clicked += ShowPause;
            input.MenuRequested += OnMenuKey;
            match.Started += OnMatchStarted;
            match.Left += OnMatchLeft;
            online.Changed += OnOnlineChanged;
            Show(MenuPage.Main);
        }

        private void OnDisable()
        {
            _openMenu.clicked -= ShowHome;
            _openPause.clicked -= ShowPause;
            input.MenuRequested -= OnMenuKey;
            match.Started -= OnMatchStarted;
            match.Left -= OnMatchLeft;
            online.Changed -= OnOnlineChanged;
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
            _openMenu.text = inRoom ? "Menu" : "Main menu";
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
            else ShowHome();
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
            _title.text = page == MenuPage.Settings ? "Settings" : page == MenuPage.Help ? "How to play" : "Hexoria";
            _caption.text = page == MenuPage.Main ? "Settle the island. Trade well. Mind the raiders."
                : page == MenuPage.Pause && match.IsOnline ? "The match goes on while this is open." : "";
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
            if (online.CanReturn) Item("menu-return", "Return to my match", () => Enter(PlayPlace.Online, online.Return));
            if (online.CanResume) Item("menu-resume", "Resume the match I hosted", () => Enter(PlayPlace.Online, online.ResumeMatch));
            Item("menu-phones", "Local, with phones", () => Enter(PlayPlace.Phones, null));
            Item("menu-online", "Multiplayer", () => Enter(PlayPlace.Online, null));
            Item("menu-help", "How to play", () => Show(MenuPage.Help));
            Item("menu-settings", "Settings", () => Show(MenuPage.Settings));
            if (!Application.isEditor) Item("menu-quit", "Quit", Application.Quit);
        }

        private void BuildPause()
        {
            Item("menu-continue", "Continue", Close);
            Item("menu-help", "How to play", () => Show(MenuPage.Help));
            Item("menu-settings", "Settings", () => Show(MenuPage.Settings));
            if (!match.IsRunning) return; // in a waiting room, which has its own way out
            Item("menu-leave", "Leave the match", () =>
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
