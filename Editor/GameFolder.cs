using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>A game of this machine that takes avatars from Unity.</summary>
    public sealed class SboxGame
    {
        /// <summary>The name the game gives itself.</summary>
        public string Title;

        /// <summary>The folder bundles are left in for it.</summary>
        public string ImportFolder;

        /// <summary>What s&amp;box knows the game by ("organisation.game"), null when its mark does not say.</summary>
        public string Ident;

        /// <summary>The newest bundle the game reads, 0 when its mark does not say.</summary>
        public int Format;

        /// <summary>The largest avatar other players of the game download, in megabytes. 0 when its mark does not say.</summary>
        public int MaxMegabytes;

        /// <summary>
        /// It is Facepunch's own Sandbox: the "VRChat Avatars" addon wears there a lighter file (<see cref="SandboxFile"/>),
        /// which is the avatar in the clear and goes to the players of the server.
        /// </summary>
        public bool IsSandbox;
    }

    /// <summary>
    /// The s&amp;box games of this machine that take an avatar's bundle from a folder, and what the player does with it from
    /// there (wear it, publish it) in the game.
    ///
    /// s&amp;box gives each game a data folder it can read and write: data/(organisation)/(game). A game that takes avatars
    /// makes avatars/import in it, with a game.json that holds its title. Documentation~/game-folder.md describes it.
    /// </summary>
    public static class GameFolder
    {
        private const string Import = "avatars/import";
        private const string Mark = "game.json";
        private const string PublishRequest = "publish.json";
        private const string SteamNumber = "590830";

        // Where the scripts of an addon read and write when Facepunch's Sandbox runs
        private const string SandboxFolder = "facepunch/sandbox/avatars";

        // A mark's ident ends up in a link: nothing else than the two names s&box gives
        private static readonly Regex IdentPattern = new Regex( "^[a-z0-9_-]{1,64}\\.[a-z0-9_-]{1,64}$", RegexOptions.IgnoreCase );

        [Serializable]
        private sealed class MarkFile
        {
            public string title;
            public string ident;
            public int format;
            public int maxMegabytes;
        }

        [Serializable]
        private sealed class PublishFile
        {
            public string file;
        }

        /// <summary>
        /// The games found in the Steam libraries of this machine. Facepunch's Sandbox comes last: it is there as soon as
        /// s&amp;box is, whether its player uses the addon or not.
        /// </summary>
        public static List<SboxGame> Find()
        {
            var games = new List<SboxGame>();
            foreach ( var library in Libraries() )
            {
                var data = Path.Combine( library, "steamapps", "common", "sbox", "data" );
                if ( !Directory.Exists( data ) ) continue;

                foreach ( var organisation in Folders( data ) )
                {
                    foreach ( var game in Folders( organisation ) )
                    {
                        var found = Read( game );
                        if ( found != null ) games.Add( found );
                    }
                }
            }

            games = games.OrderBy( g => g.Title, StringComparer.OrdinalIgnoreCase ).ToList();
            if ( Sandbox() is SboxGame sandbox ) games.Add( sandbox );
            return games;
        }

        /// <summary>Facepunch's Sandbox, with the folder the addon looks in. Null when s&amp;box is not installed.</summary>
        public static SboxGame Sandbox()
        {
            foreach ( var library in Libraries() )
            {
                var sbox = Path.Combine( library, "steamapps", "common", "sbox" );
                if ( Directory.Exists( sbox ) ) return Sandbox( sbox );
            }

            return null;
        }

        internal static SboxGame Sandbox( string sbox )
        {
            return new SboxGame
            {
                Title = "Sandbox (VRChat Avatars addon)",
                ImportFolder = Path.GetFullPath( Path.Combine( sbox, "data", SandboxFolder ) ),
                Ident = "facepunch.sandbox",
                IsSandbox = true,
            };
        }

        /// <summary>
        /// The game a folder belongs to: its import folder, or its data folder. Null when no game there takes avatars.
        /// </summary>
        public static SboxGame Read( string folder )
        {
            if ( string.IsNullOrEmpty( folder ) ) return null;

            foreach ( var import in new[] { Path.Combine( folder, Import ), folder } )
            {
                var mark = Path.Combine( import, Mark );
                if ( !File.Exists( mark ) ) continue;

                MarkFile said = null;
                try
                {
                    said = JsonUtility.FromJson<MarkFile>( File.ReadAllText( mark ) );
                }
                catch ( Exception )
                {
                    // It still says that this is the folder
                }

                return new SboxGame
                {
                    Title = string.IsNullOrWhiteSpace( said?.title ) ? "s&box game" : said.title.Trim(),
                    ImportFolder = Path.GetFullPath( import ),
                    Ident = said?.ident != null && IdentPattern.IsMatch( said.ident ) ? said.ident : null,
                    Format = said?.format ?? 0,
                    MaxMegabytes = said?.maxMegabytes ?? 0,
                };
            }

            return null;
        }

        /// <summary>
        /// Leaves a bundle for the game. It only appears under its name once it is whole, after its picture: the game
        /// looks at the folder while it runs.
        /// </summary>
        public static string Give( SboxGame game, string name, string bundle, byte[] picture )
        {
            var target = Path.Combine( game.ImportFolder, name + ( game.IsSandbox ? SandboxFile.Extension : ".vrcbundle" ) );
            var part = target + ".part";

            try
            {
                Directory.CreateDirectory( game.ImportFolder );
                File.Copy( bundle, part, true );
                if ( File.Exists( target ) ) File.Delete( target );
                if ( !game.IsSandbox ) SetPicture( game, name, picture );
                File.Move( part, target );
                return target;
            }
            finally
            {
                if ( File.Exists( part ) ) File.Delete( part );
            }
        }

        /// <summary>Puts another picture next to a bundle left for the game, or none.</summary>
        public static void SetPicture( SboxGame game, string name, byte[] picture )
        {
            var jpeg = Path.Combine( game.ImportFolder, name + ".jpg" );
            if ( picture != null ) File.WriteAllBytes( jpeg, picture );
            else if ( File.Exists( jpeg ) ) File.Delete( jpeg );
        }

        /// <summary>
        /// Asks the game to show an avatar left for it, on the page where the player publishes it: now if it runs, or when
        /// it starts next. Nothing is published by this.
        /// </summary>
        public static void AskToShow( SboxGame game, string name )
        {
            var target = Path.Combine( game.ImportFolder, PublishRequest );
            var part = target + ".part";
            File.WriteAllText( part, JsonUtility.ToJson( new PublishFile { file = name + ".vrcbundle" } ) );
            if ( File.Exists( target ) ) File.Delete( target );
            File.Move( part, target );
        }

        /// <summary>Whether s&amp;box is open, with this game or another.</summary>
        public static bool IsSboxRunning()
        {
            foreach ( var name in new[] { "sbox", "sbox-dev" } )
            {
                var found = System.Diagnostics.Process.GetProcessesByName( name );
                foreach ( var process in found ) process.Dispose();
                if ( found.Length > 0 ) return true;
            }

            return false;
        }

        /// <summary>
        /// The link that has Steam start s&amp;box on the game, the way the Play button of s&amp;box's site does. On s&amp;box
        /// alone when the game's mark does not give its ident.
        /// </summary>
        public static string StartLink( SboxGame game )
        {
            return "steam://run/" + SteamNumber + ( game?.Ident != null ? "//-rungame%20" + game.Ident + "/" : "" );
        }

        public static void Start( SboxGame game ) => Application.OpenURL( StartLink( game ) );

        /// <summary>Whether s&amp;box is installed in one of the Steam libraries of this machine.</summary>
        public static bool IsSboxInstalled()
        {
            return Libraries().Any( library => Directory.Exists( Path.Combine( library, "steamapps", "common", "sbox" ) ) );
        }

        private static IEnumerable<string> Folders( string path )
        {
            try
            {
                return Directory.GetDirectories( path );
            }
            catch ( Exception )
            {
                return Array.Empty<string>();
            }
        }

        // Steam's own folder, and the other disks it installs games on
        private static IEnumerable<string> Libraries()
        {
            var found = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
            foreach ( var steam in SteamFolders() )
            {
                if ( string.IsNullOrEmpty( steam ) || !Directory.Exists( steam ) ) continue;
                found.Add( Path.GetFullPath( steam ) );

                var list = Path.Combine( steam, "steamapps", "libraryfolders.vdf" );
                if ( !File.Exists( list ) ) continue;

                foreach ( Match match in Regex.Matches( File.ReadAllText( list ), "\"path\"\\s*\"([^\"]+)\"" ) )
                {
                    var path = match.Groups[1].Value.Replace( "\\\\", "\\" );
                    if ( Directory.Exists( path ) ) found.Add( Path.GetFullPath( path ) );
                }
            }

            return found;
        }

        private static IEnumerable<string> SteamFolders()
        {
#if UNITY_EDITOR_WIN
            string registered = null;
            try
            {
                registered = Microsoft.Win32.Registry.GetValue( @"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null ) as string;
            }
            catch ( Exception )
            {
                // The usual folder is tried below
            }

            yield return registered;
            yield return Path.Combine( Environment.GetFolderPath( Environment.SpecialFolder.ProgramFilesX86 ), "Steam" );
#else
            var home = Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );
            yield return Path.Combine( home, ".steam", "steam" );
            yield return Path.Combine( home, ".local", "share", "Steam" );
#endif
        }
    }
}
