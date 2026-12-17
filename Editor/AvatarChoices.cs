using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// What the person chose for one avatar, remembered for its next export in the editor's preferences of this machine:
    /// nothing of it goes into the scene or the project.
    /// </summary>
    [Serializable]
    internal sealed class AvatarChoices
    {
        private const string Pref = "VRChatToSbox.Avatar.";

        /// <summary>File and folder name. The same one again updates the avatar.</summary>
        public string Name;

        /// <summary>The name players see on an avatar server.</summary>
        public string ServerName;

        public int MaxTextureSize = 2048;
        public List<string> Excluded = new List<string>();
        public PictureView Picture = new PictureView();
        public bool TakePicture = true;
        public bool RunBuildTools = true;
        public bool RunOptimizers;
        public bool ApplyDefaultToggles = true;
        public bool ExportBlendShapes = true;
        public bool ExportToggles = true;

        /// <summary>The size of the last export, and the largest texture it was made with: better than any estimate.</summary>
        public long LastSize;
        public int LastTextureSize;

        public static AvatarChoices Load( GameObject avatar )
        {
            var choices = new AvatarChoices();
            if ( avatar == null ) return choices;

            var saved = EditorPrefs.GetString( Key( avatar ), "" );
            if ( saved.Length > 0 )
            {
                try
                {
                    JsonUtility.FromJsonOverwrite( saved, choices );
                }
                catch ( ArgumentException )
                {
                    choices = new AvatarChoices();
                }
            }

            if ( string.IsNullOrEmpty( choices.Name ) ) choices.Name = AvatarExporter.CleanName( avatar.name );
            if ( string.IsNullOrEmpty( choices.ServerName ) ) choices.ServerName = avatar.name;
            choices.MaxTextureSize = Mathf.Clamp( choices.MaxTextureSize, 256, 8192 );
            return choices;
        }

        public void Save( GameObject avatar )
        {
            if ( avatar != null ) EditorPrefs.SetString( Key( avatar ), JsonUtility.ToJson( this ) );
        }

        public void Forget( GameObject avatar )
        {
            if ( avatar != null ) EditorPrefs.DeleteKey( Key( avatar ) );
        }

        // The object's place in its scene. In a scene that was never saved it has none: its name then
        private static string Key( GameObject avatar )
        {
            var id = GlobalObjectId.GetGlobalObjectIdSlow( avatar );
            return Pref + ( id.assetGUID.Empty() ? avatar.name : id.ToString() );
        }

        public ExportSettings ToSettings( GameObject avatar )
        {
            return new ExportSettings
            {
                Avatar = avatar,
                AvatarName = Name,
                MaxTextureSize = MaxTextureSize,
                ExcludedControls = new List<string>( Excluded ),
                Picture = Picture,
                TakePicture = TakePicture,
                RunBuildTools = RunBuildTools,
                RunOptimizers = RunOptimizers,
                ApplyDefaultToggles = ApplyDefaultToggles,
                ExportBlendShapes = ExportBlendShapes,
                ExportToggles = ExportToggles,
            };
        }

        /// <summary>
        /// About how large the bundle will be. An earlier export of this avatar says how far off the estimate is.
        /// </summary>
        public long Estimate( AvatarFacts facts, int maxTexture )
        {
            if ( facts == null ) return 0;
            if ( LastSize > 0 && maxTexture == LastTextureSize ) return LastSize;

            var estimate = facts.EstimateBytes( maxTexture );
            if ( LastSize <= 0 || LastTextureSize <= 0 ) return estimate;
            var before = Math.Max( 1L, facts.EstimateBytes( LastTextureSize ) );
            return (long)( estimate * Math.Min( 4.0, Math.Max( 0.25, LastSize / (double)before ) ) );
        }
    }
}
