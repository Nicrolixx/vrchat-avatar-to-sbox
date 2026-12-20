using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    internal enum CheckLevel
    {
        /// <summary>Good to know, nothing to do.</summary>
        Note,

        /// <summary>The avatar is exported, but something of it will be missing or heavy.</summary>
        Warning,

        /// <summary>There is nothing to export until this is solved.</summary>
        Blocking,
    }

    /// <summary>
    /// Something about the avatar or the machine that the person should know before exporting. Its words are in
    /// <see cref="Texts"/>: "check.(Id)" says what, "check.(Id).why" why it matters, "check.(Id).fix" what the button does.
    /// </summary>
    internal sealed class Check
    {
        public string Id;
        public CheckLevel Level;
        public object[] Values = Array.Empty<object>();

        /// <summary>Shows or fixes it. Null when there is nothing to press.</summary>
        public Action Fix;
    }

    /// <summary>Where an avatar goes.</summary>
    internal enum Destination
    {
        Project = 0,
        Server = 1,
        Game = 2,
    }

    internal static class AvatarChecks
    {
        private const int ManyTriangles = 250000;
        private const int ManyBones = 1000;
        private const int SmallestGameLimit = 64;

        /// <summary>What the window knows when it asks.</summary>
        public sealed class Situation
        {
            public GameObject Avatar;

            /// <summary>Null when there is no avatar to look at.</summary>
            public AvatarFacts Facts;

            public AvatarChoices Choices;
            public Destination Destination;
            public SboxGame Game;
            public string ProjectAssets;
            public bool ServerReady;

            public Action PickGame;
            public Action UseLightTextures;
        }

        public static List<Check> Run( Situation now )
        {
            var checks = new List<Check>();
            void Add( CheckLevel level, string id, Action fix = null, params object[] values ) => checks.Add( new Check { Id = id, Level = level, Fix = fix, Values = values } );

            if ( EditorApplication.isPlayingOrWillChangePlaymode ) Add( CheckLevel.Blocking, "playing", () => EditorApplication.isPlaying = false );
            if ( EditorApplication.isCompiling ) Add( CheckLevel.Blocking, "compiling" );

            OfAvatar( now, Add );
            OfDestination( now, Add );

            if ( UpdateCheck.Newer is string newer )
            {
                if ( Updater.Where().Kind == InstallKind.Other ) Add( CheckLevel.Note, "outdated_by_hand", UpdateCheck.OpenPage, newer, UpdateCheck.Installed );
                else Add( CheckLevel.Note, "outdated", () => Updater.Start(), newer, UpdateCheck.Installed );
            }

            return checks.OrderByDescending( c => c.Level ).ToList();
        }

        private delegate void Adder( CheckLevel level, string id, Action fix = null, params object[] values );

        private static void OfAvatar( Situation now, Adder add )
        {
            var avatar = now.Avatar;
            if ( avatar == null )
            {
                add( CheckLevel.Blocking, "no_avatar" );
                return;
            }

            if ( !avatar.scene.IsValid() || EditorUtility.IsPersistent( avatar ) )
            {
                add( CheckLevel.Blocking, "prefab", () => Show( avatar ) );
                return;
            }

            var facts = now.Facts;
            if ( facts == null ) return;

            if ( facts.Meshes == 0 ) add( CheckLevel.Blocking, "no_mesh", () => Show( avatar ) );

            // A game has to move it. A developer may have a use for a model that does not.
            if ( !facts.IsHumanoid ) add( now.Destination == Destination.Project ? CheckLevel.Warning : CheckLevel.Blocking, "humanoid", () => Show( RigOf( avatar ) ) );
            if ( !facts.HasDescriptor ) add( CheckLevel.Warning, AvatarPreprocessor.HasVrcSdk ? "descriptor" : "no_sdk", () => Show( avatar ) );
            else if ( !facts.HasViewPoint ) add( CheckLevel.Warning, "view_point", () => Show( avatar ) );

            if ( facts.MissingScripts.Count > 0 ) add( CheckLevel.Warning, "missing_scripts", () => ShowNext( facts.MissingScripts ), facts.MissingScripts.Count );
            if ( facts.MissingMeshes.Count > 0 ) add( CheckLevel.Warning, "missing_meshes", () => ShowNext( facts.MissingMeshes ), facts.MissingMeshes.Count );
            if ( facts.MissingMaterials.Count > 0 ) add( CheckLevel.Warning, "missing_materials", () => ShowNext( facts.MissingMaterials ), facts.MissingMaterials.Count );

            if ( facts.OtherShaders.Count > 0 )
            {
                var names = facts.OtherShaders.Select( m => m.shader != null ? m.shader.name : "?" ).Distinct().ToList();
                var listed = string.Join( ", ", names.Take( 3 ) ) + ( names.Count > 3 ? "..." : "" );
                add( CheckLevel.Note, "shaders", () => Selection.objects = facts.OtherShaders.Where( m => m != null ).ToArray<UnityEngine.Object>(), facts.OtherShaders.Count, listed );
            }

            if ( facts.AllTriangles > ManyTriangles ) add( CheckLevel.Warning, "triangles", null, Texts.Number( facts.AllTriangles ) );
            if ( facts.Bones > ManyBones ) add( CheckLevel.Warning, "bones", null, Texts.Number( facts.Bones ) );
        }

        private static void OfDestination( Situation now, Adder add )
        {
            var estimate = now.Choices != null ? now.Choices.Estimate( now.Facts, now.Choices.MaxTextureSize ) : 0;
            string target = null;

            switch ( now.Destination )
            {
                case Destination.Game when now.Game == null:
                    add( CheckLevel.Blocking, GameFolder.IsSboxInstalled() ? "no_game" : "no_sbox", now.PickGame );
                    break;

                case Destination.Game:
                    target = now.Game.ImportFolder;
                    if ( now.Game.Format > 0 && now.Game.Format < BundleWriter.Version ) add( CheckLevel.Blocking, "game_old", null, now.Game.Title );
                    if ( now.Game.MaxMegabytes >= SmallestGameLimit && estimate > now.Game.MaxMegabytes * 1048576L )
                    {
                        add( CheckLevel.Warning, "too_large", Lighter( now ), Texts.Size( estimate ), now.Game.Title, now.Game.MaxMegabytes );
                        estimate = 0;
                    }

                    break;

                case Destination.Project:
                    target = now.ProjectAssets;
                    if ( target == null ) add( CheckLevel.Blocking, "no_project" );
                    break;

                case Destination.Server:
                    if ( !now.ServerReady ) add( CheckLevel.Blocking, "no_server" );
                    break;
            }

            if ( now.Destination != Destination.Project && estimate > 150L * 1048576 ) add( CheckLevel.Warning, "heavy", Lighter( now ), Texts.Size( estimate ) );

            // Once among Unity's temporary files and once where it goes
            var needed = Math.Max( estimate * 3, 300L * 1048576 );
            var free = Math.Min( FreeBytes( "Temp" ), FreeBytes( target ) );
            if ( free < needed ) add( CheckLevel.Blocking, "disk", null, Texts.Size( free ), Texts.Size( needed ) );
        }

        private static Action Lighter( Situation now )
        {
            return now.Choices.MaxTextureSize > 1024 ? now.UseLightTextures : null;
        }

        private static long FreeBytes( string path )
        {
            if ( string.IsNullOrEmpty( path ) ) return long.MaxValue;
            try
            {
                return new DriveInfo( Path.GetPathRoot( Path.GetFullPath( path ) ) ).AvailableFreeSpace;
            }
            catch ( Exception )
            {
                // A network folder has no drive to ask
                return long.MaxValue;
            }
        }

        // ------------------------------------------------------------------------------------------------------------

        // The model whose import settings make an avatar humanoid
        private static UnityEngine.Object RigOf( GameObject avatar )
        {
            foreach ( var renderer in avatar.GetComponentsInChildren<SkinnedMeshRenderer>( true ) )
            {
                var path = renderer.sharedMesh != null ? AssetDatabase.GetAssetPath( renderer.sharedMesh ) : null;
                if ( !string.IsNullOrEmpty( path ) && AssetImporter.GetAtPath( path ) is ModelImporter ) return AssetDatabase.LoadMainAssetAtPath( path );
            }

            return avatar;
        }

        private static void Show( UnityEngine.Object thing )
        {
            if ( thing == null ) return;
            Selection.activeObject = thing;
            EditorGUIUtility.PingObject( thing );
        }

        // Pressed again, the next one
        private static void ShowNext( List<GameObject> things )
        {
            var left = things.Where( t => t != null ).ToList();
            if ( left.Count > 0 ) Show( left[( left.IndexOf( Selection.activeGameObject ) + 1 ) % left.Count] );
        }
    }
}
