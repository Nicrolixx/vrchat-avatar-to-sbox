using System;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>A version of the exporter as the public listing gives it.</summary>
    internal sealed class Release
    {
        public string Version;

        /// <summary>Its .zip, always one of this repository's releases.</summary>
        public string Url;

        /// <summary>What the .zip's SHA-256 has to be, in lower case.</summary>
        public string Sha256;
    }

    /// <summary>
    /// Whether a newer exporter is out. Unity reads the public package listing once a day by itself, when it starts or when
    /// the window opens, and says so once for each version. Nothing is sent, without an answer nothing is said, and nothing
    /// is installed before the person presses a button: <see cref="Updater"/> does that.
    /// </summary>
    internal static class UpdateCheck
    {
        public const string Page = "https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases";

        private const string AutomaticPref = "VRChatToSbox.Update.Automatic";
        private const string LatestPref = "VRChatToSbox.Update.Latest";
        private const string LookedPref = "VRChatToSbox.Update.Looked";
        private const string OfferedPref = "VRChatToSbox.Update.Offered.";

        private const string LookMenu = "Tools/VRChat to s&box/Look for updates";
        private const string AutomaticMenu = "Tools/VRChat to s&box/Look for updates every day";

        /// <summary>Where the listing is: the one the Creator Companion reads, then its copy in the newest release.</summary>
        internal static string[] Listings =
        {
            "https://nicrolixx.github.io/vrchat-avatar-to-sbox/index.json",
            "https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases/latest/download/index.json",
        };

        /// <summary>A version's .zip is only ever taken from here.</summary>
        internal static string Downloads = "https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases/download/";

        /// <summary>
        /// Title, words, then the buttons for yes, no and something else, the last two empty when there is none. Gives 0, 1
        /// or 2. A test answers by itself.
        /// </summary>
        internal static Func<string, string, string, string, string, int> Ask = ( title, text, yes, no, other ) =>
            other != "" ? EditorUtility.DisplayDialogComplex( title, text, yes, no, other ) : EditorUtility.DisplayDialog( title, text, yes, no ) ? 0 : 1;

        private static bool running;

        /// <summary>The listing was read.</summary>
        public static event Action Changed;

        public static string Installed => AvatarExporter.Version;

        /// <summary>The version that is out when it is newer than this one, or null.</summary>
        public static string Newer
        {
            get
            {
                var latest = EditorPrefs.GetString( LatestPref, "" );
                return IsNewer( latest, Installed ) ? latest : null;
            }
        }

        public static bool Automatic
        {
            get => EditorPrefs.GetBool( AutomaticPref, true );
            set => EditorPrefs.SetBool( AutomaticPref, value );
        }

        private static bool Busy => EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || Updater.Running;

        // What this project was told about: another one on this computer may have another version
        private static string OfferedHere => OfferedPref + Hash128.Compute( Application.dataPath );

        public static void OpenPage() => Application.OpenURL( Page );

        internal static bool IsNewer( string version, string than )
        {
            return Version.TryParse( version, out var found ) && Version.TryParse( than, out var other ) && found > other;
        }

        // ------------------------------------------------------------------------------------------------------------

        // Each time Unity loads the editor's code, its start included
        [InitializeOnLoadMethod]
        private static void AtLoad()
        {
            // Not delayCall: Unity was seen to keep it waiting as long as its window has not been used
            if ( !Application.isBatchMode ) EditorApplication.update += AtFirstUpdate;
        }

        private static void AtFirstUpdate()
        {
            EditorApplication.update -= AtFirstUpdate;
            Offer();
            Look();
        }

        [MenuItem( LookMenu, false, 21 )]
        private static void LookNow() => Read( true );

        [MenuItem( AutomaticMenu, false, 22 )]
        private static void SwitchAutomatic() => Automatic = !Automatic;

        [MenuItem( AutomaticMenu, true )]
        private static bool ShowAutomatic()
        {
            Menu.SetChecked( AutomaticMenu, Automatic );
            return true;
        }

        private static string Today => DateTime.UtcNow.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture );

        /// <summary>Looks, unless it was done today or the person does not want it.</summary>
        public static void Look()
        {
            if ( Automatic && !Application.isBatchMode && EditorPrefs.GetString( LookedPref, "" ) != Today ) Read( false );
        }

        // Asked for, it says what it found whatever that is
        internal static void Read( bool asked )
        {
            if ( running ) return;

            running = true;
            Updater.ReadListing( ( listing, _ ) =>
            {
                // Only now: Unity loading the editor's code again in the middle would have cut it short
                running = false;
                EditorPrefs.SetString( LookedPref, Today );
                var latest = Latest( listing );
                if ( latest != null )
                {
                    EditorPrefs.SetString( LatestPref, latest );
                    Changed?.Invoke();
                }

                if ( !asked ) Offer();
                else if ( latest == null ) Say( Texts.Get( "update.no_answer" ) );
                else if ( Newer == null ) Say( Texts.Get( "update.none", Installed ) );
                else AskToUpdate();
            } );
        }

        private static void Say( string text ) => Ask( "VRChat to s&box", text, "OK", "", "" );

        // Once for each version, in each project, and never in the middle of something
        private static void Offer()
        {
            EditorApplication.update -= Offer;
            if ( !Automatic || !( Newer is string newer ) || EditorPrefs.GetString( OfferedHere, "" ) == newer ) return;

            // Later then: Unity often still reads files when it has just started
            if ( Busy ) EditorApplication.update += Offer;
            else AskToUpdate();
        }

        private static void AskToUpdate()
        {
            var newer = Newer;
            EditorPrefs.SetString( OfferedHere, newer );
            if ( Updater.Where().Kind == InstallKind.Other )
            {
                if ( Ask( "VRChat to s&box", Texts.Get( "update.out_by_hand", newer, Installed ), Texts.Get( "update.page" ), Texts.Get( "update.later" ), "" ) == 0 ) OpenPage();
                return;
            }

            switch ( Ask( "VRChat to s&box", Texts.Get( "update.out", newer, Installed ), Texts.Get( "update.now" ), Texts.Get( "update.later" ), Texts.Get( "update.news" ) ) )
            {
                case 0: Updater.Start(); break;
                case 2: OpenPage(); break;
            }
        }

        // ------------------------------------------------------------------------------------------------------------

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

        /// <summary>
        /// The highest version of a listing with its .zip and what that has to be. Null when the listing does not say it all,
        /// or sends somewhere else than to this repository's releases.
        /// </summary>
        internal static Release LatestRelease( string listing )
        {
            var version = Latest( listing );
            if ( version == null ) return null;

            var entry = ObjectAt( listing, Regex.Match( listing, "\"" + Regex.Escape( version ) + "\"\\s*:\\s*\\{" ) );
            if ( entry == null ) return null;

            var url = Regex.Match( entry, "\"url\"\\s*:\\s*\"(" + Regex.Escape( Downloads ) + "v" + Regex.Escape( version ) + "/[A-Za-z0-9._-]+\\.zip)\"" );
            var sha = Regex.Match( entry, "\"zipSHA256\"\\s*:\\s*\"([0-9a-fA-F]{64})\"" );
            if ( !url.Success || !sha.Success ) return null;
            return new Release { Version = version, Url = url.Groups[1].Value, Sha256 = sha.Groups[1].Value.ToLowerInvariant() };
        }

        // The text of the JSON object whose opening brace a match ends on
        private static string ObjectAt( string json, Match start )
        {
            if ( !start.Success ) return null;

            var from = start.Index + start.Length - 1;
            var depth = 0;
            var quoted = false;
            for ( var i = from; i < json.Length; i++ )
            {
                var c = json[i];
                if ( quoted )
                {
                    if ( c == '\\' ) i++;
                    else if ( c == '"' ) quoted = false;
                }
                else if ( c == '"' ) quoted = true;
                else if ( c == '{' ) depth++;
                else if ( c == '}' && --depth == 0 ) return json.Substring( from, i + 1 - from );
            }

            return null;
        }
    }
}
