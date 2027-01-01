#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Hexoria.Online
{
    /// <summary>
    /// What an online match asks of the web page around the game (Tools/WebShell/game.js). In the native apps, and in a page
    /// without that script, nothing of this exists and every call does nothing.
    /// </summary>
    internal static class PageLink
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern string HexoriaPageProfile();
        [DllImport("__Internal")] private static extern void HexoriaPageRoom(string code);
        [DllImport("__Internal")] private static extern void HexoriaPageFarewell(string url, string token);
        [DllImport("__Internal")] private static extern string HexoriaStoreRead(string name);
        [DllImport("__Internal")] private static extern int HexoriaStoreWrite(string name, string text);
        public const bool InBrowser = true;
        public static string Load(string name) => HexoriaStoreRead(name) ?? "";
        public static bool Keep(string name, string text) => HexoriaStoreWrite(name, text) != 0;
        private static string _profile;
        public static string Profile => _profile ??= HexoriaPageProfile() ?? "";
        public static void Room(string code) => HexoriaPageRoom(code);
        public static void Farewell(string session, string player, string token) =>
            HexoriaPageFarewell($"https://lobby.services.api.unity.com/v1/{session}/players/{player}", token);
        public static void NoFarewell() => HexoriaPageFarewell("", "");
#else
        public const bool InBrowser = false;

        /// <summary>
        /// The browser's own storage. Unity's files will not do for what a seat depends on: every tab writes back all the files
        /// it knows, which deletes what another tab has written since. Empty when there is nothing.
        /// </summary>
        public static string Load(string name) => "";

        /// <summary>Empty text removes it. False when the browser keeps nothing.</summary>
        public static bool Keep(string name, string text) => false;

        /// <summary>Two tabs of one browser share its storage. Each gets a name of its own, empty for the first.</summary>
        public static string Profile => "";

        /// <summary>Keeps the invitation in the address of the page while the player is in a room, so a reload leads back to it.</summary>
        public static void Room(string code) { }

        /// <summary>The request the page sends when it closes: this player leaves the session.</summary>
        public static void Farewell(string session, string player, string token) { }
        public static void NoFarewell() { }
#endif
    }
}
