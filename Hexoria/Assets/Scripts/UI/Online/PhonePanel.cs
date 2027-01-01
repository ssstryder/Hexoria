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

        private static string Problem(string text) => !Lang.Pt ? text : text switch
        {
            "This computer is not on a network. Connect it to the same Wi-Fi as the phones." =>
                "Este computador não está ligado à rede. Liga-o à mesma rede Wi-Fi dos telemóveis.",
            "This computer does not allow the game to invite phones." =>
                "Este computador não permite que os telemóveis se liguem ao jogo.",
            "The saved match is unreadable or belongs to a different version." =>
                "A partida guardada está danificada ou pertence a outra versão do jogo.",
            _ => text
        };

        public static void Build(VisualElement root, PhoneTable table, BoardSession board, MatchTheme theme)
        {
            if (!table.IsOpen)
            {
                Label problem = Ui.Text(Problem(table.Problem), "note", "note--warning");
                problem.name = "phone-problem";
                root.Add(problem);
                root.Add(Ui.Button("phones-retry", Lang.T("Try again", "Tentar de novo"), table.Open));
                return;
            }
            if (table.CanResume)
            {
                root.Add(Ui.Button("resume-phones", Lang.T("Resume local match", "Retomar partida local"), table.ResumeMatch, true));
                root.Add(Ui.Text(Lang.T("Scan again, use your previous name and confirm each phone on this computer.", "Lê o novo QR, usa o mesmo nome e confirma cada telemóvel no computador."), "note"));
                if (table.Problem.Length > 0) root.Add(Ui.Text(Problem(table.Problem), "note", "note--warning"));
            }
            root.Add(table.IsTest ? Ui.Text(Lang.T("Test table. Phones cannot join it.", "Mesa de teste. Os telemóveis não podem entrar."), "note", "note--warning")
                : Ui.Text(Lang.T("Scan with the phone camera, on the same Wi-Fi as this computer. This screen is the table.",
                    "Liga o telemóvel à mesma rede Wi-Fi do computador e lê o código QR com a câmara. Este ecrã é a mesa."), "note"));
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
                if (table.IsAway(i)) row.Add(Ui.Text(Lang.T("Away", "Ausente"), "member-state"));
                Button remove = Ui.Button("remove-phone-" + i, Lang.T("Remove", "Remover"), () => table.Remove(seat));
                remove.AddToClassList("member-remove");
                row.Add(remove);
                members.Add(row);
            }
            root.Add(members);
            Button map = Ui.Button("phones-new-map", Lang.T("New map", "Novo mapa"), board.NewMap);
            root.Add(map);
            string startLabel = table.Count < MatchEngine.MinPlayers ? Lang.T("Start match", "Iniciar partida")
                : Lang.T($"Start with {table.Count} players", $"Começar com {table.Count} jogadores");
            Button start = Ui.Button("start-phones", startLabel, () =>
            {
                if (!table.CanResume)
                {
                    table.StartMatch();
                    return;
                }
                root.Clear();
                root.Add(Ui.Text(Lang.T("Replace the saved local match? Its progress will be lost.", "Queres substituir a partida local guardada? Vais perder o progresso."), "note", "note--warning"));
                root.Add(Ui.Button("cancel-replace", Lang.T("Keep saved match", "Manter a partida guardada"), () =>
                {
                    root.Clear();
                    Build(root, table, board, theme);
                }, true));
                root.Add(Ui.Button("replace-phones", Lang.T("Replace and start", "Substituir e começar"), table.StartMatch));
            }, !table.CanResume);
            start.SetEnabled(table.CanStart);
            root.Add(start);
            if (table.Count < MatchEngine.MinPlayers) root.Add(Ui.Text(table.Count == 0 ? Lang.T("Nobody has joined yet.", "Ainda ninguém entrou.") : Lang.T("Waiting for another player.", "À espera de mais um jogador."), "note"));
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
