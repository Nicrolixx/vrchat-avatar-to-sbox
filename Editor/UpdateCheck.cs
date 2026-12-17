using System;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace VRChatToSbox
{
    /// <summary>
    /// Whether a newer exporter is out: the public package listing is read once a day while the window is open. Nothing is
    /// sent, and without an answer nothing is said.
    /// </summary>
    internal static class UpdateCheck
    {
        public const string Page = "https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases";
        private const string Listing = "https://nicrolixx.github.io/vrchat-avatar-to-sbox/index.json";
        private const string LatestPref = "VRChatToSbox.Update.Latest";
        private const string LookedPref = "VRChatToSbox.Update.Looked";

        private static bool running;

        public static string Installed => AvatarExporter.Version;

        /// <summary>The version that is out when it is newer than this one, or null.</summary>
        public static string Newer
        {
            get
            {
                var latest = EditorPrefs.GetString( LatestPref, "" );
                return Version.TryParse( latest, out var found ) && Version.TryParse( Installed, out var installed ) && found > installed ? latest : null;
            }
        }

        public static void OpenPage() => Application.OpenURL( Page );

        /// <param name="answered">Called when the listing was read.</param>
        public static void Look( Action answered )
        {
            var today = DateTime.UtcNow.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture );
            if ( running || Application.isBatchMode || EditorPrefs.GetString( LookedPref, "" ) == today ) return;

            running = true;
            EditorPrefs.SetString( LookedPref, today );
            var request = UnityWebRequest.Get( Listing );
            request.timeout = 15;
            request.SendWebRequest().completed += _ =>
            {
                running = false;
                using ( request )
                {
                    if ( request.result != UnityWebRequest.Result.Success ) return;

                    var latest = Latest( request.downloadHandler.text );
                    if ( latest == null ) return;
                    EditorPrefs.SetString( LatestPref, latest );
                    answered?.Invoke();
                }
            };
        }

        /// <summary>The highest version a listing has. It lists this package only; trial versions ("1.0.0-beta") are passed over.</summary>
        internal static string Latest( string listing )
        {
            Version latest = null;
            foreach ( Match match in Regex.Matches( listing ?? "", "\"version\"\\s*:\\s*\"(\\d{1,5}\\.\\d{1,5}\\.\\d{1,5})\"" ) )
            {
                var version = Version.Parse( match.Groups[1].Value );
                if ( latest == null || version > latest ) latest = version;
            }

            return latest?.ToString();
        }
    }
}
