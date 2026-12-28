using System;
using Hexoria.Core.Match;
using Hexoria.Core.Online;
using Hexoria.Online;
using Hexoria.Online.Phones;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using Hexoria.UI.Match;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI.Online
{
    /// <summary>Where a match is played.</summary>
    public enum PlayPlace
    {
        /// <summary>All hands on this one screen. No button leads here: only tests and recordings play this way.</summary>
        Practice,

        /// <summary>Local: this screen is the table and everyone plays from their phone.</summary>
        Phones,

        /// <summary>Multiplayer: everyone at their own computer.</summary>
        Online
    }

    /// <summary>
    /// The sides of the map panel: phones around this screen, finding a room online, and the waiting rooms. It shows what the session knows and passes
    /// on what the player asks for.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class OnlineHud : MonoBehaviour
    {
        private const string TabOn = "tab--on";

        [SerializeField] private BoardSession board;
        [SerializeField] private OnlineSession online;
        [SerializeField] private PhoneTable phones;
        [SerializeField] private PieceView pieces;

        private VisualElement _practice, _root;
        private Button _phoneTab, _onlineTab;
        private string _name, _address = "", _code = "";
        private PlayPlace _place;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _practice = root.Q("practice-setup");
            _root = root.Q("online-setup");
            _phoneTab = root.Q<Button>("tab-phones");
            _onlineTab = root.Q<Button>("tab-online");
            _phoneTab.clicked += OpenPhones;
            _onlineTab.clicked += OpenOnline;
            online.Changed += Refresh;
            phones.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            _phoneTab.clicked -= OpenPhones;
            _onlineTab.clicked -= OpenOnline;
            online.Changed -= Refresh;
            phones.Changed -= Refresh;
        }

        private void OpenPhones() => Show(PlayPlace.Phones);
        private void OpenOnline() => Show(PlayPlace.Online);

        /// <summary>Opens one side of the panel. Phones can only join while theirs is open.</summary>
        internal void Show(PlayPlace place)
        {
            _place = place;
            if (place == PlayPlace.Phones) phones.Open();
            else phones.Close();
            Refresh();
        }

        private void Refresh()
        {
            bool busy = online.Status != OnlineStatus.Offline;
            if (busy) _place = PlayPlace.Online;
            _phoneTab.SetEnabled(!busy); // the map belongs to the room while the player is in one
            _phoneTab.EnableInClassList(TabOn, _place == PlayPlace.Phones);
            _onlineTab.EnableInClassList(TabOn, _place == PlayPlace.Online);
            _practice.style.display = _place == PlayPlace.Practice ? DisplayStyle.Flex : DisplayStyle.None;
            _root.style.display = _place == PlayPlace.Practice ? DisplayStyle.None : DisplayStyle.Flex;

            string focused = (_root.panel?.focusController?.focusedElement as VisualElement)?.name;
            _root.Clear();
            if (_place == PlayPlace.Phones) PhonePanel.Build(_root, phones, board, pieces.Theme);
            else if (_place == PlayPlace.Online)
            {
                if (online.Status == OnlineStatus.Offline) BuildEntrance();
                else if (online.Status == OnlineStatus.InRoom) BuildRoom(online.Room);
                else BuildWaiting();
            }
            if (!string.IsNullOrEmpty(focused)) _root.Q(focused)?.Focus(); // rebuilding must not interrupt keyboard players
        }

        // --- finding a room ------------------------------------------------------------------------------------------

        private void BuildEntrance()
        {
            _name ??= online.Store.PlayerName;
            if (online.Message.Length > 0)
            {
                Label message = Ui.Text(online.Message, "note", "note--warning");
                message.name = "online-message";
                _root.Add(message);
            }
            if (online.CanReturn) Add(Action("return-to-seat", "Return to my match", online.Return, true));
            if (online.CanResume) Add(Action("resume-hosting", "Resume the match I hosted", online.ResumeMatch, !online.CanReturn));

            _root.Add(Field("online-name", "Your name", _name, RoomMember.LongestName, v => _name = v));
            Add(Action("open-room", "Open a room", () => online.OpenRoom(_name), !online.CanReturn && !online.CanResume));

            VisualElement join = Section();
            join.Add(Field("room-address", "Address of the room", _address, 21, v => _address = v,
                () => online.Join(_address, _name)));
            join.Add(Action("join-room", "Join", () => online.Join(_address, _name)));

            if (!OnlineSession.InternetAvailable) return;
            VisualElement internet = Section();
            internet.Add(Field("room-code", "Code of a room on the internet", _code, 12, v => _code = v,
                () => online.JoinInternetRoom(_code, _name)));
            internet.Add(Action("join-code", "Join with code", () => online.JoinInternetRoom(_code, _name)));
            internet.Add(Action("open-internet-room", "Open an internet room", () => online.OpenInternetRoom(_name)));
            internet.Add(Action("quick-match", "Quick match", () => online.QuickMatch(_name)));
        }

        private void BuildWaiting()
        {
            _root.Add(Ui.Text(online.Status == OnlineStatus.Reconnecting ? "The connection was lost. Trying again." : "Connecting to the room.", "note"));
            Add(Action("leave-room", "Cancel", online.Leave));
        }

        // --- the waiting room ----------------------------------------------------------------------------------------

        private void BuildRoom(RoomInfo room)
        {
            bool owner = online.IsOwner;
            if (online.Invitation.Length > 0)
            {
                _root.Add(Ui.Text(online.IsHost ? "Others join with" : "Room", "online-label"));
                Label invitation = Ui.Text(online.Invitation, "invitation");
                invitation.name = "invitation";
                _root.Add(invitation);
            }

            VisualElement members = Ui.Box("members");
            RoomMember me = null;
            for (int i = 0; i < room.Members.Count; i++)
            {
                RoomMember member = room.Members[i];
                if (member.Id == online.MemberId) me = member;
                VisualElement row = Ui.Box("member");
                row.name = "member-" + i;
                row.Add(Ui.Swatch(pieces.Theme.Teams[i].Color));
                row.Add(Ui.Text(member.Name, "member-name"));
                Label state = Ui.Text(member.Ready ? "Ready" : "Not ready", "member-state");
                state.EnableInClassList("member-state--ready", member.Ready);
                row.Add(state);
                if (owner && member != me)
                {
                    int id = member.Id;
                    Button remove = Ui.Button("remove-" + i, "Remove", () => online.Remove(id));
                    remove.AddToClassList("member-remove");
                    row.Add(remove);
                }
                members.Add(row);
            }
            _root.Add(members);

            VisualElement settings = Section();
            VisualElement map = Ui.Box("row");
            map.Add(Ui.Text("Map " + room.Seed, "key"));
            if (owner)
            {
                Button fresh = Ui.Button("room-new-map", "New map", () => online.ChangeSettings(BoardSession.RandomSeed(), room.TurnSeconds));
                fresh.AddToClassList("room-map");
                map.Add(fresh);
            }
            settings.Add(map);
            settings.Add(TurnTime(room, owner));

            bool ready = me != null && me.Ready;
            Add(Action("ready", ready ? "Not ready yet" : "I am ready", () => online.SetReady(!ready), !ready));
            if (owner)
            {
                Button start = Action("start-online", "Start match", online.StartMatch, ready);
                start.SetEnabled(room.CanStart);
                Add(start);
            }
            string note = room.Members.Count < MatchEngine.MinPlayers ? "Waiting for another player."
                : !room.CanStart ? "The match can start when everyone is ready."
                : owner ? "" : "Waiting for the host to start.";
            if (note.Length > 0) _root.Add(Ui.Text(note, "note"));
            Add(Action("leave-room", online.IsHost ? "Close the room" : "Leave the room", online.Leave));
        }

        private VisualElement TurnTime(RoomInfo room, bool owner)
        {
            int[] limits = RoomHost.TurnLimits;
            int at = Array.IndexOf(limits, room.TurnSeconds);
            VisualElement row = Ui.Box("row");
            row.Add(Ui.Text("Time per turn", "key"));
            VisualElement stepper = Ui.Box("stepper");
            Label value = Ui.Text(room.TurnSeconds == 0 ? "No limit" : room.TurnSeconds + " s", owner ? new[] { "count", "turn-time" } : new[] { "value" });
            value.name = "turn-time";
            if (owner) stepper.Add(Step("less-time", "−", at - 1));
            stepper.Add(value);
            if (owner) stepper.Add(Step("more-time", "+", at + 1));
            row.Add(stepper);
            return row;

            Button Step(string name, string text, int to)
            {
                var button = new Button(() => online.ChangeSettings(room.Seed, limits[to])) { name = name, text = text };
                button.AddToClassList("step");
                button.SetEnabled(to >= 0 && to < limits.Length);
                return button;
            }
        }

        // --- small parts ---------------------------------------------------------------------------------------------

        private void Add(VisualElement element) => _root.Add(element);

        private VisualElement Section()
        {
            VisualElement section = Ui.Box("online-section");
            _root.Add(section);
            return section;
        }

        private static Button Action(string name, string text, Action action, bool primary = false)
        {
            Button button = Ui.Button(name, text, action, primary);
            button.AddToClassList("online-setup__button");
            return button;
        }

        private static VisualElement Field(string name, string label, string value, int longest, Action<string> changed, Action submit = null)
        {
            VisualElement box = Ui.Box();
            box.Add(Ui.Text(label, "online-label"));
            var field = new TextField { name = name, value = value, maxLength = longest };
            field.AddToClassList("name-field");
            field.AddToClassList("online-field");
            field.RegisterValueChangedCallback(change => changed(change.newValue));
            if (submit != null)
                field.RegisterCallback<KeyDownEvent>(key =>
                {
                    if (key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter) field.schedule.Execute(submit);
                }, TrickleDown.TrickleDown);
            box.Add(field);
            return box;
        }
    }
}
