using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// The export from start to end: copy the avatar, build it like an upload, then write its model, materials, textures
    /// and avatar file into the s&amp;box project.
    /// </summary>
    public static class AvatarExporter
    {
        /// <summary>This package's version, the one of package.json.</summary>
        public const string Version = "0.3.0";

        public const string AvatarExtension = ".vrcav";

        /// <summary>A folder and file name the engine takes: lower case letters, digits and underscores.</summary>
        public static string CleanName( string name )
        {
            return NameTable.Clean( name, "avatar" ).ToLowerInvariant();
        }

        /// <summary>The Assets folder of an s&amp;box project, from the project's folder, its .sbproj or the Assets folder itself.</summary>
        public static string FindAssetsFolder( string path )
        {
            if ( string.IsNullOrEmpty( path ) ) return null;
            if ( File.Exists( path ) ) path = Path.GetDirectoryName( path );
            if ( !Directory.Exists( path ) ) return null;
            if ( Directory.GetFiles( path, "*.sbproj" ).Length > 0 ) return Path.Combine( path, "Assets" );

            var parent = Path.GetDirectoryName( path.TrimEnd( '/', '\\' ) );
            var isAssets = string.Equals( Path.GetFileName( path.TrimEnd( '/', '\\' ) ), "Assets", StringComparison.OrdinalIgnoreCase );
            if ( isAssets && parent != null && Directory.GetFiles( parent, "*.sbproj" ).Length > 0 ) return path;
            return null;
        }

        /// <summary>
        /// Runs an export. Cancelled or failed, it leaves nothing behind: not the copy of the avatar, not a temporary file,
        /// and what an earlier export wrote stays as it was.
        /// </summary>
        public static ExportReport Export( ExportSettings settings )
        {
            var report = new ExportReport();
            using ( var workspace = new ExportWorkspace() )
            {
                try
                {
                    Run( settings, workspace, report );
                }
                catch ( OperationCanceledException )
                {
                    report.Cancelled = true;
                    report.Fail( "problem.cancelled" );
                }
                catch ( Exception e )
                {
                    Debug.LogException( e );
                    if ( IsDiskFull( e ) ) report.Fail( "problem.disk_full" );
                    else if ( e is IOException || e is UnauthorizedAccessException ) report.Fail( "problem.file", e.Message );
                    else if ( e is OutOfMemoryException ) report.Fail( "problem.memory" );
                    else report.Fail( "problem.unexpected", e.GetType().Name, e.Message );
                }

                if ( report.Errors.Count > 0 )
                {
                    report.Success = false;
                    report.Studio?.Dispose();
                    report.Studio = null;
                }
            }

            return report;
        }

        private static bool IsDiskFull( Exception e )
        {
            // ERROR_DISK_FULL and ERROR_HANDLE_DISK_FULL
            return e is IOException && ( ( e.HResult & 0xFFFF ) == 112 || ( e.HResult & 0xFFFF ) == 39 );
        }

        private static void Run( ExportSettings settings, ExportWorkspace workspace, ExportReport report )
        {
            // What cannot work is refused before two minutes of export, not after
            var upload = !string.IsNullOrEmpty( settings.ServerUrl );
            string server = null;
            if ( upload )
            {
                server = AvatarServer.CleanUrl( settings.ServerUrl, out var problem );
                if ( server == null ) report.Error( problem ?? "No avatar server to upload to." );
                else if ( AvatarServer.Token( server ) == null ) report.Fail( "problem.not_linked" );
            }

            var give = settings.Game != null;
            if ( give && !settings.Game.IsSandbox && !Directory.Exists( settings.Game.ImportFolder ) ) report.Fail( "problem.no_game_folder", settings.Game.ImportFolder );

            var bundle = upload || give || !string.IsNullOrEmpty( settings.BundlePath );
            if ( settings.Avatar == null ) report.Fail( "problem.no_avatar" );
            if ( !bundle && ( string.IsNullOrEmpty( settings.SboxAssetsFolder ) || !Directory.Exists( Path.GetDirectoryName( settings.SboxAssetsFolder.TrimEnd( '/', '\\' ) ) ) ) )
            {
                report.Fail( "problem.no_project" );
            }

            if ( report.Errors.Count > 0 ) return;

            var name = CleanName( string.IsNullOrEmpty( settings.AvatarName ) ? settings.Avatar.name : settings.AvatarName );
            settings.AvatarName = name;
            settings.ServerUrl = server;

            ExportProgress.Report( ExportStep.Build, AvatarPreprocessor.ToolNames( settings ) );
            workspace.Copy = AvatarPreprocessor.Copy( settings.Avatar );
            if ( !AvatarPreprocessor.Build( workspace.Copy, settings, report ) ) return;

            var copy = workspace.Copy;
            ExportProgress.Report( ExportStep.Read );
            if ( settings.ApplyDefaultToggles ) AnimatorDefaults.Apply( copy, report );
            ExportProgress.Report( ExportStep.Read, null, 0.6f );
            var data = AvatarData.Collect( copy, report );

            // A bundle keeps what can change while the avatar is worn. The model of an s&box project is the avatar as it
            // loads, with everything that is hidden then left out.
            var use = new AvatarUse();
            AnimatorExporter animator = null;
            if ( bundle )
            {
                if ( settings.ExportToggles ) animator = AnimatorExporter.Collect( copy, data, use, settings, report );
                data.Note( copy, use );
            }

            ExportProgress.Report( ExportStep.Model );
            var model = ModelBuilder.Build( copy, data.RequiredBones(), use, bundle, settings, report );
            if ( report.Errors.Count > 0 ) return;
            if ( model.Meshes.Count == 0 )
            {
                report.Fail( "problem.empty" );
                return;
            }

            if ( bundle ) RunBundle( settings, workspace, data, model, use, animator, report );
            else RunProject( settings, workspace, data, model, report );
        }

        // One file, left where it was asked for, given to a game or sent to a server
        private static void RunBundle( ExportSettings settings, ExportWorkspace workspace, AvatarData data, ModelData model, AvatarUse use, AnimatorExporter animator, ExportReport report )
        {
            var upload = !string.IsNullOrEmpty( settings.ServerUrl );
            var written = Path.Combine( workspace.Folder, "avatar.vrcbundle" );
            if ( !WriteBundle( written, settings, data, model, use, animator, report ) ) return;

            byte[] jpeg = null;
            if ( settings.Game != null || upload )
            {
                TakePicture( settings, workspace.Copy, report );
                jpeg = AvatarPicture.AsJpeg( report.Picture );
            }

            ExportProgress.Report( ExportStep.HandOver );
            if ( !string.IsNullOrEmpty( settings.BundlePath ) )
            {
                report.BundlePath = Path.GetFullPath( settings.BundlePath );
                report.OutputFolder = Path.GetDirectoryName( report.BundlePath );
                Directory.CreateDirectory( report.OutputFolder );
                File.Copy( written, report.BundlePath, true );
            }

            if ( settings.Game != null )
            {
                var given = written;
                if ( settings.Game.IsSandbox )
                {
                    given = Path.Combine( workspace.Folder, "avatar" + SandboxFile.Extension );
                    if ( !SandboxFile.Write( written, given, report ) ) return;
                }

                var left = GameFolder.Give( settings.Game, settings.AvatarName, given, jpeg );
                if ( settings.ShowInGame && !settings.Game.IsSandbox ) GameFolder.AskToShow( settings.Game, settings.AvatarName );
                report.Game = settings.Game;
                report.OutputFolder = settings.Game.ImportFolder;
                report.OutputFile = left;
                report.Info( $"Left for {settings.Game.Title}: {Path.GetFileName( left )}." );
            }

            if ( upload ) Upload( written, settings, report, jpeg );
            report.Success = report.Errors.Count == 0;
        }

        // The files of an s&box project. They are written aside first: the project only changes once they are all there.
        private static void RunProject( ExportSettings settings, ExportWorkspace workspace, AvatarData data, ModelData model, ExportReport report )
        {
            var name = settings.AvatarName;
            var relative = settings.RelativeFolder;
            var folder = Path.Combine( settings.SboxAssetsFolder, "avatars", name );
            var aside = Path.Combine( workspace.Folder, name );
            Directory.CreateDirectory( aside );
            report.OutputFolder = folder;

            var materials = WriteMaterials( model, settings, aside, relative, report );

            ExportProgress.Report( ExportStep.Write );
            DmxWriter.Write( Path.Combine( aside, name + ".dmx" ), model, material => materials[material] );

            var visemes = data.VisemeShapes?.Take( VmdlWriter.VisemeFrames.Length ).Select( shape => model.MorphName( data.VisemeMesh, shape ) ?? "" ).ToList();
            if ( visemes != null && visemes.All( string.IsNullOrEmpty ) ) visemes = null;
            var remaps = materials.Values.Distinct().OrderBy( n => n, StringComparer.Ordinal )
                .Select( n => new KeyValuePair<string, string>( n, relative + "/materials/" + n + ".vmat" ) ).ToList();
            WriteText( Path.Combine( aside, name + ".vmdl" ), VmdlWriter.Build( relative + "/" + name + ".dmx", remaps, visemes ) );
            WriteText( Path.Combine( aside, name + AvatarExtension ), data.ToJson( model, relative + "/" + name + ".vmdl", settings.Avatar.name, report ) );

            TakePicture( settings, workspace.Copy, report );
            if ( report.Picture != null ) File.WriteAllBytes( Path.Combine( aside, AvatarPicture.FileName ), report.Picture );
            if ( report.Errors.Count > 0 ) return;

            ExportProgress.Report( ExportStep.HandOver );
            ClearPreviousExport( folder, name );
            foreach ( var file in Directory.GetFiles( aside, "*", SearchOption.AllDirectories ) )
            {
                var target = Path.Combine( folder, file.Substring( aside.Length ).TrimStart( '/', '\\' ) );
                Directory.CreateDirectory( Path.GetDirectoryName( target ) );
                File.Copy( file, target, true );
            }

            InstallProjectFiles( settings, report );
            Summary( settings, data, model, materials.Values.Distinct().Count(), report );
            if ( model.Bones.Count > 255 ) report.Warn( $"The avatar has {model.Bones.Count} bones. It is a lot for one model: remove what the avatar does not need if it does not compile." );
            report.Success = true;
        }

        private static void TakePicture( ExportSettings settings, GameObject copy, ExportReport report )
        {
            if ( !settings.TakePicture ) return;

            ExportProgress.Report( ExportStep.Picture );
            report.Picture = AvatarPicture.Take( copy, settings.Picture, report );
            if ( !settings.KeepStudio ) return;

            try
            {
                report.Studio = AvatarStudio.Open( copy );
            }
            catch ( Exception e )
            {
                // The picture is there; it only cannot be taken again
                Debug.LogException( e );
            }
        }

        private static void Upload( string bundle, ExportSettings settings, ExportReport report, byte[] picture )
        {
            try
            {
                var bytes = File.ReadAllBytes( bundle );
                var megabytes = ( bytes.Length / ( 1024f * 1024f ) ).ToString( "0.0", System.Globalization.CultureInfo.InvariantCulture );

                var info = AvatarServer.ReadInfo( settings.ServerUrl );
                if ( info.MaxBundleBytes > 0 && bytes.Length > info.MaxBundleBytes )
                {
                    report.Error( $"The avatar is {megabytes} MB and '{info.Name}' takes {info.MaxBundleBytes / ( 1024 * 1024 )} MB at most. Lower 'Largest texture' and export again." );
                    return;
                }

                var name = string.IsNullOrEmpty( settings.ServerName ) ? settings.Avatar.name : settings.ServerName;
                Action<float> progress = sent => ExportProgress.Report( ExportStep.HandOver, $"{megabytes} MB, {info.Name}", sent );

                ServerAvatar uploaded;
                try
                {
                    uploaded = AvatarServer.Upload( settings.ServerUrl, settings.ServerAvatarId, name, settings.ServerVisibility, bytes, progress );
                }
                catch ( AvatarServerException e ) when ( e.Code == "no_avatar" && settings.ServerAvatarIsRemembered )
                {
                    // The avatar this machine remembered was deleted from the server since
                    uploaded = AvatarServer.Upload( settings.ServerUrl, null, name, settings.ServerVisibility, bytes, progress );
                }

                report.Uploaded = uploaded;
                AvatarServer.RememberAvatar( settings.ServerUrl, settings.AvatarName, uploaded.id );
                report.Info( $"Uploaded to '{info.Name}' as avatar {uploaded.id}, version {uploaded.version} ({uploaded.visibility})." );

                // The avatar is on the server whatever happens to its picture
                if ( picture != null )
                {
                    try
                    {
                        AvatarServer.SetPicture( settings.ServerUrl, uploaded.id, picture, "image/jpeg" );
                        report.Info( "A picture of the avatar was sent with it." );
                    }
                    catch ( AvatarServerException e )
                    {
                        report.Warn( "The avatar was uploaded without its picture: " + e.Message );
                    }
                }
            }
            catch ( AvatarServerException e )
            {
                report.Error( "The avatar was exported but not uploaded: " + e.Message );
            }
        }

        private static void Summary( ExportSettings settings, AvatarData data, ModelData model, int materials, ExportReport report )
        {
            foreach ( var mesh in model.Meshes.OrderByDescending( m => m.Positions.Length ) )
            {
                report.Info( $"Mesh '{mesh.Name}': {mesh.Positions.Length} vertices, {mesh.Morphs.Count} blend shapes." );
            }

            report.Meshes = model.Meshes.Count;
            report.Vertices = model.VertexCount;
            report.Triangles = model.TriangleCount;
            report.Bones = model.Bones.Count;
            report.BlendShapes = model.MorphNames.Count;
            report.Materials = materials;
            report.PhysBones = data.PhysBones.Count;
            report.Info( $"Exported '{settings.Avatar.name}': {model.Meshes.Count} meshes, {model.VertexCount} vertices, {model.TriangleCount} triangles, " +
                $"{model.Bones.Count} bones, {model.MorphNames.Count} blend shapes, {materials} materials, {data.PhysBones.Count} PhysBones." );
        }

        /// <summary>
        /// The avatar as one bundle: the same meshes, materials and description as the files written into an s&amp;box
        /// project, with numbers where those have names.
        /// </summary>
        private static bool WriteBundle( string path, ExportSettings settings, AvatarData data, ModelData model, AvatarUse use, AnimatorExporter animator, ExportReport report )
        {
            var textures = new TextureExporter( settings.MaxTextureSize, report );
            var withMorphs = new HashSet<Material>();
            var ordered = model.Materials;
            foreach ( var mesh in model.Meshes )
            {
                if ( mesh.Morphs.Count > 0 ) withMorphs.UnionWith( mesh.SubMeshes.Select( s => s.Material ) );
            }

            withMorphs.UnionWith( use.ExtraMaterials );

            var materials = new Dictionary<Material, Vmat>();
            for ( var i = 0; i < ordered.Count; i++ )
            {
                ExportProgress.Report( ExportStep.Materials, $"{ReportText.MaterialName( ordered[i].name )} ({i + 1}/{ordered.Count})", (float)i / ordered.Count );
                materials[ordered[i]] = MaterialConverter.Convert( ordered[i], textures, withMorphs.Contains( ordered[i] ), use.PropertiesOf( ordered[i] ), report );
            }

            ExportProgress.Report( ExportStep.Write );
            var info = data.ToJson( model, "", settings.Avatar.name, report, json =>
            {
                WriteLook( json, model, use );
                animator?.Write( json, model, textures, report );
            } );
            var bytes = BundleWriter.Build( model, materials, textures.Bundled, info, report );
            if ( bytes == null || report.Errors.Count > 0 ) return false;

            ExportProgress.Report( ExportStep.Write, null, 0.9f );
            File.WriteAllBytes( path, bytes );
            report.Size = bytes.Length;

            Summary( settings, data, model, ordered.Count, report );
            report.Info( "Bundle written: " + ( bytes.Length / ( 1024f * 1024f ) ).ToString( "0.0", System.Globalization.CultureInfo.InvariantCulture ) + " MB." );
            return true;
        }

        // Which object and which materials each mesh has, so a game can hide it and change it
        private static void WriteLook( JsonText json, ModelData model, AvatarUse use )
        {
            json.Value( "Format", BundleWriter.Version );
            model.Objects.Write( json );

            json.OpenArray( "Renderers" );
            foreach ( var mesh in model.Meshes )
            {
                var slots = Enumerable.Repeat( -1, mesh.SubMeshes.Max( s => s.Slot ) + 1 ).ToList();
                foreach ( var subMesh in mesh.SubMeshes ) slots[subMesh.Slot] = model.MaterialIndex( subMesh.Material );

                json.OpenObject( null );
                json.Value( "Object", model.Objects.IndexOf( mesh.Source.transform ) );
                json.Value( "Enabled", mesh.Source.enabled );
                json.Ints( "Slots", slots );
                json.Value( "OwnMaterials", use.AnimatedMaterials.Contains( mesh.Source ) );
                json.Close();
            }

            json.Close();
            json.Floats( "MorphDefaults", model.MorphDefaults );
        }

        private static void WriteText( string path, string text )
        {
            File.WriteAllText( path, text, new UTF8Encoding( false ) );
        }

        // What an earlier export of the same avatar left, its picture too: only inside a folder this exporter made
        private static void ClearPreviousExport( string folder, string name )
        {
            if ( !File.Exists( Path.Combine( folder, name + AvatarExtension ) ) ) return;
            foreach ( var sub in new[] { "materials", "textures" } )
            {
                var path = Path.Combine( folder, sub );
                if ( Directory.Exists( path ) ) Directory.Delete( path, true );
            }

            var picture = Path.Combine( folder, AvatarPicture.FileName );
            if ( File.Exists( picture ) ) File.Delete( picture );
        }

        private static Dictionary<Material, string> WriteMaterials( ModelData model, ExportSettings settings, string folder, string relative, ExportReport report )
        {
            var textures = new TextureExporter( Path.Combine( folder, "textures" ), relative + "/textures", settings.MaxTextureSize, report );
            var names = new NameTable();
            var result = new Dictionary<Material, string>();
            var withMorphs = new HashSet<Material>();
            var ordered = new List<Material>();

            foreach ( var mesh in model.Meshes )
            {
                foreach ( var subMesh in mesh.SubMeshes )
                {
                    if ( mesh.Morphs.Count > 0 ) withMorphs.Add( subMesh.Material );
                    if ( result.ContainsKey( subMesh.Material ) ) continue;
                    result[subMesh.Material] = names.Unique( subMesh.Material.name, "material" ).ToLowerInvariant();
                    ordered.Add( subMesh.Material );
                }
            }

            var materialFolder = Path.Combine( folder, "materials" );
            Directory.CreateDirectory( materialFolder );
            for ( var i = 0; i < ordered.Count; i++ )
            {
                var material = ordered[i];
                ExportProgress.Report( ExportStep.Materials, $"{ReportText.MaterialName( material.name )} ({i + 1}/{ordered.Count})", (float)i / ordered.Count );
                var vmat = MaterialConverter.Convert( material, textures, withMorphs.Contains( material ), null, report );
                WriteText( Path.Combine( materialFolder, result[material] + ".vmat" ), vmat.Build() );
            }

            return result;
        }

        /// <summary>
        /// The package's folder of files for the s&amp;box project. Each file carries a .txt suffix, so Unity imports it as
        /// text and does not try to compile s&amp;box code or an s&amp;box shader; the suffix is dropped when the file is
        /// installed. Works for a package in Packages/ and for one imported into Assets/ from a .unitypackage.
        /// </summary>
        public static string ProjectFilesFolder()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly( typeof( AvatarExporter ).Assembly );
            if ( package != null ) return Path.Combine( package.resolvedPath, ProjectFilesName );

            var script = AssetDatabase.FindAssets( "t:Script AvatarExporter" ).Select( AssetDatabase.GUIDToAssetPath )
                .FirstOrDefault( p => p.EndsWith( "/Editor/AvatarExporter.cs", StringComparison.Ordinal ) );
            return script != null ? Path.Combine( Path.GetDirectoryName( Path.GetDirectoryName( script ) ), ProjectFilesName ) : null;
        }

        private const string ProjectFilesName = "Sbox";
        private const string ProjectFileSuffix = ".txt";

        // The toon shader the materials use, and the avatar code, for a project that does not have them yet
        private static void InstallProjectFiles( ExportSettings settings, ExportReport report )
        {
            var source = ProjectFilesFolder();
            if ( source == null || !Directory.Exists( source ) )
            {
                report.Warn( "The package's Sbox folder was not found: copy the VRC Toon shader into the s&box project by hand." );
                return;
            }

            var project = Path.GetDirectoryName( settings.SboxAssetsFolder.TrimEnd( '/', '\\' ) );
            foreach ( var file in Directory.GetFiles( source, "*" + ProjectFileSuffix, SearchOption.AllDirectories ) )
            {
                var relative = file.Substring( source.Length ).TrimStart( '/', '\\' );
                var target = Path.Combine( project, relative.Substring( 0, relative.Length - ProjectFileSuffix.Length ) );
                if ( File.Exists( target ) && !settings.UpdateProjectFiles ) continue;
                if ( File.Exists( target ) && File.ReadAllText( target ) == File.ReadAllText( file ) ) continue;
                Directory.CreateDirectory( Path.GetDirectoryName( target ) );
                File.Copy( file, target, true );
                report.Info( "Installed " + target.Substring( project.Length + 1 ).Replace( '\\', '/' ) + " in the s&box project." );
            }
        }
    }
}
