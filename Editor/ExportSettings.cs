using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// What one export is asked to do.
    /// </summary>
    [Serializable]
    public sealed class ExportSettings
    {
        /// <summary>The avatar's root in the scene (it has the Animator).</summary>
        public GameObject Avatar;

        /// <summary>The s&amp;box project's Assets folder, absolute.</summary>
        public string SboxAssetsFolder;

        /// <summary>Folder name and file name of the avatar inside the project: letters, digits and underscores.</summary>
        public string AvatarName;

        /// <summary>Run VRCFury, NDMF and the other VRChat build hooks on the copy before reading it.</summary>
        public bool RunBuildTools = true;

        /// <summary>Let avatar optimizers that merge meshes and replace shaders run. Off keeps the Poiyomi materials readable.</summary>
        public bool RunOptimizers = false;

        /// <summary>
        /// Play the avatar's FX controller to its resting state first, so the outfit exported is the one the avatar
        /// loads with in VRChat and not everything that is enabled in the scene.
        /// </summary>
        public bool ApplyDefaultToggles = true;

        /// <summary>
        /// Export what the avatar's menu and gestures can change (outfits, faces, colours), for a bundle: everything the FX
        /// controller can show goes into it, hidden until it is chosen.
        /// </summary>
        public bool ExportToggles = true;

        /// <summary>
        /// The entries of the avatar's menu that are left out, by their path (<see cref="MenuControl.Path"/>). A sub menu
        /// takes everything under it along.
        /// </summary>
        public List<string> ExcludedControls = new List<string>();

        /// <summary>Whether a menu entry, or a sub menu it is in, is left out.</summary>
        public bool IsExcluded( string path )
        {
            foreach ( var excluded in ExcludedControls )
            {
                if ( path == excluded || path.StartsWith( excluded + "/", StringComparison.Ordinal ) ) return true;
            }

            return false;
        }

        /// <summary>Textures larger than this are scaled down.</summary>
        public int MaxTextureSize = 2048;

        /// <summary>Export the blend shapes as morphs.</summary>
        public bool ExportBlendShapes = true;

        /// <summary>When set, only the blend shapes with these names are exported.</summary>
        [NonSerialized] public HashSet<string> BlendShapeFilter;

        /// <summary>
        /// Take a picture of the avatar for a game's menus: <see cref="AvatarPicture.FileName"/> next to an avatar written
        /// into an s&amp;box project, or sent to the avatar server after the avatar.
        /// </summary>
        public bool TakePicture = true;

        /// <summary>How the avatar stands in its picture, or the image used instead.</summary>
        public PictureView Picture = new PictureView();

        /// <summary>
        /// Keep the avatar standing for another picture after the export: <see cref="ExportReport.Studio"/>, which the
        /// caller disposes of.
        /// </summary>
        [NonSerialized] internal bool KeepStudio;

        /// <summary>Blend shapes that move no vertex further than this (in metres) are dropped.</summary>
        public float BlendShapeEpsilon = 0.00001f;

        /// <summary>
        /// Replace the toon shader and the avatar code of the s&amp;box project with the package's when they differ. Off, they
        /// are only installed when missing.
        /// </summary>
        public bool UpdateProjectFiles = false;

        /// <summary>
        /// When set, the avatar is written as one bundle to this file, for an avatar server, and nothing is written into an
        /// s&amp;box project.
        /// </summary>
        public string BundlePath;

        /// <summary>
        /// When set, the avatar is written as a bundle into this game's import folder (<see cref="VRChatToSbox.GameFolder"/>),
        /// where the player finds it in the game. Nothing is written into an s&amp;box project.
        /// </summary>
        [NonSerialized] public SboxGame Game;

        /// <summary>
        /// Ask the game to open its avatar menu on this avatar, now or when it starts next. It opens a page: publishing
        /// stays the player's click.
        /// </summary>
        public bool ShowInGame;

        /// <summary>
        /// When set, the avatar is written as a bundle and sent to the avatar server at this address, as the player this
        /// Unity is linked as (<see cref="AvatarServer"/>). Nothing is written into an s&amp;box project.
        /// </summary>
        public string ServerUrl;

        /// <summary>The avatar on the server this export is the next version of. Empty: a new avatar.</summary>
        public string ServerAvatarId;

        /// <summary>
        /// <see cref="ServerAvatarId"/> is what this machine remembers of an earlier upload, not what a person chose: when
        /// the server no longer has that avatar, a new one is made.
        /// </summary>
        public bool ServerAvatarIsRemembered;

        /// <summary>Who may wear the uploaded avatar: "private" (its owner) or "public". Empty leaves an existing avatar's as it is.</summary>
        public string ServerVisibility;

        /// <summary>The avatar's name on the server, which players see. Empty: the object's name in Unity.</summary>
        public string ServerName;

        /// <summary>The folder the avatar's files go in, relative to Assets.</summary>
        public string RelativeFolder => "avatars/" + AvatarName;
    }

    /// <summary>
    /// An entry of the avatar's menu, as the window lists it: <c>AnimatorExporter.ListControls( avatar )</c> returns the
    /// ones of the first page.
    /// </summary>
    public sealed class MenuControl
    {
        /// <summary>The names from the first page down to this entry, joined by "/": see <see cref="Join"/>.</summary>
        public string Path;

        /// <summary>The entry's name as the menu shows it, without its formatting marks.</summary>
        public string Name;

        public bool IsSubMenu;

        /// <summary>It belongs to an adult system or is marked as adult: it is never exported, whatever is asked.</summary>
        public bool IsAdult;

        public readonly List<MenuControl> Children = new List<MenuControl>();

        /// <summary>The path of an entry in a sub menu. A "/" of its own name is written as another sign.</summary>
        public static string Join( string parent, string name )
        {
            name = ( name ?? "" ).Replace( '/', '\u2215' );
            return string.IsNullOrEmpty( parent ) ? name : parent + "/" + name;
        }
    }

    /// <summary>
    /// What an export did, for the window and the batch entry point.
    /// </summary>
    public sealed class ExportReport
    {
        public bool Success;

        /// <summary>The person stopped it. Nothing was changed.</summary>
        public bool Cancelled;

        public string OutputFolder;

        /// <summary>The bundle left for a game, which the game deletes once it has published it.</summary>
        public string OutputFile;

        /// <summary>The size in bytes of the file that was made, 0 for an export into a project.</summary>
        public long Size;

        public int Meshes;
        public int Vertices;
        public int Triangles;
        public int Bones;
        public int BlendShapes;
        public int Materials;
        public int PhysBones;

        /// <summary>The avatar's picture as a PNG file, when one was taken.</summary>
        public byte[] Picture;

        /// <summary>The avatar still standing for another picture, when it was asked for.</summary>
        internal AvatarStudio Studio;

        /// <summary>The bundle's file, when one was written.</summary>
        public string BundlePath;

        /// <summary>The game the bundle was left for, when there is one.</summary>
        public SboxGame Game;

        /// <summary>The avatar on the server, when one was uploaded.</summary>
        public ServerAvatar Uploaded;
        public readonly List<string> Infos = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Errors = new List<string>();

        public void Info( string text ) { Infos.Add( text ); Debug.Log( "[Avatar export] " + text ); }
        public void Warn( string text ) { if ( !Warnings.Contains( text ) ) { Warnings.Add( text ); Debug.LogWarning( "[Avatar export] " + text ); } }
        public void Error( string text ) { Errors.Add( text ); Debug.LogError( "[Avatar export] " + text ); }

        /// <summary>The errors that have words in <see cref="Texts"/>, for a window in the person's language.</summary>
        internal readonly List<KeyValuePair<string, object[]>> Problems = new List<KeyValuePair<string, object[]>>();

        /// <summary>An error by its key in <see cref="Texts"/>. Logs and reports are in English.</summary>
        internal void Fail( string key, params object[] values )
        {
            Problems.Add( new KeyValuePair<string, object[]>( key, values ) );
            var text = Texts.In( Texts.English, key, values );
            Errors.Add( text );

            // Asked for: nothing to look into
            if ( Cancelled ) Debug.Log( "[Avatar export] " + text );
            else Debug.LogError( "[Avatar export] " + text );
        }
    }
}
