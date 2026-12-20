using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.Networking;

namespace VRChatToSbox
{
    internal enum InstallKind
    {
        /// <summary>A folder of the project's Assets: the .unitypackage.</summary>
        Assets,

        /// <summary>A folder of the project's Packages: the Creator Companion.</summary>
        Package,

        /// <summary>Someone's working copy, or a package Unity keeps up to date itself: it is not touched.</summary>
        Other,
    }

    internal struct Install
    {
        public InstallKind Kind;
        public string Folder;
    }

    /// <summary>
    /// Puts the newest exporter in the place of this one, when the person asks for it: it reads the listing, downloads the
    /// version's .zip from this repository's releases, and only opens it when it is, byte for byte, the one the listing
    /// speaks of. The .zip holds the files of every kind of install with the same ids, so nothing in the project changes
    /// but the exporter. The old one comes back whenever something goes wrong.
    /// </summary>
    internal static class Updater
    {
        private const string PackageId = "com.nicrolixx.vrchat-avatar-to-sbox";
        private const string AssemblyFile = "Editor/VRChatToSbox.Editor.asmdef";
        private const string AssemblyFileId = "e35b54bde4fe1444a8bf153bc93c0250";
        private const string UpdatedKey = "VRChatToSbox.Updated";
        private const string VpmManifest = "Packages/vpm-manifest.json";

        // Not in Temp: should even putting the old version back fail, it is still there once Unity is closed
        private const string Backup = "Library/VRChatToSbox.Update";

        private const int MostFiles = 5000;
        private const long MostBytes = 256L * 1024 * 1024;

        // What is ours in Assets, also if the next version no longer has it
        private static readonly string[] OwnFolders = { "Editor", "Sbox" };

        public static bool Running { get; private set; }

        /// <summary>Where this exporter is installed, and how.</summary>
        public static Install Where()
        {
            var place = new Install { Kind = InstallKind.Other };
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly( typeof( Updater ).Assembly );
            if ( package != null )
            {
                place.Folder = package.resolvedPath;
                if ( package.source == PackageSource.Embedded ) place.Kind = InstallKind.Package;
            }
            else
            {
                var path = AssetDatabase.GUIDToAssetPath( AssemblyFileId );
                if ( !path.StartsWith( "Assets/", StringComparison.Ordinal ) ) return place;

                // Right in Assets, it would have no folder of its own
                place.Folder = Path.GetFullPath( Path.GetDirectoryName( Path.GetDirectoryName( path ) ) );
                if ( place.Folder != Path.GetFullPath( "Assets" ) ) place.Kind = InstallKind.Assets;
            }

            if ( !Directory.Exists( place.Folder ) || IsWorkingCopy( place.Folder ) ) place.Kind = InstallKind.Other;
            return place;
        }

        private static bool IsWorkingCopy( string folder )
        {
            var git = Path.Combine( folder, ".git" );
            return Directory.Exists( git ) || File.Exists( git ) || ( File.GetAttributes( folder ) & FileAttributes.ReparsePoint ) != 0;
        }

        [InitializeOnLoadMethod]
        private static void AtLoad()
        {
            var version = SessionState.GetString( UpdatedKey, "" );
            if ( version == "" || version != AvatarExporter.Version ) return;

            SessionState.EraseString( UpdatedKey );
            var text = Texts.Get( "update.done", version );
            Debug.Log( "[Avatar export] " + text );
            EditorApplication.delayCall += () =>
            {
                foreach ( var window in Resources.FindObjectsOfTypeAll<ExportWindow>() ) window.ShowNotification( new GUIContent( text ) );
            };
        }

        // ------------------------------------------------------------------------------------------------------------
        // What is read from the internet

        /// <param name="done">The listing, or null and what went wrong.</param>
        public static void ReadListing( Action<string, string> done ) => ReadListing( 0, null, done );

        private static void ReadListing( int number, string problem, Action<string, string> done )
        {
            if ( number >= UpdateCheck.Listings.Length )
            {
                done( null, problem );
                return;
            }

            Fetch( UpdateCheck.Listings[number], 15, null, ( bytes, error ) =>
            {
                var text = bytes != null ? Encoding.UTF8.GetString( bytes ) : null;
                if ( UpdateCheck.Latest( text ) != null ) done( text, null );
                else ReadListing( number + 1, error ?? problem, done );
            } );
        }

        /// <param name="progress">Told how far it is, 0 to 1. Gives true to stop.</param>
        private static void Fetch( string url, int timeout, Func<float, bool> progress, Action<byte[], string> done )
        {
            var request = UnityWebRequest.Get( url );
            request.timeout = timeout;

            void Follow()
            {
                if ( progress( request.downloadProgress ) || request.downloadedBytes > (ulong)MostBytes ) request.Abort();
            }

            if ( progress != null ) EditorApplication.update += Follow;
            request.SendWebRequest().completed += _ =>
            {
                EditorApplication.update -= Follow;
                using ( request )
                {
                    if ( request.result == UnityWebRequest.Result.Success ) done( request.downloadHandler.data, null );
                    else done( null, request.error );
                }
            };
        }

        /// <summary>Downloads the newest version and installs it.</summary>
        /// <param name="ended">For a test: called before Unity reads the new files, with what went wrong or null.</param>
        public static void Start( Action<string> ended = null )
        {
            if ( Running ) return;

            var place = Where();
            if ( place.Kind == InstallKind.Other )
            {
                UpdateCheck.OpenPage();
                return;
            }

            Running = true;
            var cancelled = false;

            bool Progress( float amount )
            {
                if ( Application.isBatchMode ) return false;
                return cancelled |= EditorUtility.DisplayCancelableProgressBar( Texts.Get( "update.title" ), Texts.Get( "update.downloading" ), amount );
            }

            // Should Unity load the editor's code again in the middle, nothing else would take the bar away
            void Clear()
            {
                if ( !Application.isBatchMode ) EditorUtility.ClearProgressBar();
            }

            void End( string problem )
            {
                Running = false;
                Clear();
                AssemblyReloadEvents.beforeAssemblyReload -= Clear;
                ended?.Invoke( problem );
                if ( problem == null || cancelled ) return;

                Debug.LogWarning( "[Avatar export] " + problem );
                var page = UpdateCheck.Ask( Texts.Get( "update.title" ), Texts.Get( "update.failed", problem ), Texts.Get( "update.page" ), Texts.Get( "update.later" ), "" ) == 0;
                if ( page ) UpdateCheck.OpenPage();
            }

            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            Progress( 0f );
            ReadListing( ( listing, problem ) =>
            {
                var release = UpdateCheck.LatestRelease( listing );
                if ( release == null || !UpdateCheck.IsNewer( release.Version, UpdateCheck.Installed ) )
                {
                    End( Texts.Get( "update.no_answer" ) );
                    return;
                }

                Fetch( release.Url, 300, Progress, ( zip, error ) =>
                {
                    if ( zip != null && ( EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ) ) error = Texts.Get( "update.busy" );
                    if ( error == null && !cancelled )
                    {
                        try
                        {
                            Replace( place, zip, release );
                        }
                        catch ( Exception e )
                        {
                            error = e.Message;
                        }
                    }

                    if ( error != null || cancelled )
                    {
                        End( error ?? "" );
                        return;
                    }

                    SessionState.SetString( UpdatedKey, release.Version );
                    End( null );
                    if ( place.Kind == InstallKind.Package ) Client.Resolve();
                    AssetDatabase.Refresh();
                } );
            } );
        }

        // ------------------------------------------------------------------------------------------------------------
        // What is done with it

        /// <summary>
        /// Puts a version's files in the place of those installed. Either all of them are there at the end, or the old ones
        /// are and it throws.
        /// </summary>
        internal static void Replace( Install place, byte[] zip, Release release )
        {
            if ( Sha256( zip ) != release.Sha256 ) throw new InvalidDataException( Texts.Get( "update.damaged" ) );

            var files = Unpack( zip );
            CheckContent( files, release.Version );

            var replaced = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
            if ( place.Kind == InstallKind.Assets )
            {
                // Folders Unity does not look into are for reading: a .unitypackage does not bring them into Assets either.
                // Someone may have put files of their own next to ours: those stay
                files = files.Where( f => !f.Key.Split( '/' ).Any( part => part.EndsWith( "~", StringComparison.Ordinal ) ) ).ToList();
                replaced.UnionWith( OwnFolders );
            }
            else
            {
                // A folder of Packages is the package's alone
                replaced.UnionWith( Directory.GetFileSystemEntries( place.Folder ).Select( Path.GetFileName ) );
            }

            replaced.UnionWith( files.Select( f => f.Key.Split( '/' )[0] ) );

            var manifest = place.Kind == InstallKind.Package && File.Exists( VpmManifest ) ? File.ReadAllText( VpmManifest ) : null;
            Delete( Backup );
            Directory.CreateDirectory( Backup );
            foreach ( var name in replaced ) Copy( Path.Combine( place.Folder, name ), Path.Combine( Backup, name ) );

            try
            {
                foreach ( var name in replaced ) Delete( Path.Combine( place.Folder, name ) );
                foreach ( var file in files )
                {
                    var path = Path.Combine( place.Folder, file.Key );
                    Directory.CreateDirectory( Path.GetDirectoryName( path ) );
                    File.WriteAllBytes( path, file.Value );
                }

                if ( manifest != null ) File.WriteAllText( VpmManifest, WithVersion( manifest, release.Version ) );
            }
            catch ( Exception e )
            {
                PutBack( place, replaced, manifest, e );
                throw;
            }

            // It is installed: a file that stays behind in Library is no reason to say otherwise
            try
            {
                Delete( Backup );
            }
            catch ( Exception e ) when ( e is IOException || e is UnauthorizedAccessException )
            {
                Debug.LogWarning( "[Avatar export] " + e.Message );
            }
        }

        // File by file over what is there: one that another program holds is still the old one
        private static void PutBack( Install place, IEnumerable<string> replaced, string manifest, Exception why )
        {
            try
            {
                foreach ( var name in replaced )
                {
                    var target = Path.Combine( place.Folder, name );
                    var kept = Path.Combine( Backup, name );
                    foreach ( var file in FilesOf( target ) )
                    {
                        if ( !File.Exists( kept + file.Substring( target.Length ) ) ) File.Delete( file );
                    }

                    foreach ( var file in FilesOf( kept ) )
                    {
                        var path = target + file.Substring( kept.Length );
                        if ( File.Exists( path ) && File.ReadAllBytes( path ).SequenceEqual( File.ReadAllBytes( file ) ) ) continue;
                        Directory.CreateDirectory( Path.GetDirectoryName( path ) );
                        File.Copy( file, path, true );
                    }
                }

                if ( manifest != null ) File.WriteAllText( VpmManifest, manifest );
                Delete( Backup );
            }
            catch ( Exception again )
            {
                throw new IOException( Texts.Get( "update.not_back", why.Message + " " + again.Message, Path.GetFullPath( Backup ) ) );
            }
        }

        private static string[] FilesOf( string path )
        {
            if ( File.Exists( path ) ) return new[] { path };
            return Directory.Exists( path ) ? Directory.GetFiles( path, "*", SearchOption.AllDirectories ) : Array.Empty<string>();
        }

        /// <summary>The project's list of the Creator Companion's packages, with another version of this one.</summary>
        internal static string WithVersion( string manifest, string version )
        {
            return Regex.Replace( manifest, "(\"" + Regex.Escape( PackageId ) + "\"\\s*:\\s*\\{(?:[^{}]|\\{[^{}]*\\})*?\"version\"\\s*:\\s*\")\\d+\\.\\d+\\.\\d+(\")",
                match => match.Groups[1].Value + version + match.Groups[2].Value );
        }

        private static void CheckContent( List<KeyValuePair<string, byte[]>> files, string version )
        {
            var about = files.FirstOrDefault( f => f.Key == "package.json" ).Value;
            var text = about != null ? Encoding.UTF8.GetString( about ) : "";
            var isIt = Regex.IsMatch( text, "\"name\"\\s*:\\s*\"" + Regex.Escape( PackageId ) + "\"" ) && Regex.IsMatch( text, "\"version\"\\s*:\\s*\"" + Regex.Escape( version ) + "\"" );
            if ( !isIt || files.All( f => f.Key != AssemblyFile ) ) throw new InvalidDataException( Texts.Get( "update.damaged" ) );
        }

        internal static string Sha256( byte[] data )
        {
            using ( var sha = SHA256.Create() ) return string.Concat( sha.ComputeHash( data ).Select( b => b.ToString( "x2" ) ) );
        }

        private static void Copy( string from, string to )
        {
            foreach ( var file in FilesOf( from ) )
            {
                var path = to + file.Substring( from.Length );
                Directory.CreateDirectory( Path.GetDirectoryName( path ) );
                File.Copy( file, path, true );
            }
        }

        private static void Delete( string path )
        {
            if ( File.Exists( path ) ) File.Delete( path );
            else if ( Directory.Exists( path ) ) Directory.Delete( path, true );
        }

        // ------------------------------------------------------------------------------------------------------------
        // The .zip. .NET's own reader is in an assembly that not every project gives to its scripts

        /// <summary>Every file of a .zip with its path. Throws at a path that would leave the folder it is unpacked in.</summary>
        internal static List<KeyValuePair<string, byte[]>> Unpack( byte[] zip )
        {
            try
            {
                return ReadZip( zip );
            }
            catch ( Exception e ) when ( e is ArgumentException || e is IndexOutOfRangeException || e is IOException || e is OverflowException || e is InvalidDataException )
            {
                throw new InvalidDataException( Texts.Get( "update.damaged" ) );
            }
        }

        private static List<KeyValuePair<string, byte[]>> ReadZip( byte[] zip )
        {
            int Short( int at ) => BitConverter.ToUInt16( zip, at );
            int Int( int at ) => checked( (int)BitConverter.ToUInt32( zip, at ) );

            // The list of files is at the end, before a comment of 64 KB at most
            var end = zip.Length - 22;
            while ( end >= 0 && end >= zip.Length - 22 - 65535 && Int( end ) != 0x06054b50 ) end--;
            if ( end < 0 || Int( end ) != 0x06054b50 ) throw new InvalidDataException();

            var count = Short( end + 10 );
            var at = Int( end + 16 );
            if ( count > MostFiles ) throw new InvalidDataException();

            var files = new List<KeyValuePair<string, byte[]>>();
            var names = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
            long total = 0;
            for ( var i = 0; i < count; i++ )
            {
                if ( Int( at ) != 0x02014b50 ) throw new InvalidDataException();
                var locked = ( Short( at + 8 ) & 1 ) != 0;
                var method = Short( at + 10 );
                var packed = Int( at + 20 );
                var size = Int( at + 24 );
                var nameLength = Short( at + 28 );
                var start = Int( at + 42 );
                var name = Encoding.UTF8.GetString( zip, at + 46, nameLength );
                at += 46 + nameLength + Short( at + 30 ) + Short( at + 32 );

                if ( name.EndsWith( "/", StringComparison.Ordinal ) ) continue;
                if ( locked || !IsInside( name ) || !names.Add( name ) ) throw new InvalidDataException();
                if ( ( total += size ) > MostBytes || Int( start ) != 0x04034b50 ) throw new InvalidDataException();

                start += 30 + Short( start + 26 ) + Short( start + 28 );
                files.Add( new KeyValuePair<string, byte[]>( name, Content( zip, start, packed, size, method ) ) );
            }

            return files;
        }

        private static byte[] Content( byte[] zip, int start, int packed, int size, int method )
        {
            if ( method != 0 && method != 8 ) throw new InvalidDataException();

            var content = new byte[size];
            using ( var source = new MemoryStream( zip, start, packed, false ) )
            using ( var stream = method == 8 ? new DeflateStream( source, CompressionMode.Decompress ) : (Stream)source )
            {
                var read = 0;
                while ( read < size )
                {
                    var more = stream.Read( content, read, size - read );
                    if ( more <= 0 ) throw new InvalidDataException();
                    read += more;
                }

                if ( stream.ReadByte() >= 0 ) throw new InvalidDataException();
            }

            return content;
        }

        private static bool IsInside( string name )
        {
            return name.IndexOfAny( new[] { '\\', ':', '*', '?', '"', '<', '>', '|' } ) < 0 && !name.Any( char.IsControl )
                && name.Split( '/' ).All( part => part.Trim( '.', ' ' ).Length > 0 && part != ".git" );
        }
    }
}
