using System;
using Hexoria.Data;
using Hexoria.Presentation.Settings;
using Hexoria.UI.Match;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI.Menu
{
    /// <summary>The settings, as rows of one label and one control. Every change applies and is saved at once.</summary>
    internal static class SettingsPage
    {
        public static void Build(VisualElement page, SettingsKeeper keeper, Action back)
        {
            var list = new ScrollView { name = "settings-list" };
            list.AddToClassList("menu-scroll");
            page.Add(list);
            GameSettings s = keeper.Values;
            Choice(list, "language", Lang.T("Language", "Idioma"), new[] { "English", "Português (PT)" },
                (int)s.Language, i => keeper.Change(x => x.Language = (GameLanguage)i));

            Section(list, Lang.T("Sound", "Som"));
            Level(list, "volume-master", Lang.T("Everything", "Volume geral"), s.Master, v => keeper.Change(x => x.Master = v));
            Level(list, "volume-music", Lang.T("Music", "Música"), s.Music, v => keeper.Change(x => x.Music = v));
            Level(list, "volume-effects", Lang.T("Effects", "Efeitos"), s.Effects, v => keeper.Change(x => x.Effects = v));
            Level(list, "volume-ambience", Lang.T("Sea and birds", "Mar e aves"), s.Ambience, v => keeper.Change(x => x.Ambience = v));
            Switch(list, "silent-background", Lang.T("Silent while another window is in front", "Silenciar o jogo em segundo plano"), s.SilentInBackground, v => keeper.Change(x => x.SilentInBackground = v));

            Section(list, Lang.T("Picture", "Imagem"));
            Choice(list, "light", Lang.T("Light", "Iluminação"), new[] { Lang.T("Day", "Dia"), Lang.T("Evening", "Entardecer") }, (int)s.Light, i => keeper.Change(x => x.Light = (LightMood)i));
            Choice(list, "quality", Lang.T("Quality", "Qualidade"), new[] { Lang.T("Low", "Baixa"), Lang.T("Medium", "Média"), Lang.T("High", "Alta") }, (int)s.Quality, i => keeper.Change(x => x.Quality = (PictureQuality)i));
            Choice(list, "frame-limit", Lang.T("Pictures per second", "Imagens por segundo"), new[] { Lang.T("Screen", "Ecrã"), "60", "30" }, s.FrameLimit == 60 ? 1 : s.FrameLimit == 30 ? 2 : 0,
                i => keeper.Change(x => x.FrameLimit = i == 1 ? 60 : i == 2 ? 30 : 0));
            Choice(list, "interface-size", Lang.T("Size of texts and panels", "Tamanho do texto e dos painéis"), new[] { Lang.T("Small", "Pequeno"), "Normal", Lang.T("Large", "Grande") }, (int)s.Interface,
                i => keeper.Change(x => x.Interface = (InterfaceSize)i));
            // The system remembers this one, so it is not part of the settings file.
            if (!Application.isEditor && !Application.isMobilePlatform)
                Switch(list, "full-screen", Lang.T("Full screen", "Ecrã inteiro"), Screen.fullScreen, ShowFullScreen);

            Section(list, Lang.T("Comfort", "Conforto"));
            var speed = new Slider(GameSettings.SlowestCamera, GameSettings.FastestCamera) { name = "camera-speed", value = s.CameraSpeed };
            Row(list, Lang.T("Camera speed", "Velocidade da câmara"), Ui.Box("level")).Add(speed);
            speed.RegisterValueChangedCallback(e => keeper.Change(x => x.CameraSpeed = e.newValue));
            Switch(list, "reduce-motion", Lang.T("Less motion: no swaying, flying or fireworks", "Reduzir o movimento da paisagem e desativar o fogo de artifício"), s.ReduceMotion, v => keeper.Change(x => x.ReduceMotion = v));

            page.Add(Ui.Row(
                Ui.Button("settings-reset", Lang.T("Usual settings", "Repor predefinições"), () =>
                {
                    bool languageChanges = Lang.Pt;
                    keeper.Reset();
                    if (languageChanges) return; // MenuHud has already rebuilt this page.
                    page.Clear();
                    Build(page, keeper, back);
                }),
                Ui.Button("menu-back", Lang.T("Done", "Concluído"), back, true)));
        }

        private static void ShowFullScreen(bool on)
        {
            Resolution screen = Screen.currentResolution;
            if (on) Screen.SetResolution(screen.width, screen.height, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(screen.width * 3 / 4, screen.height * 3 / 4, FullScreenMode.Windowed);
        }

        private static void Section(VisualElement list, string title) => list.Add(Ui.Text(title, "menu-section"));

        private static T Row<T>(VisualElement list, string label, T control) where T : VisualElement
        {
            VisualElement row = Ui.Box("setting");
            row.Add(Ui.Text(label, "setting-name"));
            control.AddToClassList("setting-control");
            row.Add(control);
            list.Add(row);
            return control;
        }

        /// <summary>A volume from 0 to 100, with the number beside it.</summary>
        private static void Level(VisualElement list, string name, string label, float value, Action<float> changed)
        {
            VisualElement box = Row(list, label, Ui.Box("level"));
            var slider = new SliderInt(0, 100) { name = name, value = Mathf.RoundToInt(value * 100f), pageSize = 10 };
            Label number = Ui.Text(slider.value.ToString(), "level-number");
            slider.RegisterValueChangedCallback(e =>
            {
                number.text = e.newValue.ToString();
                changed(e.newValue / 100f);
            });
            box.Add(slider);
            box.Add(number);
        }

        private static void Switch(VisualElement list, string name, string label, bool value, Action<bool> changed)
        {
            var toggle = new Toggle { name = name, text = label, value = value };
            toggle.AddToClassList("partner");
            toggle.AddToClassList("setting-switch");
            toggle.RegisterValueChangedCallback(e => changed(e.newValue));
            list.Add(toggle);
        }

        private static void Choice(VisualElement list, string name, string label, string[] options, int value, Action<int> changed)
        {
            VisualElement box = Row(list, label, Ui.Box("choice"));
            box.name = name;
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                Button option = Ui.Button($"{name}-{i}", options[i], null);
                option.AddToClassList("choice-option");
                option.EnableInClassList("choice-option--on", i == value);
                option.clicked += () =>
                {
                    for (int k = 0; k < box.childCount; k++) box[k].EnableInClassList("choice-option--on", k == index);
                    changed(index);
                };
                box.Add(option);
            }
        }
    }
}
