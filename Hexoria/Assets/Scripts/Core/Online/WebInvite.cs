using System;

namespace Hexoria.Core.Online
{
    // Only public Relay room codes belong in browser links, never IPs or seat recovery tokens.
    public static class WebInvite
    {
        private const string Prefix = "#room=";

        private static bool Valid(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length > 12) return false;
            foreach (char c in code)
                if (!(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9')) return false;
            return true;
        }

        private static bool Page(string url, out Uri uri) =>
            Uri.TryCreate(url, UriKind.Absolute, out uri) && uri.UserInfo.Length == 0 &&
            (uri.Scheme == "https" || (uri.Scheme == "http" && uri.IsLoopback));

        public static string Create(string page, string code) =>
            Valid(code) && Page(page, out Uri uri) ? uri.GetLeftPart(UriPartial.Path) + Prefix + code : "";

        public static string Read(string link)
        {
            if (!Page(link, out Uri uri) || !uri.Fragment.StartsWith(Prefix, StringComparison.Ordinal)) return "";
            string code = uri.Fragment.Substring(Prefix.Length).ToUpperInvariant();
            return Valid(code) ? code : "";
        }
    }
}
