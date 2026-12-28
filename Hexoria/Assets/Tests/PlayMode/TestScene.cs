using System.IO;
using Hexoria.Presentation.Settings;
using Hexoria.UI.Menu;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.Tests
{
    /// <summary>What every test of the real scene needs, whatever the player of this computer prefers.</summary>
    internal static class TestScene
    {
        public static string SettingsFile => Path.Combine(Application.temporaryCachePath, "settings-test.json");

        /// <summary>The usual settings in a file of the tests, so the player's own file is neither used nor changed.</summary>
        public static SettingsKeeper UsualSettings()
        {
            File.Delete(SettingsFile);
            var keeper = Object.FindAnyObjectByType<SettingsKeeper>();
            keeper.UseFile(SettingsFile);
            return keeper;
        }

        public static void PastTheMenu()
        {
            UsualSettings();
            Object.FindAnyObjectByType<MenuHud>().Close();
        }

        public static void Press(VisualElement hud, string name)
        {
            var button = hud.Q<Button>(name);
            Assert.That(button, Is.Not.Null, $"no button '{name}'");
            Assert.That(button.enabledInHierarchy, Is.True, $"'{name}' is disabled");
            using NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }
    }
}
