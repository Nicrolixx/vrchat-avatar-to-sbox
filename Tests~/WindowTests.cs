using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace VRChatToSbox.Tests
{
    /// <summary>
    /// Drives the export window the way a person does, and looks at what is left behind. Run needs Unity with a window:
    ///
    /// Unity.exe -projectPath &lt;throwaway project&gt; -executeMethod VRChatToSbox.Tests.WindowTests.Run
    ///
    /// The results and pictures of each page go to TestResults in the project, or to the folder that
    /// VRCHAT_TO_SBOX_TEST_OUT names. Reload checks what a load of the editor's code in the middle of an export leaves.
    /// </summary>
    public static class WindowTests
    {
        private const string ScenePath = "Assets/Test/Test.unity";
        private static readonly StringBuilder log = new StringBuilder();
        private static int failures;
        private static string Out => Directory.CreateDirectory( Environment.GetEnvironmentVariable( "VRCHAT_TO_SBOX_TEST_OUT" ) ?? "TestResults" ).FullName;
        private static string FakeGame => Path.Combine( Out, "fakegame" );
        private static string Import => Path.GetFullPath( Path.Combine( FakeGame, "avatars/import" ) );

        private static readonly string[] Kept = { "VRChatToSbox.SboxProject", "VRChatToSbox.Server.Url", "VRChatToSbox.Game.Folder", "VRChatToSbox.Language" };

        private static void Check( bool ok, string what )
        {
            log.AppendLine( ( ok ? "ok    " : "FAIL  " ) + what );
            if ( !ok ) failures++;
            File.WriteAllText( Path.Combine( Out, "tests.txt" ), "RUNNING\n" + log );
        }

        // A newer version that is out must not stop the tests with its question
        [InitializeOnLoadMethod]
        private static void AskNothing() => UpdateCheck.Ask = ( title, text, yes, no, other ) => 1;

        public static void Run()
        {
            var strings = Kept.ToDictionary( k => k, k => EditorPrefs.HasKey( k ) ? EditorPrefs.GetString( k ) : null );
            var welcomed = EditorPrefs.HasKey( "VRChatToSbox.Welcomed" ) ? EditorPrefs.GetBool( "VRChatToSbox.Welcomed" ) : (bool?)null;
            var destination = EditorPrefs.HasKey( "VRChatToSbox.Destination" ) ? EditorPrefs.GetInt( "VRChatToSbox.Destination" ) : (int?)null;
            var skin = EditorPrefs.GetInt( "UserSkin", 1 );
            EditorPrefs.SetString( "VRChatToSbox.Update.Looked", DateTime.UtcNow.ToString( "yyyy-MM-dd" ) );

            var steps = new Stack<IEnumerator>();
            steps.Push( Steps() );
            var wait = 0;
            void Tick()
            {
                if ( wait-- > 0 ) return;
                wait = 0;
                var more = false;
                try
                {
                    if ( steps.Peek().MoveNext() )
                    {
                        if ( steps.Peek().Current is int frames ) wait = frames;
                        else if ( steps.Peek().Current is IEnumerator nested ) steps.Push( nested );
                    }
                    else steps.Pop();

                    more = steps.Count > 0;
                }
                catch ( Exception e )
                {
                    Check( false, e.ToString() );
                }

                if ( more ) return;
                EditorApplication.update -= Tick;
                foreach ( var left in Resources.FindObjectsOfTypeAll<ExportWindow>() ) left.Close();
                foreach ( var pair in strings )
                {
                    if ( pair.Value != null ) EditorPrefs.SetString( pair.Key, pair.Value );
                    else EditorPrefs.DeleteKey( pair.Key );
                }

                if ( welcomed != null ) EditorPrefs.SetBool( "VRChatToSbox.Welcomed", welcomed.Value );
                else EditorPrefs.DeleteKey( "VRChatToSbox.Welcomed" );
                if ( destination != null ) EditorPrefs.SetInt( "VRChatToSbox.Destination", destination.Value );
                else EditorPrefs.DeleteKey( "VRChatToSbox.Destination" );
                EditorPrefs.SetInt( "UserSkin", skin );
                log.Insert( 0, failures == 0 ? "ALL OK\n" : failures + " FAILED\n" );
                File.WriteAllText( Path.Combine( Out, "tests.txt" ), log.ToString() );
                EditorApplication.Exit( failures == 0 ? 0 : 1 );
            }

            EditorApplication.update += Tick;
        }

        private static IEnumerator Steps()
        {
            if ( Directory.Exists( FakeGame ) ) Directory.Delete( FakeGame, true );
            Directory.CreateDirectory( Import );
            File.WriteAllText( Path.Combine( Import, "game.json" ), "{ \"title\": \"Demo Game\", \"ident\": \"demo.game\", \"format\": 2, \"maxMegabytes\": 200 }" );

            TextTests();
            PlainTests();

            TestAvatar.MakeScene( ScenePath );
            var scene = EditorSceneManager.OpenScene( ScenePath, OpenSceneMode.Single );
            yield return 5;

            EditorPrefs.SetString( "VRChatToSbox.Game.Folder", Import );
            EditorPrefs.SetString( "VRChatToSbox.Server.Url", "" );
            EditorPrefs.SetInt( "VRChatToSbox.Destination", 2 );
            EditorPrefs.DeleteKey( "VRChatToSbox.Welcomed" );
            EditorPrefs.SetString( "VRChatToSbox.Language", "en" );
            var avatars = AvatarFacts.FindInScenes();
            Check( avatars.Count == 2 && avatars[0].name == "Robin", "two avatars are found, the shown one first: " + string.Join( ", ", avatars.Select( a => a.name ) ) );
            foreach ( var a in avatars ) AvatarChoices.Load( a ).Forget( a );
            var avatar = avatars[0];
            var before = Snapshot( scene );
            var undo = Undo.GetCurrentGroup();

            // ---------------------------------------------------------------------------------------- the window
            foreach ( var old in Resources.FindObjectsOfTypeAll<ExportWindow>() ) old.Close();
            ExportWindow.Open();
            var window = Resources.FindObjectsOfTypeAll<ExportWindow>().Single();
            window.position = new Rect( 80, 60, 460, 820 );
            yield return 20;
            yield return Shoot( window, "welcome-en" );
            EditorPrefs.SetBool( "VRChatToSbox.Welcomed", true );
            Call( window, "Draw" );
            yield return 80;
            Check( Get<GameObject>( window, "avatar" ) == avatar, "the window picked the avatar of the scene" );
            Check( Get<AvatarFacts>( window, "facts" ) != null, "the avatar was read" );
            Check( Get<AvatarStudio>( window, "studio" ) != null, "its picture stands" );
            Check( !scene.isDirty, "the scene is not marked dirty by looking at it" );
            Check( Snapshot( scene ) == before, "nothing was added to the scene by looking at it" );
            var facts = Get<AvatarFacts>( window, "facts" );
            log.AppendLine( $"      facts: {facts.Triangles}/{facts.AllTriangles} triangles, {facts.Meshes} meshes, {facts.Materials.Count} materials, {facts.Textures} textures, {facts.Bones} bones, estimates {facts.EstimateBytes( 1024 )} {facts.EstimateBytes( 2048 )}" );
            Check( Export( window ).enabledSelf, "the avatar is ready to export: " + Get<Label>( window, "status" ).text );
            yield return Shoot( window, "main-en" );

            SessionState.SetBool( "VRChatToSbox.Fold.toggles", true );
            SessionState.SetBool( "VRChatToSbox.Menu.Clothes", true );
            EditorPrefs.SetString( "VRChatToSbox.Language", "fr" );
            Call( window, "Draw" );
            yield return 20;
            yield return Shoot( window, "main-fr" );

            // A toggle is unticked
            if ( AvatarPreprocessor.HasVrcSdk )
            {
            var jacket = window.rootVisualElement.Query<Toggle>().ToList().Single( t => t.text == "Jacket" );
            jacket.value = false;
            yield return 10;
            Check( AvatarChoices.Load( avatar ).Excluded.SequenceEqual( new[] { "Clothes/Jacket" } ), "an unticked toggle is remembered for the avatar" );
            var parts = window.rootVisualElement.Query<Toggle>().ToList();
            log.AppendLine( "      toggles: " + string.Join( ", ", parts.Where( t => t.ClassListContains( "toggle" ) ).Select( t => t.text + "=" + t.value + ( t.enabledSelf ? "" : " (off)" ) ) ) + " | " + Get<Foldout>( window, "toggles" ).text );
            Check( window.rootVisualElement.Query<Toggle>().ToList().Where( t => t.text.StartsWith( "NSFW" ) ).All( t => !t.value && !t.enabledSelf ), "an adult entry is off and cannot be ticked" );
            }

            Check( !scene.isDirty, "the scene is still clean" );

            // ---------------------------------------------------------------------------------------- an export
            SessionState.SetBool( "VRChatToSbox.Fold.toggles", false );
            EditorPrefs.SetString( "VRChatToSbox.Language", "en" );
            var picked = typeof( ExportWindow ).GetProperty( "PickedGame", Any ).GetValue( window ) as SboxGame;
            if ( picked?.ImportFolder != Path.GetFullPath( Import ) ) throw new InvalidOperationException( "The window would export to a real game: " + picked?.ImportFolder );
            window.Export();
            var report = Get<ExportReport>( window, "report" );
            Check( report != null && report.Success, "the export succeeds" );
            var bundle = Path.Combine( Import, "robin.vrcbundle" );
            Check( File.Exists( bundle ) && File.Exists( Path.Combine( Import, "robin.jpg" ) ), "the bundle and the picture are in the game's folder" );
            Check( File.ReadAllText( Path.Combine( Import, "publish.json" ) ).Contains( "\"robin.vrcbundle\"" ), "the game is asked to show it" );
            Clean( scene, before, "after an export" );
            Check( Undo.GetCurrentGroup() - undo < 3 && !Undo.GetCurrentGroupName().Contains( "xport" ), "no undo step was added: " + Undo.GetCurrentGroupName() );
            yield return 20;
            yield return Shoot( window, "result-en" );
            log.AppendLine( "      " + ReportText.Full( report ).Replace( "\n", "\n      " ) );
            log.AppendLine( "      approximations: " + string.Join( " | ", ReportText.Approximations( report ).Select( a => a.Key + ": " + string.Join( ", ", a.Value ) ) ) );

            // The lighter file of the Sandbox's addon, and what the window says of it. The real folder stays as it is
            var light = Path.Combine( Out, "robin" + SandboxFile.Extension );
            var about = new ExportReport();
            Check( SandboxFile.Write( bundle, light, about ) && Encoding.ASCII.GetString( File.ReadAllBytes( light ), 0, 4 ) == "BVAS" && about.Size == new FileInfo( light ).Length, "the avatar is prepared for the Sandbox: " + string.Join( " | ", about.Errors.Concat( about.Infos ) ) );
            File.WriteAllText( light, "not a bundle" );
            Debug.unityLogger.logEnabled = false;
            Check( !SandboxFile.Write( light, light, about ) && about.Errors.Count == 1, "what is no bundle is refused" );
            Debug.unityLogger.logEnabled = true;

            // Another picture of the built avatar
            var view = Get<PictureView>( window, "resultView" );
            var was = File.ReadAllBytes( Path.Combine( Import, "robin.jpg" ) );
            view.Angle = 120f;
            view.Bust = true;
            Call( window, "UseResultPicture" );
            Check( !File.ReadAllBytes( Path.Combine( Import, "robin.jpg" ) ).SequenceEqual( was ), "the picture can be taken again after the export" );
            Check( AvatarChoices.Load( avatar ).Picture.Bust, "and how it was taken is remembered" );
            File.Copy( Path.Combine( Import, "robin.jpg" ), Path.Combine( Out, "bust.jpg" ), true );
            File.WriteAllBytes( Path.Combine( Out, "picture.jpg" ), was );
            Call( window, "CloseReport" );
            Call( window, "Draw" );
            var choices = AvatarChoices.Load( avatar );
            choices.Picture = new PictureView();
            choices.Save( avatar );
            Check( choices.LastSize == new FileInfo( bundle ).Length, "the size is remembered" );

            if ( GameFolder.Sandbox() is SboxGame sandbox )
            {
                EditorPrefs.SetString( "VRChatToSbox.Language", "fr" );
                Call( window, "PickGame", sandbox );
                Call( window, "Draw" );
                yield return 80;
                yield return Shoot( window, "sandbox-fr" );
                Check( Export( window ).enabledSelf, "the avatar is ready for the Sandbox" );
                EditorPrefs.SetString( "VRChatToSbox.Language", "en" );
                typeof( ExportWindow ).GetField( "report", Any ).SetValue( window, report );
                report.Game = sandbox; report.Studio = null;
                Call( window, "Draw" );
                yield return 20;
                yield return Shoot( window, "sandbox-result-en" );
                report.Game = GameFolder.Read( FakeGame );
                Call( window, "PickGame", report.Game );
                Call( window, "Draw" );
                yield return 5;
            }

            // ---------------------------------------------------------------------------------------- stopped in the middle
            var hash = Hash( bundle );
            File.Delete( Path.Combine( Import, "publish.json" ) );
            foreach ( ExportStep step in Enum.GetValues( typeof( ExportStep ) ) )
            {
                foreach ( var cancel in new[] { true, false } )
                {
                    ExportProgress.Watch = ( at, within ) =>
                    {
                        if ( at == step ) throw cancel ? (Exception)new OperationCanceledException() : new InvalidOperationException( "made up" );
                    };
                    Debug.unityLogger.logEnabled = false;
                    window.Export();
                    Debug.unityLogger.logEnabled = true;
                    ExportProgress.Watch = null;

                    var name = ( cancel ? "cancelled at " : "failed at " ) + step;
                    var left = Get<ExportReport>( window, "report" );
                    Check( cancel ? left == null : left != null && !left.Success && left.Errors.Count == 1, name + ": " + ( cancel ? "back on the first page" : "says so" ) );
                    Check( Hash( bundle ) == hash && Directory.GetFiles( Import ).Length == 3, name + ": the avatar exported before is untouched" );
                    Clean( scene, before, name );
                    if ( !cancel && step == ExportStep.Materials )
                    {
                        EditorPrefs.SetString( "VRChatToSbox.Language", "fr" );
                        Call( window, "Draw" );
                        yield return 20;
                        yield return Shoot( window, "failed-fr" );
                        EditorPrefs.SetString( "VRChatToSbox.Language", "en" );
                    }

                    Call( window, "CloseReport" );
                    Call( window, "Draw" );
                }
            }

            // Unity loads its code again while a copy stands: the next load takes it away
            var forgotten = new GameObject( "Robin(Clone)" );
            SessionState.SetInt( "VRChatToSbox.Copy", forgotten.GetInstanceID() );
            typeof( ExportWorkspace ).GetMethod( "AfterReload", BindingFlags.Static | BindingFlags.NonPublic ).Invoke( null, null );
            yield return Wait( 2 );
            Check( forgotten == null, "a copy left by a reload is taken away" );
            EditorSceneManager.OpenScene( ScenePath, OpenSceneMode.Single );
            yield return 10;
            scene = SceneManager.GetActiveScene();
            before = Snapshot( scene );
            avatar = AvatarFacts.FindInScenes()[0];
            Call( window, "SetAvatar", avatar );

            // ---------------------------------------------------------------------------------------- into a project
            var project = Path.Combine( Out, "fakeproject" );
            if ( Directory.Exists( project ) ) Directory.Delete( project, true );
            Directory.CreateDirectory( project );
            File.WriteAllText( Path.Combine( project, "demo.sbproj" ), "{}" );
            var settings = new ExportSettings { Avatar = avatar, AvatarName = "robin", SboxAssetsFolder = AvatarExporter.FindAssetsFolder( project ) };
            report = AvatarExporter.Export( settings );
            Check( report.Success, "the export into a project succeeds" );
            var tree = Tree( project );
            log.AppendLine( "      " + string.Join( "\n      ", tree ) );
            Check( tree.Contains( "Assets/avatars/robin/robin.vmdl" ) && tree.Contains( "Assets/avatars/robin/thumbnail.png" ) && tree.Any( f => f.StartsWith( "Code/Avatar/" ) ), "with its files" );
            ExportProgress.Watch = ( at, within ) => { if ( at == ExportStep.Picture ) throw new OperationCanceledException(); };
            settings.MaxTextureSize = 64;
            report = AvatarExporter.Export( settings );
            ExportProgress.Watch = null;
            Check( report.Cancelled && Tree( project ).SequenceEqual( tree ), "cancelled, the project keeps the earlier export" );
            Clean( scene, before, "after a project export" );

            // An image of one's own, wide and tall
            var wide = new Texture2D( 300, 100 );
            File.WriteAllBytes( Path.Combine( Out, "wide.png" ), wide.EncodeToPNG() );
            Check( AvatarPicture.FromFile( Path.Combine( Out, "wide.png" ) ) != null, "a wide image is taken" );
            Check( AvatarPicture.FromFile( Path.Combine( Import, "game.json" ) ) == null, "a file that is no image is refused" );

            // ---------------------------------------------------------------------------------------- other pages
            yield return 70;
            SessionState.SetBool( "VRChatToSbox.Fold.advanced", true );
            foreach ( var place in new[] { Destination.Game, Destination.Project, Destination.Server } )
            {
                Check( true, "-> " + place );
                Call( window, "SetDestination", place );
                yield return 70;
                var scroll = window.rootVisualElement.Q<ScrollView>();
                scroll.scrollOffset = new Vector2( 0, 10000 );
                yield return 10;
                yield return Shoot( window, "advanced-" + place.ToString().ToLowerInvariant() + "-en" );
            }

            Call( window, "SetDestination", Destination.Game );
            SessionState.SetBool( "VRChatToSbox.Fold.advanced", false );


            // An avatar with much to say about
            TestAvatar.Break( avatar );
            Call( window, "SetAvatar", avatar );
            yield return 80;
            var ids = window.rootVisualElement.Query( null, "check-row" ).ToList().Count;
            log.AppendLine( "      checks shown: " + ids );
            yield return Shoot( window, "checks-en" );
            var checks = AvatarChecks.Run( (AvatarChecks.Situation)CallGet( window, "Now" ) ).Select( c => c.Id ).ToList();
            foreach ( var id in new[] { AvatarPreprocessor.HasVrcSdk ? "view_point" : "no_sdk", "missing_meshes", "missing_materials", "shaders" } ) Check( checks.Contains( id ), "the check '" + id + "' tells: " + string.Join( ", ", checks ) );
            Check( Export( window ).enabledSelf, "warnings do not block" );
            EditorPrefs.SetString( "VRChatToSbox.Language", "fr" );
            window.position = new Rect( 80, 60, 400, 700 );
            Call( window, "Draw" );
            yield return 80;
            yield return Shoot( window, "checks-fr-narrow" );

            // No avatar, no game
            foreach ( var a in AvatarFacts.FindInScenes() ) AvatarChoices.Load( a ).Forget( a );
            EditorSceneManager.NewScene( NewSceneSetup.EmptyScene );
            yield return Wait( 3 );
            checks = AvatarChecks.Run( (AvatarChecks.Situation)CallGet( window, "Now" ) ).Select( c => c.Id ).ToList();
            Check( Get<AvatarFacts>( window, "facts" ) == null && Get<AvatarStudio>( window, "studio" ) == null && checks.Contains( "no_avatar" ) && !Export( window ).enabledSelf, "without an avatar there is no export" );
            yield return Shoot( window, "empty-fr" );
            var none = AvatarChecks.Run( new AvatarChecks.Situation { Destination = Destination.Game } ).Select( c => c.Id ).ToList();
            Check( none.Contains( "no_game" ) || none.Contains( "no_sbox" ), "without a game it says so" );

            window.Close();
            yield return 5;
            Check( !Resources.FindObjectsOfTypeAll<GameObject>().Any( g => g.name == "Avatar picture" ), "closing the window takes the picture's scene along" );
        }

        // ------------------------------------------------------------------------------------------------------------

        private static IEnumerator Wait( double seconds )
        {
            var until = EditorApplication.timeSinceStartup + seconds;
            while ( EditorApplication.timeSinceStartup < until ) yield return 1;
        }

        private static void TextTests()
        {
            foreach ( var key in Texts.Keys )
            {
                var en = Texts.In( "en", key );
                var fr = Texts.In( "fr", key );
                if ( string.IsNullOrWhiteSpace( en ) || string.IsNullOrWhiteSpace( fr ) ) Check( false, key + " has no words" );
                for ( var i = 0; i < 5; i++ )
                {
                    if ( en.Contains( "{" + i + "}" ) != fr.Contains( "{" + i + "}" ) ) Check( false, key + " has other values in French" );
                }

                if ( key.StartsWith( "check." ) && key.Count( c => c == '.' ) == 1 ) Check( Texts.Find( key + ".why" ) != null, key + " says why" );
            }

            foreach ( ExportStep step in Enum.GetValues( typeof( ExportStep ) ) ) Check( Texts.Find( "progress." + step ) != null, step + " has words" );
        }

        // The download and the replacing were tried by hand, in both kinds of install: see Documentation~/development.md
        private static void UpdateTests()
        {
            const string Zip = "https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases/download/v0.10.1/a.zip";
            var listing = "{\"versions\":{\"0.2.0\":{\"version\":\"0.2.0\",\"url\":\"old\"},\"0.10.1\":{\"version\":\"0.10.1\",\"author\":{\"url\":\"https://github.com\"},\"url\":\"" + Zip + "\",\"zipSHA256\":\"" + new string( 'A', 64 ) + "\"}}}";
            var release = UpdateCheck.LatestRelease( listing );
            Check( release?.Version == "0.10.1" && release.Url == Zip && release.Sha256 == new string( 'a', 64 ), "the latest release of a listing" );
            Check( UpdateCheck.LatestRelease( listing.Replace( "Nicrolixx", "someone" ) ) == null, "no update from another repository" );
            Check( UpdateCheck.LatestRelease( listing.Replace( "zipSHA256", "sha" ) ) == null, "no update without its hash" );
            Check( UpdateCheck.IsNewer( "0.10.1", "0.9.0" ) && !UpdateCheck.IsNewer( "0.9.0", "0.9.0" ) && !UpdateCheck.IsNewer( "", "0.9.0" ), "which version is newer" );

            const string Manifest = "{\"dependencies\":{\"com.nicrolixx.vrchat-avatar-to-sbox\":{\"version\":\"0.2.0\"}},\"locked\":{\"a\":{\"version\":\"0.2.0\"},\"com.nicrolixx.vrchat-avatar-to-sbox\":{\"dependencies\":{\"a\":\"0.2.0\"},\"version\":\"0.2.0\"}}}";
            Check( Updater.WithVersion( Manifest, "0.10.1" ) == "{\"dependencies\":{\"com.nicrolixx.vrchat-avatar-to-sbox\":{\"version\":\"0.10.1\"}},\"locked\":{\"a\":{\"version\":\"0.2.0\"},\"com.nicrolixx.vrchat-avatar-to-sbox\":{\"dependencies\":{\"a\":\"0.2.0\"},\"version\":\"0.10.1\"}}}", "the Creator Companion's list gets the version" );

            // One empty file, stored, with the name asked for
            byte[] OneFile( string name )
            {
                using ( var stream = new MemoryStream() )
                using ( var w = new BinaryWriter( stream ) )
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes( name );
                    w.Write( 0x04034b50 );
                    w.Write( new byte[22] );
                    w.Write( (short)bytes.Length );
                    w.Write( (short)0 );
                    w.Write( bytes );
                    var list = (int)stream.Length;
                    w.Write( 0x02014b50 );
                    w.Write( new byte[24] );
                    w.Write( (short)bytes.Length );
                    w.Write( new byte[16] );
                    w.Write( bytes );
                    w.Write( 0x06054b50 );
                    w.Write( new byte[6] );
                    w.Write( (short)1 );
                    w.Write( (int)stream.Length - list );
                    w.Write( list );
                    w.Write( (short)0 );
                    return stream.ToArray();
                }
            }

            Check( Updater.Unpack( OneFile( "Editor/UI/a.txt" ) ).Single().Key == "Editor/UI/a.txt", "a file of a .zip" );
            foreach ( var name in new[] { "../a.txt", "Editor/../../a.txt", "/a.txt", "C:/a.txt", "Editor\\..\\a.txt", "Editor/.. /a.txt" } )
            {
                var refused = false;
                try
                {
                    Updater.Unpack( OneFile( name ) );
                }
                catch ( InvalidDataException )
                {
                    refused = true;
                }

                Check( refused, "a .zip cannot write " + name );
            }
        }

        private static void PlainTests()
        {
            Check( ReportText.MaterialName( "VRCFury Arm Belt Collar _ Acc Body _ Arm Belt" ) == "Arm Belt Collar", "a VRCFury material has its own name" );
            Check( ReportText.MaterialName( "Jacket" ) == "Jacket", "another keeps its name" );
            Check( UpdateCheck.Latest( "{\"packages\":{\"x\":{\"versions\":{\"0.2.0\":{\"version\":\"0.2.0\"},\"0.10.1\":{\"version\":\"0.10.1\"},\"1.0.0-beta\":{\"version\":\"1.0.0-beta\"}}}}}" ) == "0.10.1", "the latest version of a listing" );
            Check( UpdateCheck.Latest( "<html>" ) == null, "no version in a page that is no listing" );
            UpdateTests();
            var settings = new ExportSettings();
            settings.ExcludedControls.Add( "Clothes" );
            Check( settings.IsExcluded( "Clothes/Jacket" ) && !settings.IsExcluded( "Clothes 2" ), "an excluded menu takes its entries along" );

            var game = GameFolder.Read( FakeGame );
            Check( game.Ident == "demo.game" && game.Format == 2 && game.MaxMegabytes == 200, "the game's mark is read" );
            Check( GameFolder.StartLink( game ) == "steam://run/590830//-rungame%20demo.game/", GameFolder.StartLink( game ) );
            File.WriteAllText( Path.Combine( Import, "game.json" ), "{ \"title\": \"Old\", \"ident\": \"a.b/ +evil\" }" );
            Check( GameFolder.Read( FakeGame ).Ident == null && GameFolder.StartLink( GameFolder.Read( FakeGame ) ) == "steam://run/590830", "an ident that is none is not put in a link" );
            File.WriteAllText( Path.Combine( Import, "game.json" ), "{ \"title\": \"Demo Game\", \"ident\": \"demo.game\", \"format\": 2, \"maxMegabytes\": 200 }" );
        }

        private static void Clean( Scene scene, string before, string when )
        {
            Check( Snapshot( scene ) == before, when + ": no object is left in the scene" );
            Check( !scene.isDirty, when + ": the scene is not marked as changed" );
            var temporary = Path.GetFullPath( "Temp/VRChatToSbox" );
            Check( !Directory.Exists( temporary ) || Directory.GetFileSystemEntries( temporary ).Length == 0, when + ": no temporary file is left" );
            Check( SessionState.GetInt( "VRChatToSbox.Copy", 0 ) == 0, when + ": no mark is left" );
        }

        private static string Snapshot( Scene scene )
        {
            return string.Join( "\n", scene.GetRootGameObjects().SelectMany( r => r.GetComponentsInChildren<Transform>( true ) ).Select( t => t.GetInstanceID() + t.name + t.gameObject.activeSelf + t.localPosition + t.localRotation + t.GetComponents<Component>().Length ) );
        }

        private static List<string> Tree( string folder ) => Directory.GetFiles( folder, "*", SearchOption.AllDirectories ).Select( f => f.Substring( folder.Length + 1 ).Replace( '\\', '/' ) ).OrderBy( f => f ).ToList();

        private static string Hash( string path )
        {
            using ( var md5 = System.Security.Cryptography.MD5.Create() ) return Convert.ToBase64String( md5.ComputeHash( File.ReadAllBytes( path ) ) );
        }

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static T Get<T>( object target, string field ) where T : class => typeof( ExportWindow ).GetField( field, Any ).GetValue( target ) as T;

        private static Button Export( ExportWindow window ) => Get<Button>( window, "exportButton" );

        private static object CallGet( object target, string method, params object[] values ) => typeof( ExportWindow ).GetMethod( method, Any ).Invoke( target, values );

        private static void Call( object target, string method, params object[] values ) => CallGet( target, method, values );

        // What the window shows, from its own view and not from the screen
        internal static IEnumerator Shoot( EditorWindow window, string name )
        {
            window.Focus();
            window.Repaint();
            yield return 5;
            var view = typeof( EditorWindow ).GetField( "m_Parent", Any ).GetValue( window );
            var scale = EditorGUIUtility.pixelsPerPoint;
            var width = (int)( window.position.width * scale );
            var height = (int)( window.position.height * scale );
            var target = new RenderTexture( width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear );
            target.Create();
            var grab = view.GetType().GetMethod( "GrabPixels", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof( RenderTexture ), typeof( Rect ) }, null );
            grab.Invoke( view, new object[] { target, new Rect( 0, 0, width, height ) } );
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var read = new Texture2D( width, height, TextureFormat.RGB24, false );
            read.ReadPixels( new Rect( 0, 0, width, height ), 0, 0 );
            RenderTexture.active = previous;
            var pixels = read.GetPixels32();
            var flipped = new Color32[pixels.Length];
            for ( var y = 0; y < height; y++ ) Array.Copy( pixels, y * width, flipped, ( height - 1 - y ) * width, width );
            read.SetPixels32( flipped );
            File.WriteAllBytes( Path.Combine( Out, "shot-" + ( EditorGUIUtility.isProSkin ? "dark-" : "light-" ) + name + ".png" ), read.EncodeToPNG() );
            UnityEngine.Object.DestroyImmediate( read );
            UnityEngine.Object.DestroyImmediate( target );
        }

        // The same with a real load of the editor's code, in the middle of nothing else
        public static void Reload()
        {
            var copy = new GameObject( "Robin(Clone)" );
            Directory.CreateDirectory( "Temp/VRChatToSbox/left" );
            SessionState.SetInt( "VRChatToSbox.Copy", copy.GetInstanceID() );
            SessionState.SetBool( "WindowTests.Reload", true );
            EditorUtility.RequestScriptReload();
        }

        [InitializeOnLoadMethod]
        private static void AfterReload()
        {
            if ( !SessionState.GetBool( "WindowTests.Reload", false ) ) return;
            SessionState.EraseBool( "WindowTests.Reload" );
            var until = EditorApplication.timeSinceStartup + 5;
            EditorApplication.update += () =>
            {
                if ( EditorApplication.timeSinceStartup < until ) return;
                var gone = !SceneManager.GetActiveScene().GetRootGameObjects().Any( g => g.name == "Robin(Clone)" ) && !Directory.Exists( "Temp/VRChatToSbox" );
                File.WriteAllText( Path.Combine( Out, "reload.txt" ), gone ? "ok" : "FAIL" );
                EditorApplication.Exit( gone ? 0 : 1 );
            };
        }
    }
}
