using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRChatToSbox
{
    /// <summary>
    /// Runs an export from the command line:
    ///
    /// Unity.exe -batchmode -projectPath &lt;project&gt; -executeMethod VRChatToSbox.BatchExport.Run
    ///     -avatarScene Assets/Scene.unity -avatarObject "Avatar name" -avatarOut &lt;s&amp;box project or its Assets folder&gt;
    ///     [-avatarName name] [-avatarReport report.txt] [-avatarNoBuild] [-avatarNoToggles] [-avatarOptimizers] [-avatarMaxTexture 2048]
    ///     [-avatarQuality light|standard|high] [-avatarExclude "Menu/Entry;Other menu"] [-avatarNoMenu]
    ///     [-avatarNoPicture] [-avatarPictureAngle degrees] [-avatarPictureBust] [-avatarPictureFile image.png]
    ///
    /// With -avatarBundle &lt;file&gt; in place of -avatarOut, the avatar is written as one bundle for an avatar server.
    /// With -avatarGame &lt;folder&gt; the bundle is left for the game whose data folder or avatars/import folder this is, or with
    /// -avatarGame auto for the only game of this machine that takes avatars. With -avatarShowInGame the game opens its avatar
    /// menu on it, now or when it starts next; it never publishes by itself.
    /// With -avatarServer &lt;address&gt; it is sent there, as the player the export window linked this Unity as or with the
    /// token of the VRCHAT_TO_SBOX_SERVER_TOKEN environment variable:
    ///     [-avatarServerAvatar number of the avatar to replace, or "new"] [-avatarVisibility private|public] [-avatarServerName "name players see"]
    ///
    /// With -avatarCheck nothing is exported: the report holds what the window says before an export, and the size to expect.
    ///
    /// Do not pass -nographics: the textures are read through the graphics device.
    /// </summary>
    public static class BatchExport
    {
        private static string Argument( string name )
        {
            var arguments = Environment.GetCommandLineArgs();
            var index = Array.IndexOf( arguments, name );
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
        }

        // What the window says before an export, without exporting
        private static ExportReport Check( ExportSettings settings )
        {
            var report = new ExportReport { OutputFolder = "none, only checked" };
            var facts = settings.Avatar.scene.IsValid() ? AvatarFacts.Read( settings.Avatar ) : null;
            var now = new AvatarChecks.Situation
            {
                Avatar = settings.Avatar,
                Facts = facts,
                Choices = new AvatarChoices { MaxTextureSize = settings.MaxTextureSize },
                Destination = settings.SboxAssetsFolder != null ? Destination.Project : settings.Game != null ? Destination.Game : Destination.Server,
                Game = settings.Game,
                ProjectAssets = settings.SboxAssetsFolder,
                ServerReady = true,
            };
            foreach ( var check in AvatarChecks.Run( now ) )
            {
                var text = Texts.In( Texts.English, "check." + check.Id, check.Values ) + ". " + Texts.In( Texts.English, "check." + check.Id + ".why", check.Values );
                if ( check.Level == CheckLevel.Blocking ) report.Error( text );
                else if ( check.Level == CheckLevel.Warning ) report.Warn( text );
                else report.Info( text );
            }

            if ( facts != null )
            {
                report.Info( $"{facts.AllTriangles} triangles ({facts.Triangles} shown), {facts.Vertices} vertices, {facts.Meshes} meshes, {facts.Materials.Count} materials, {facts.Textures} textures, {facts.Bones} bones, {facts.PhysBones} PhysBones." );
                foreach ( var size in new[] { 1024, 2048, 4096 } ) report.Info( $"Textures of {size}: about {facts.EstimateBytes( size ) / 1048576} MB." );
            }

            // What -avatarExclude takes
            void List( List<MenuControl> entries )
            {
                foreach ( var entry in entries.Where( e => !e.IsAdult ) )
                {
                    report.Info( "Menu: " + entry.Path );
                    List( entry.Children );
                }
            }

            List( AnimatorExporter.ListControls( settings.Avatar ) );
            report.Success = report.Errors.Count == 0;
            return report;
        }

        private static bool Flag( string name ) => Environment.GetCommandLineArgs().Contains( name );

        public static void Run()
        {
            var report = new ExportReport();
            try
            {
                report = Export();
            }
            catch ( Exception e )
            {
                report.Error( e.ToString() );
            }

            var text = ReportText.Full( report );
            var path = Argument( "-avatarReport" );
            if ( !string.IsNullOrEmpty( path ) ) File.WriteAllText( path, text );
            Debug.Log( "[Avatar export] " + text );
            EditorApplication.Exit( report.Success ? 0 : 1 );
        }

        private static ExportReport Export()
        {
            var report = new ExportReport();
            var scene = Argument( "-avatarScene" );
            if ( !string.IsNullOrEmpty( scene ) ) EditorSceneManager.OpenScene( scene, OpenSceneMode.Single );

            var avatarName = Argument( "-avatarObject" );
            var avatar = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany( root => root.GetComponentsInChildren<Transform>( true ) )
                .Select( t => t.gameObject )
                .FirstOrDefault( go => go.name == avatarName );
            if ( avatar == null )
            {
                var avatars = SceneManager.GetActiveScene().GetRootGameObjects()
                    .SelectMany( root => root.GetComponentsInChildren<Component>( true ) )
                    .Where( c => c != null && c.GetType().Name == "VRCAvatarDescriptor" )
                    .Select( c => "'" + c.gameObject.name + "'" + ( c.gameObject.activeInHierarchy ? "" : " (inactive)" ) );
                report.Error( $"No object named '{avatarName}' in the scene. Avatars found: {string.Join( ", ", avatars )}" );
                return report;
            }

            var bundlePath = Argument( "-avatarBundle" );
            var server = Argument( "-avatarServer" );
            var assets = AvatarExporter.FindAssetsFolder( Argument( "-avatarOut" ) );
            var gameFolder = Argument( "-avatarGame" );
            SboxGame game = null;
            if ( !string.IsNullOrEmpty( gameFolder ) )
            {
                // The normal Sandbox has to be asked for: it takes another file than the games do
                var games = gameFolder == "auto" ? GameFolder.Find().Where( g => !g.IsSandbox ).ToList() : null;
                game = gameFolder == "sandbox" ? GameFolder.Sandbox() : games == null ? GameFolder.Read( gameFolder ) : games.Count == 1 ? games[0] : null;
                if ( game == null )
                {
                    report.Error( games != null && games.Count > 1
                        ? "Several games take avatars, give the folder of one: " + string.Join( ", ", games.Select( g => g.ImportFolder ) )
                        : "-avatarGame: no game that takes avatars was found there. Start the game once: it makes its folder." );
                    return report;
                }
            }

            if ( assets == null && game == null && string.IsNullOrEmpty( bundlePath ) && string.IsNullOrEmpty( server ) )
            {
                report.Error( "-avatarOut is not an s&box project (a folder with a .sbproj file) or its Assets folder." );
                return report;
            }

            var settings = new ExportSettings
            {
                Avatar = avatar,
                SboxAssetsFolder = assets,
                AvatarName = Argument( "-avatarName" ) ?? avatar.name,
                RunBuildTools = !Flag( "-avatarNoBuild" ),
                RunOptimizers = Flag( "-avatarOptimizers" ),
                ApplyDefaultToggles = !Flag( "-avatarNoToggles" ),
                UpdateProjectFiles = Flag( "-avatarUpdateProjectFiles" ),
                ExportToggles = !Flag( "-avatarNoMenu" ),
                TakePicture = !Flag( "-avatarNoPicture" ),
                Picture = new PictureView { Bust = Flag( "-avatarPictureBust" ), File = Argument( "-avatarPictureFile" ) },
                BundlePath = bundlePath,
                Game = game,
                ShowInGame = Flag( "-avatarShowInGame" ),
                ServerUrl = server,
                ServerAvatarId = Argument( "-avatarServerAvatar" ),
                ServerVisibility = Argument( "-avatarVisibility" ),
                ServerName = Argument( "-avatarServerName" ),
            };

            // Exporting the same avatar again updates it on the server, unless told otherwise
            if ( settings.ServerAvatarId == "new" ) settings.ServerAvatarId = null;
            else if ( !string.IsNullOrEmpty( server ) && string.IsNullOrEmpty( settings.ServerAvatarId ) && AvatarServer.CleanUrl( server, out _ ) is string url )
            {
                settings.ServerAvatarId = AvatarServer.RememberedAvatar( url, AvatarExporter.CleanName( settings.AvatarName ) );
                settings.ServerAvatarIsRemembered = settings.ServerAvatarId != null;
            }

            if ( float.TryParse( Argument( "-avatarPictureAngle" ), NumberStyles.Float, CultureInfo.InvariantCulture, out var angle ) ) settings.Picture.Angle = angle;
            if ( Argument( "-avatarExclude" ) is string excluded )
            {
                settings.ExcludedControls.AddRange( excluded.Split( new[] { ';' }, StringSplitOptions.RemoveEmptyEntries ).Select( path => path.Trim().Trim( '/' ) ) );
            }

            switch ( Argument( "-avatarQuality" ) )
            {
                case null: break;
                case "light": settings.MaxTextureSize = 1024; break;
                case "standard": settings.MaxTextureSize = 2048; break;
                case "high": settings.MaxTextureSize = 4096; break;
                default:
                    report.Error( "-avatarQuality is light, standard or high." );
                    return report;
            }

            if ( int.TryParse( Argument( "-avatarMaxTexture" ), out var maxTexture ) ) settings.MaxTextureSize = maxTexture;
            return Flag( "-avatarCheck" ) ? Check( settings ) : AvatarExporter.Export( settings );
        }
    }
}
