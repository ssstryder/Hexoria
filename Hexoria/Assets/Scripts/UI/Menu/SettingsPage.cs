using System;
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

            Section(list, "Sound");
            Level(list, "volume-master", "Everything", s.Master, v => keeper.Change(x => x.Master = v));
            Level(list, "volume-music", "Music", s.Music, v => keeper.Change(x => x.Music = v));
            Level(list, "volume-effects", "Effects", s.Effects, v => keeper.Change(x => x.Effects = v));
            Level(list, "volume-ambience", "Sea and birds", s.Ambience, v => keeper.Change(x => x.Ambience = v));
            Switch(list, "silent-background", "Silent while another window is in front", s.SilentInBackground, v => keeper.Change(x => x.SilentInBackground = v));

            Section(list, "Picture");
            Choice(list, "light", "Light", new[] { "Day", "Evening" }, (int)s.Light, i => keeper.Change(x => x.Light = (LightMood)i));
            Choice(list, "quality", "Quality", new[] { "Low", "Medium", "High" }, (int)s.Quality, i => keeper.Change(x => x.Quality = (PictureQuality)i));
            Choice(list, "frame-limit", "Pictures per second", new[] { "Screen", "60", "30" }, s.FrameLimit == 60 ? 1 : s.FrameLimit == 30 ? 2 : 0,
                i => keeper.Change(x => x.FrameLimit = i == 1 ? 60 : i == 2 ? 30 : 0));
            Choice(list, "interface-size", "Size of texts and panels", new[] { "Small", "Normal", "Large" }, (int)s.Interface,
                i => keeper.Change(x => x.Interface = (InterfaceSize)i));
            // The system remembers this one, so it is not part of the settings file.
            if (!Application.isEditor && !Application.isMobilePlatform)
                Switch(list, "full-screen", "Full screen", Screen.fullScreen, ShowFullScreen);

            Section(list, "Comfort");
            var speed = new Slider(GameSettings.SlowestCamera, GameSettings.FastestCamera) { name = "camera-speed", value = s.CameraSpeed };
            Row(list, "Camera speed", Ui.Box("level")).Add(speed);
            speed.RegisterValueChangedCallback(e => keeper.Change(x => x.CameraSpeed = e.newValue));
            Switch(list, "reduce-motion", "Less motion: no swaying, flying or fireworks", s.ReduceMotion, v => keeper.Change(x => x.ReduceMotion = v));

            page.Add(Ui.Row(
                Ui.Button("settings-reset", "Usual settings", () =>
                {
                    keeper.Reset();
                    page.Clear();
                    Build(page, keeper, back);
                }),
                Ui.Button("menu-back", "Done", back, true)));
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
