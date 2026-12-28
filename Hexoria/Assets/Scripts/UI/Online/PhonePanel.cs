using Hexoria.Core.Match;
using Hexoria.Core.Util;
using Hexoria.Data;
using Hexoria.Online.Phones;
using Hexoria.Presentation.Board;
using Hexoria.UI.Match;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI.Online
{
    /// <summary>The waiting room for phones: a code to scan, who sits at the table, and the button to start.</summary>
    internal static class PhonePanel
    {
        private const int QuietBorder = 4; // modules; readers need it

        public static void Build(VisualElement root, PhoneTable table, BoardSession board, MatchTheme theme)
        {
            if (!table.IsOpen)
            {
                Label problem = Ui.Text(table.Problem, "note", "note--warning");
                problem.name = "phone-problem";
                root.Add(problem);
                root.Add(Ui.Button("phones-retry", "Try again", table.Open));
                return;
            }
            root.Add(table.IsTest ? Ui.Text("Test table. Phones cannot join it.", "note", "note--warning")
                : Ui.Text("Scan with the phone camera, on the same Wi-Fi as this computer. This screen is the table.", "note"));
            root.Add(Code(table.Address, "phone-code"));
            Label address = Ui.Text(table.Address, "phone-address");
            address.name = "phone-address";
            root.Add(address);

            VisualElement members = Ui.Box("members");
            for (int i = 0; i < table.Count; i++)
            {
                int seat = i;
                VisualElement row = Ui.Box("member");
                row.name = "phone-" + i;
                row.Add(Ui.Swatch(theme.Teams[i].Color));
                row.Add(Ui.Text(table.NameOf(i), "member-name"));
                if (table.IsAway(i)) row.Add(Ui.Text("Away", "member-state"));
                Button remove = Ui.Button("remove-phone-" + i, "Remove", () => table.Remove(seat));
                remove.AddToClassList("member-remove");
                row.Add(remove);
                members.Add(row);
            }
            root.Add(members);
            Button map = Ui.Button("phones-new-map", "New map", board.NewMap);
            root.Add(map);
            Button start = Ui.Button("start-phones", table.Count < MatchEngine.MinPlayers ? "Start match" : $"Start with {table.Count} players", table.StartMatch, true);
            start.SetEnabled(table.CanStart);
            root.Add(start);
            if (table.Count < MatchEngine.MinPlayers) root.Add(Ui.Text(table.Count == 0 ? "Nobody has joined yet." : "Waiting for another player.", "note"));
        }

        /// <summary>A QR code. The picture goes away together with the element.</summary>
        public static VisualElement Code(string text, string name)
        {
            bool[,] dark = QrCode.Encode(text);
            int size = dark.GetLength(0), side = size + 2 * QuietBorder;
            var pixels = new Color32[side * side];
            Color32 light = new Color32(255, 255, 255, 255), ink = new Color32(20, 31, 40, 255);
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    int r = side - 1 - y - QuietBorder, c = x - QuietBorder; // textures start at the bottom
                    pixels[y * side + x] = r >= 0 && c >= 0 && r < size && c < size && dark[r, c] ? ink : light;
                }
            var picture = new Texture2D(side, side, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            picture.SetPixels32(pixels);
            picture.Apply(false, true);
            VisualElement code = Ui.Picture(picture, "qr");
            code.name = name;
            code.RegisterCallback<DetachFromPanelEvent>(_ => Object.Destroy(picture));
            return code;
        }
    }
}
