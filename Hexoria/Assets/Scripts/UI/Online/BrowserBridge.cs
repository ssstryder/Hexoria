using System.Runtime.InteropServices;
using Hexoria.Data;
using UnityEngine;

namespace Hexoria.UI.Online
{
    internal static class BrowserBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern string HexoriaLocation();
        [DllImport("__Internal")] private static extern void HexoriaCopy(string text, string label);
        [DllImport("__Internal")] private static extern string HexoriaPaste(string label);
        [DllImport("__Internal")] private static extern int HexoriaPageLanguage();
        public static string Url => HexoriaLocation();
        public static int Language => HexoriaPageLanguage();
        public static void Copy(string text) => HexoriaCopy(text, Lang.T("Copy this invitation", "Copia este convite"));
        public static string Paste() => HexoriaPaste(Lang.T("Paste a room link or code", "Cola o link ou código da sala"));
#else
        public static string Url => "";
        public static int Language => -1;
        public static void Copy(string text) => GUIUtility.systemCopyBuffer = text;
        public static string Paste() => GUIUtility.systemCopyBuffer;
#endif
    }
}
