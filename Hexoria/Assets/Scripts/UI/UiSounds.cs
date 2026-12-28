using Hexoria.Data;
using Hexoria.Presentation.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI
{
    /// <summary>One quiet click for every button and switch, wherever it is, by mouse or by keyboard.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class UiSounds : MonoBehaviour
    {
        [SerializeField] private SoundPlayer player;

        private VisualElement _root;

        private void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement;
            // On the way down, because pressing a button often removes it before the event comes back up.
            _root.RegisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
            _root.RegisterCallback<NavigationSubmitEvent>(OnSubmit, TrickleDown.TrickleDown);
        }

        private void OnDisable()
        {
            _root.UnregisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
            _root.UnregisterCallback<NavigationSubmitEvent>(OnSubmit, TrickleDown.TrickleDown);
        }

        private void OnClick(ClickEvent e) => Sound(e.target as VisualElement);
        private void OnSubmit(NavigationSubmitEvent e) => Sound(e.target as VisualElement);

        private void Sound(VisualElement target)
        {
            if (target == null) return;
            VisualElement control = target is Button || target is Toggle ? target
                : (VisualElement)target.GetFirstAncestorOfType<Button>() ?? target.GetFirstAncestorOfType<Toggle>();
            if (control == null || !control.enabledInHierarchy) return;
            bool closes = control.name == "close-dialog" || control.name == "menu-back" || control.name == "menu-continue";
            player.Play(closes ? SoundId.Close : control.ClassListContains("menu-item") ? SoundId.Open : SoundId.Click);
        }
    }
}
