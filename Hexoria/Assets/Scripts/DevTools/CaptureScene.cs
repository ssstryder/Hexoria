#if DEVELOPMENT_BUILD || UNITY_EDITOR || HEXORIA_CAPTURE
using System.IO;
using Hexoria.Presentation.Settings;
using Hexoria.UI.Menu;
using UnityEngine;

namespace Hexoria.DevTools
{
    /// <summary>What every capture starts from: the usual settings, whatever the player of this computer chose, and no menu.</summary>
    internal static class CaptureScene
    {
        public static SettingsKeeper UsualSettings()
        {
            string file = Path.Combine(Application.temporaryCachePath, "settings-capture.json");
            File.Delete(file);
            var keeper = Object.FindAnyObjectByType<SettingsKeeper>();
            keeper.UseFile(file);
            return keeper;
        }

        public static void Prepare()
        {
            UsualSettings();
            Object.FindAnyObjectByType<MenuHud>().Close();
        }
    }
}
#endif
