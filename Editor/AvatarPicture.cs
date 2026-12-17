using System;
using System.IO;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>How the avatar stands in its picture.</summary>
    [Serializable]
    public sealed class PictureView
    {
        public const float UsualAngle = -20f;

        /// <summary>The side the avatar is seen from, in degrees around it. 0 is right in front.</summary>
        public float Angle = UsualAngle;

        /// <summary>The head and shoulders instead of the whole body.</summary>
        public bool Bust;

        /// <summary>An image of the person's own (PNG or JPEG), used in place of a picture of the avatar.</summary>
        public string File;
    }

    /// <summary>
    /// A picture of the avatar for a game's menus: the avatar alone in front of a plain background, arms lowered.
    /// </summary>
    public static class AvatarPicture
    {
        /// <summary>The file next to an avatar exported into an s&amp;box project.</summary>
        public const string FileName = "thumbnail.png";

        /// <summary>Width and height, in pixels.</summary>
        public const int Size = 512;

        private const long LargestFile = 64 * 1024 * 1024;

        /// <summary>
        /// The picture as a PNG file, or null when it could not be taken: an export goes on without it.
        /// </summary>
        /// <param name="avatar">The built copy of the avatar. It is only read.</param>
        public static byte[] Take( GameObject avatar, PictureView view, ExportReport report )
        {
            if ( !string.IsNullOrEmpty( view?.File ) )
            {
                var chosen = FromFile( view.File );
                if ( chosen != null ) return chosen;
                report.Warn( "The image chosen for the avatar could not be read: a picture of the avatar is used." );
            }

            try
            {
                using ( var studio = AvatarStudio.Open( avatar ) )
                {
                    if ( studio != null ) return studio.Png( view );
                }

                report.Warn( "No picture of the avatar was taken: nothing of it is drawn." );
            }
            catch ( Exception e )
            {
                report.Warn( $"No picture of the avatar was taken: {e.GetType().Name}: {e.Message}" );
            }

            return null;
        }

        /// <summary>
        /// The same picture as a JPEG file, which is several times smaller: what a game and an avatar server are given.
        /// </summary>
        public static byte[] AsJpeg( byte[] png )
        {
            if ( png == null ) return null;

            var texture = new Texture2D( 2, 2, TextureFormat.RGB24, false );
            try
            {
                return texture.LoadImage( png ) ? texture.EncodeToJPG( 92 ) : null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate( texture );
            }
        }

        /// <summary>
        /// An image of this machine as a picture: its middle square, at <see cref="Size"/>. Null when it is not a PNG or
        /// JPEG file that can be read.
        /// </summary>
        public static byte[] FromFile( string path )
        {
            var source = Load( path );
            if ( source == null ) return null;

            var target = RenderTexture.GetTemporary( Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB );
            var previous = RenderTexture.active;
            var square = new Texture2D( Size, Size, TextureFormat.RGB24, false );
            try
            {
                source.wrapMode = TextureWrapMode.Clamp;
                var side = Mathf.Min( source.width, source.height );
                var scale = new Vector2( (float)side / source.width, (float)side / source.height );

                // A portrait keeps its upper part, where the face is
                var offset = new Vector2( ( 1f - scale.x ) * 0.5f, ( 1f - scale.y ) * 0.8f );
                Graphics.Blit( source, target, scale, offset );
                RenderTexture.active = target;
                square.ReadPixels( new Rect( 0, 0, Size, Size ), 0, 0, false );
                square.Apply( false, false );
                return square.EncodeToPNG();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary( target );
                UnityEngine.Object.DestroyImmediate( square );
                UnityEngine.Object.DestroyImmediate( source );
            }
        }

        private static Texture2D Load( string path )
        {
            byte[] bytes;
            try
            {
                if ( !File.Exists( path ) || new FileInfo( path ).Length > LargestFile ) return null;
                bytes = File.ReadAllBytes( path );
            }
            catch ( Exception e ) when ( e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException )
            {
                return null;
            }

            var texture = new Texture2D( 2, 2, TextureFormat.RGBA32, true ) { hideFlags = HideFlags.HideAndDontSave };
            if ( texture.LoadImage( bytes ) ) return texture;
            UnityEngine.Object.DestroyImmediate( texture );
            return null;
        }
    }
}
