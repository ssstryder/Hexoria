using System;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>
    /// Shows at most one dialog. A key says what it is about, so refreshing the interface does not rebuild a dialog the player
    /// is filling in.
    /// </summary>
    internal sealed class DialogHost
    {
        private readonly VisualElement _root, _panel;

        public DialogHost(VisualElement root)
        {
            _root = root;
            _panel = root.Q("dialog");
            Close();
        }

        public string Key { get; private set; }

        /// <summary>Required by the state of the match: cannot be closed by the player.</summary>
        public bool Forced { get; private set; }
        public bool IsOpen => Key != null;
        public event Action Changed;

        /// <summary>The contents are about to go away.</summary>
        public event Action Clearing;

        public void Open(string key, bool forced, bool centered, Action<VisualElement> fill)
        {
            if (Key == key) return;
            Key = key;
            Forced = forced;
            Clearing?.Invoke();
            _panel.Clear();
            fill(_panel);
            _root.EnableInClassList("dialog-layer--center", centered);
            _root.style.display = DisplayStyle.Flex;
            Changed?.Invoke();
        }

        public void Close()
        {
            bool wasOpen = IsOpen;
            Key = null;
            Forced = false;
            Clearing?.Invoke();
            _panel.Clear();
            _root.style.display = DisplayStyle.None;
            if (wasOpen) Changed?.Invoke();
        }
    }
}
