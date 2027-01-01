using System;
using Hexoria.Core.Match;
using Hexoria.Data;
using Hexoria.Online;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>Small builders for interface elements that depend on match content.</summary>
    internal static class Ui
    {
        public static VisualElement Box(params string[] classes)
        {
            var box = new VisualElement();
            foreach (string c in classes) box.AddToClassList(c);
            return box;
        }

        public static Label Text(string text, params string[] classes)
        {
            var label = new Label(text) { enableRichText = false }; // may hold a name that a player typed
            foreach (string c in classes) label.AddToClassList(c);
            return label;
        }

        public static Label ReconnectCountdown(OnlineSession online)
        {
            Label label = Text("", "body");
            void Refresh()
            {
                int seconds = online.ReconnectSeconds;
                string time = $"{seconds / 60}:{seconds % 60:00}";
                label.text = Lang.T($"Retrying for up to {time}", $"A tentar novamente durante mais {time}");
            }
            Refresh();
            label.schedule.Execute(Refresh).Every(500);
            return label;
        }

        public static Button Button(string name, string text, Action action, bool primary = false)
        {
            var button = new Button(action) { name = name, text = text, enableRichText = false };
            button.AddToClassList(primary ? "primary" : "secondary");
            return button;
        }

        public static VisualElement Row(params VisualElement[] children)
        {
            VisualElement row = Box("dialog-row");
            foreach (VisualElement child in children) row.Add(child);
            return row;
        }

        public static VisualElement Swatch(UnityEngine.Color color)
        {
            VisualElement swatch = Box("swatch");
            swatch.style.backgroundColor = color;
            return swatch;
        }

        public static VisualElement Picture(UnityEngine.Texture2D picture, params string[] classes)
        {
            VisualElement box = Box(classes);
            box.pickingMode = PickingMode.Ignore;
            box.style.backgroundImage = picture;
            return box;
        }

        /// <summary>A cost as a row of resource symbols, one for each card to pay.</summary>
        public static VisualElement Cost(Bundle cost, ContentCatalog catalog)
        {
            VisualElement row = Box("cost");
            row.pickingMode = PickingMode.Ignore;
            for (int r = 0; r < catalog.Resources.Count; r++)
                for (int i = 0; i < cost[r]; i++) row.Add(Picture(catalog.Resources[r].Icon, "cost-icon"));
            return row;
        }

        /// <summary>The cards of one side of a trade, each kind once with its number.</summary>
        public static VisualElement Cards(Bundle bundle, ContentCatalog catalog)
        {
            VisualElement row = Box("card-row");
            for (int r = 0; r < catalog.Resources.Count; r++)
            {
                if (bundle[r] == 0) continue;
                CardFace face = CardFace.Of(catalog.Resources[r], CardFace.Small);
                face.AddBadge(bundle[r].ToString());
                row.Add(face);
            }
            return row;
        }

        public static string Describe(this Bundle bundle, ContentCatalog catalog)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (int r = 0; r < catalog.Resources.Count; r++)
                if (bundle[r] > 0) parts.Add($"{bundle[r]} {Lang.Name(catalog.Resources[r].DisplayName).ToLowerInvariant()}");
            return parts.Count == 0 ? Lang.T("nothing", "nada") : string.Join(", ", parts);
        }
    }
}
