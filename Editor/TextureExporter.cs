using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace VRChatToSbox
{
    internal enum TextureKind
    {
        /// <summary>Colour with its alpha channel.</summary>
        Color,

        /// <summary>Data read as it is stored: masks, metallic and smoothness.</summary>
        Linear,

        /// <summary>A tangent space normal map, written as plain RGB whatever Unity packed it into.</summary>
        Normal,
    }

    /// <summary>What to change in a texture's pixels on the way out.</summary>
    internal struct TextureEdit
    {
        /// <summary>0 to 3 writes that channel as a grey image, -1 keeps the colours.</summary>
        public int Channel;

        public bool Invert;

        /// <summary>A second texture blended into the alpha channel, as Poiyomi's alpha map does.</summary>
        public Texture AlphaMask;

        /// <summary>1 replace, 2 multiply, 3 add, 4 subtract.</summary>
        public int AlphaMaskMode;

        public bool AlphaMaskInvert;
        public int AlphaMaskChannel;

        /// <summary>Where the mask lies on the image it is worked into.</summary>
        public Vector4 AlphaMaskTiling;

        public float AlphaMaskStrength;
        public float AlphaMaskOffset;

        /// <summary>Where the image lies (scale, then offset), baked in. Zero leaves it as it is.</summary>
        public Vector4 Tiling;

        /// <summary>A second mask laid over the first one, as Poiyomi's shared masks are.</summary>
        public Texture Second;

        public int SecondChannel;

        /// <summary>0 replace, 1 subtract, 2 multiply, 3 divide, 4 the smaller, 5 the larger, 6 the average, 7 add.</summary>
        public int SecondMode;

        public Vector4 SecondTiling;

        /// <summary>Each channel of the result comes from the one named in <see cref="Channels"/>.</summary>
        public bool Packed;

        public Vector4Int Channels;

        /// <summary>For <see cref="Pack"/>: nothing of the image, all white.</summary>
        public const int ChannelWhite = 4;

        /// <summary>For <see cref="Pack"/>: added to a channel to take it the other way round.</summary>
        public const int Inverted = 8;

        /// <summary>An image whose four channels are picked one by one, for maps packed in another order.</summary>
        public static TextureEdit Pack( int r, int g, int b, int a )
        {
            var edit = None;
            edit.Packed = !( r == 0 && g == 1 && b == 2 && a == 3 );
            edit.Channels = new Vector4Int( r, g, b, a );
            return edit;
        }

        public bool Tiles => Tiling != Vector4.zero && Tiling != new Vector4( 1f, 1f, 0f, 0f );

        public static TextureEdit None => new TextureEdit { Channel = -1, AlphaMaskStrength = 1f };

        public static TextureEdit Mask( int channel, bool invert ) => new TextureEdit { Channel = channel, Invert = invert, AlphaMaskStrength = 1f };

        public bool IsNone => Channel < 0 && !Invert && AlphaMask == null && Second == null && !Packed && !Tiles;

        public string Key => string.Format( CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}", Channel, Invert,
            AlphaMask != null ? AlphaMask.GetInstanceID() : 0, AlphaMaskMode, AlphaMaskInvert, AlphaMaskStrength, AlphaMaskOffset,
            ( Tiles ? Tiling.ToString( "R" ) : "" ) + ( AlphaMask != null ? AlphaMaskChannel + AlphaMaskTiling.ToString( "R" ) : "" ),
            ( Second != null ? Second.GetInstanceID() + "," + SecondChannel + "," + SecondMode + "," + SecondTiling.ToString( "R" ) : "" ) + ( Packed ? "," + Channels : "" ) );
    }

    /// <summary>Four numbers: Unity's own stop at three.</summary>
    internal struct Vector4Int
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Z;
        public readonly int W;

        public Vector4Int( int x, int y, int z, int w )
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public override string ToString() => X + "," + Y + "," + Z + "," + W;
    }

    /// <summary>A texture of an avatar bundle: block compressed, with its smaller copies, the top row first.</summary>
    internal sealed class BundledTexture
    {
        public const byte FormatRgba8888 = 1;
        public const byte FormatBc7 = 2;

        public int Width;
        public int Height;
        public byte Format;
        public int MipCount;
        public bool Srgb;
        public byte[] Data;
    }

    /// <summary>
    /// Writes the textures a material uses into the s&amp;box project, once each, and returns the paths a .vmat refers to.
    /// For an avatar bundle the textures are kept in memory instead, and a material refers to them by their number.
    /// </summary>
    internal sealed class TextureExporter
    {
        /// <summary>What a bundled texture's reference starts with, followed by its number.</summary>
        public const string BundleReference = "@";

        /// <summary>The textures of the bundle, when the exporter was made for one.</summary>
        public readonly List<BundledTexture> Bundled;

        private static readonly HashSet<string> CopyableExtensions = new HashSet<string>( StringComparer.OrdinalIgnoreCase ) { ".png", ".jpg", ".jpeg", ".tga" };

        private readonly string folder;
        private readonly string relativeFolder;
        private readonly int maxSize;
        private readonly ExportReport report;
        private readonly Dictionary<string, string> written = new Dictionary<string, string>();
        private readonly NameTable names = new NameTable();

        public int Count => written.Count;

        /// <summary>An exporter that keeps the textures for an avatar bundle and writes no file.</summary>
        public TextureExporter( int maxSize, ExportReport report )
        {
            this.maxSize = Mathf.Max( 16, maxSize );
            this.report = report;
            Bundled = new List<BundledTexture>();
        }

        /// <param name="folder">Absolute folder the images go to.</param>
        /// <param name="relativeFolder">The same folder from the s&amp;box project's Assets, with forward slashes.</param>
        public TextureExporter( string folder, string relativeFolder, int maxSize, ExportReport report )
        {
            this.folder = folder;
            this.relativeFolder = relativeFolder.TrimEnd( '/' );
            this.maxSize = Mathf.Max( 16, maxSize );
            this.report = report;
        }

        /// <summary>The texture's path for a .vmat, or null when it cannot be exported.</summary>
        public string Export( Texture texture, TextureKind kind ) => Export( texture, kind, TextureEdit.None );

        public string Export( Texture texture, TextureKind kind, TextureEdit edit )
        {
            // An alpha mask with no main texture still shapes the material: it is baked over plain white
            var maskOnly = texture == null && edit.AlphaMask != null && edit.AlphaMaskMode > 0;
            if ( maskOnly ) texture = edit.AlphaMask;

            // A shared mask alone: laid over white
            if ( texture == null && edit.Second != null ) texture = Texture2D.whiteTexture;

            if ( texture == null ) return null;
            if ( !( texture is Texture2D ) && !( texture is RenderTexture ) )
            {
                report?.Warn( $"Texture '{texture.name}' is a {texture.GetType().Name}: not exported." );
                return null;
            }

            var key = texture.GetInstanceID() + "|" + kind + "|" + edit.Key + ( maskOnly ? "|mask" : "" );
            if ( written.TryGetValue( key, out var known ) ) return known;

            string result = null;
            try
            {
                result = Write( texture, kind, edit, maskOnly );
            }
            catch ( Exception e )
            {
                report?.Warn( $"Texture '{texture.name}' could not be exported: {e.Message}" );
            }

            written[key] = result;
            return result;
        }

        /// <summary>
        /// A small image of one colour, for a material's texture the avatar has none for. The engine reads a colour
        /// written in a .vmat in place of a texture ("[1 1 1 1]") as bytes, which makes white nearly black and nearly
        /// transparent: an image says what it means. Null for a bundle, which carries the colour itself.
        /// </summary>
        public string Plain( Color colour )
        {
            if ( Bundled != null ) return null;

            var pixel = (Color32)colour;
            var name = string.Format( CultureInfo.InvariantCulture, "plain_{0:x2}{1:x2}{2:x2}{3:x2}", pixel.r, pixel.g, pixel.b, pixel.a );
            if ( written.TryGetValue( name, out var known ) ) return known;

            Directory.CreateDirectory( folder );
            var output = new Texture2D( 4, 4, TextureFormat.RGBA32, false, true );
            try
            {
                var pixels = new Color32[16];
                for ( var i = 0; i < pixels.Length; i++ ) pixels[i] = pixel;
                output.SetPixels32( pixels );
                output.Apply( false, false );

                var fileName = names.Unique( name, "texture" ).ToLowerInvariant() + ".png";
                File.WriteAllBytes( Path.Combine( folder, fileName ), output.EncodeToPNG() );
                written[name] = relativeFolder + "/" + fileName;
                return written[name];
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate( output );
            }
        }

        private string Write( Texture texture, TextureKind kind, TextureEdit edit, bool maskOnly )
        {
            if ( Bundled == null ) Directory.CreateDirectory( folder );

            var assetPath = AssetDatabase.GetAssetPath( texture );
            var importer = string.IsNullOrEmpty( assetPath ) ? null : AssetImporter.GetAtPath( assetPath ) as TextureImporter;
            var suffix = edit.IsNone ? "" : edit.Packed ? "_packed" : edit.Channel >= 0 ? "_" + "rgba"[edit.Channel] + ( edit.Invert ? "i" : "" ) : "_a";

            // The source image as the author made it, when nothing has to change in it
            if ( Bundled == null && edit.IsNone && importer != null && CanCopy( assetPath, importer, kind ) )
            {
                var extension = Path.GetExtension( assetPath ).ToLowerInvariant();
                var copyName = names.Unique( texture.name, "texture" ).ToLowerInvariant() + extension;
                File.Copy( assetPath, Path.Combine( folder, copyName ), true );
                return relativeFolder + "/" + copyName;
            }

            // What is baked smaller or beside a larger mask keeps its detail
            var detailX = edit.Tiles ? Mathf.Clamp( Mathf.Abs( edit.Tiling.x ), 1f, 8f ) : 1f;
            var detailY = edit.Tiles ? Mathf.Clamp( Mathf.Abs( edit.Tiling.y ), 1f, 8f ) : 1f;
            var wanted = new Vector2( texture.width * detailX, texture.height * detailY );
            if ( edit.Second != null ) wanted = Vector2.Max( wanted, new Vector2( edit.Second.width, edit.Second.height ) );
            var size = FitSize( Mathf.RoundToInt( wanted.x ), Mathf.RoundToInt( wanted.y ) );
            // Block compression works on squares of four pixels
            if ( Bundled != null ) size = new Vector2Int( Mathf.Max( 4, ( size.x + 3 ) / 4 * 4 ), Mathf.Max( 4, ( size.y + 3 ) / 4 * 4 ) );
            var pixels = Read( texture, size.x, size.y, kind == TextureKind.Color, edit.Tiles ? edit.Tiling : OneToOne );

            // Every way Unity keeps a normal map reads back the same way, a plain image included
            if ( kind == TextureKind.Normal ) UnpackNormals( pixels );

            if ( edit.Packed )
            {
                for ( var i = 0; i < pixels.Length; i++ )
                {
                    var p = pixels[i];
                    pixels[i] = new Color32( Pick( p, edit.Channels.X ), Pick( p, edit.Channels.Y ), Pick( p, edit.Channels.Z ), Pick( p, edit.Channels.W ) );
                }
            }

            if ( maskOnly )
            {
                for ( var i = 0; i < pixels.Length; i++ ) pixels[i] = new Color32( 255, 255, 255, 255 );
            }

            if ( edit.Channel >= 0 )
            {
                for ( var i = 0; i < pixels.Length; i++ )
                {
                    var p = pixels[i];
                    var value = edit.Channel == 0 ? p.r : edit.Channel == 1 ? p.g : edit.Channel == 2 ? p.b : p.a;
                    if ( edit.Invert ) value = (byte)( 255 - value );
                    pixels[i] = new Color32( value, value, value, 255 );
                }
            }
            else if ( edit.Invert )
            {
                for ( var i = 0; i < pixels.Length; i++ )
                {
                    var p = pixels[i];
                    pixels[i] = new Color32( (byte)( 255 - p.r ), (byte)( 255 - p.g ), (byte)( 255 - p.b ), p.a );
                }
            }

            if ( edit.Second != null )
            {
                var over = Read( edit.Second, size.x, size.y, false, edit.SecondTiling == Vector4.zero ? OneToOne : edit.SecondTiling );
                for ( var i = 0; i < pixels.Length; i++ )
                {
                    var value = (byte)Mathf.RoundToInt( Blend( pixels[i].r / 255f, Pick( over[i], edit.SecondChannel ) / 255f, edit.SecondMode ) * 255f );
                    pixels[i] = new Color32( value, value, value, 255 );
                }
            }

            if ( edit.AlphaMask != null && edit.AlphaMaskMode > 0 )
            {
                var mask = Read( edit.AlphaMask, size.x, size.y, false, edit.AlphaMaskTiling == Vector4.zero ? OneToOne : edit.AlphaMaskTiling );
                for ( var i = 0; i < pixels.Length; i++ )
                {
                    var p = pixels[i];
                    var m = Mathf.Clamp01( Pick( mask[i], edit.AlphaMaskChannel ) / 255f * edit.AlphaMaskStrength + ( edit.AlphaMaskInvert ? -edit.AlphaMaskOffset : edit.AlphaMaskOffset ) );
                    if ( edit.AlphaMaskInvert ) m = 1f - m;
                    var a = p.a / 255f;
                    switch ( edit.AlphaMaskMode )
                    {
                        case 1: a = m; break;
                        case 2: a *= m; break;
                        case 3: a = Mathf.Clamp01( a + m ); break;
                        case 4: a = Mathf.Clamp01( a - m ); break;
                    }

                    pixels[i] = new Color32( p.r, p.g, p.b, (byte)Mathf.RoundToInt( a * 255f ) );
                }
            }

            var opaque = kind == TextureKind.Normal || edit.Channel >= 0;
            if ( !opaque )
            {
                opaque = true;
                for ( var i = 0; i < pixels.Length; i++ )
                {
                    if ( pixels[i].a == 255 ) continue;
                    opaque = false;
                    break;
                }
            }

            return Save( pixels, size, kind, opaque, texture.name + suffix );
        }

        private string Save( Color32[] pixels, Vector2Int size, TextureKind kind, bool opaque, string name )
        {
            if ( Bundled != null ) return Bundle( pixels, size, kind );

            var output = new Texture2D( size.x, size.y, opaque ? TextureFormat.RGB24 : TextureFormat.RGBA32, false, true );
            try
            {
                output.SetPixels32( pixels );
                output.Apply( false, false );
                var fileName = names.Unique( name, "texture" ).ToLowerInvariant() + ".png";
                File.WriteAllBytes( Path.Combine( folder, fileName ), output.EncodeToPNG() );
                return relativeFolder + "/" + fileName;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate( output );
            }
        }

        /// <summary>
        /// Keeps the pixels for the bundle as the graphics card takes them: BC7 blocks, every smaller copy down to four
        /// pixels, and the top row first where Unity has the bottom one.
        /// </summary>
        private string Bundle( Color32[] pixels, Vector2Int size, TextureKind kind )
        {
            var flipped = new Color32[pixels.Length];
            for ( var y = 0; y < size.y; y++ ) Array.Copy( pixels, y * size.x, flipped, ( size.y - 1 - y ) * size.x, size.x );

            var mips = 1;
            for ( var smallest = Mathf.Min( size.x, size.y ); smallest >= 8; smallest /= 2 ) mips++;

            var srgb = kind == TextureKind.Color;
            var output = new Texture2D( size.x, size.y, TextureFormat.RGBA32, mips, !srgb );
            try
            {
                output.SetPixels32( flipped );
                output.Apply( true, false );

                var bundled = new BundledTexture { Width = size.x, Height = size.y, MipCount = mips, Srgb = srgb };
                EditorUtility.CompressTexture( output, TextureFormat.BC7, TextureCompressionQuality.Normal );
                if ( output.format == TextureFormat.BC7 )
                {
                    bundled.Format = BundledTexture.FormatBc7;
                }
                else
                {
                    // No BC7 on this machine: the pixels as they are
                    bundled.Format = BundledTexture.FormatRgba8888;
                }

                bundled.Data = output.GetRawTextureData();
                Bundled.Add( bundled );
                return BundleReference + ( Bundled.Count - 1 ).ToString( CultureInfo.InvariantCulture );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate( output );
            }
        }

        private static readonly Vector4 OneToOne = new Vector4( 1f, 1f, 0f, 0f );

        private static byte Pick( Color32 p, int channel )
        {
            var value = ( channel & 7 ) == 0 ? p.r : ( channel & 7 ) == 1 ? p.g : ( channel & 7 ) == 2 ? p.b : ( channel & 7 ) == 3 ? p.a : (byte)255;
            return ( channel & TextureEdit.Inverted ) != 0 ? (byte)( 255 - value ) : value;
        }

        private static float Blend( float a, float b, int mode )
        {
            switch ( mode )
            {
                case 0: return b;
                case 1: return Mathf.Clamp01( a - b );
                case 3: return b <= 0f ? 1f : Mathf.Clamp01( a / b );
                case 4: return Mathf.Min( a, b );
                case 5: return Mathf.Max( a, b );
                case 6: return ( a + b ) * 0.5f;
                case 7: return Mathf.Clamp01( a + b );
                default: return a * b;
            }
        }

        /// <summary>
        /// A cube map as one square image: the directions folded into an octahedron, up in the middle, along Unity's axes.
        /// The engine builds a texture from memory or from an image file, and neither has six faces.
        /// </summary>
        public string ExportCube( Texture texture )
        {
            var cube = texture as Cubemap;
            if ( cube == null )
            {
                if ( texture != null ) report?.Warn( $"Texture '{texture.name}' is a {texture.GetType().Name} where a cube map is meant: not exported." );
                return null;
            }

            var key = cube.GetInstanceID() + "|cube";
            if ( written.TryGetValue( key, out var known ) ) return known;

            string result = null;
            try
            {
                var face = Mathf.Min( cube.width, 1024 );
                var faces = new Color32[6][];
                for ( var i = 0; i < 6; i++ ) faces[i] = ReadSlice( cube, i, face, face );

                var side = Mathf.Max( 64, Mathf.Min( Mathf.NextPowerOfTwo( face * 2 ), Mathf.Min( maxSize, 2048 ) ) );
                var pixels = new Color32[side * side];
                for ( var y = 0; y < side; y++ )
                {
                    for ( var x = 0; x < side; x++ )
                    {
                        // The shader's Octahedron, the other way round: the point's direction, y up
                        var px = ( x + 0.5f ) / side * 2f - 1f;
                        var pz = ( y + 0.5f ) / side * 2f - 1f;
                        var up = 1f - Mathf.Abs( px ) - Mathf.Abs( pz );
                        if ( up < 0f )
                        {
                            var folded = px;
                            px = ( 1f - Mathf.Abs( pz ) ) * ( px >= 0f ? 1f : -1f );
                            pz = ( 1f - Mathf.Abs( folded ) ) * ( pz >= 0f ? 1f : -1f );
                        }

                        pixels[y * side + x] = SampleCube( faces, face, new Vector3( px, up, pz ) );
                    }
                }

                if ( Bundled == null ) Directory.CreateDirectory( folder );
                result = Save( pixels, new Vector2Int( side, side ), TextureKind.Color, true, cube.name + "_octahedron" );
            }
            catch ( Exception e )
            {
                report?.Warn( $"Texture '{cube.name}' could not be exported: {e.Message}" );
            }

            written[key] = result;
            return result;
        }

        // Which face a direction falls on and where, as graphics cards pick it
        private static Color32 SampleCube( Color32[][] faces, int size, Vector3 d )
        {
            var ax = Mathf.Abs( d.x );
            var ay = Mathf.Abs( d.y );
            var az = Mathf.Abs( d.z );
            int face;
            float s, t, m;
            if ( ax >= ay && ax >= az )
            {
                face = d.x >= 0f ? 0 : 1;
                s = d.x >= 0f ? -d.z : d.z;
                t = -d.y;
                m = ax;
            }
            else if ( ay >= az )
            {
                face = d.y >= 0f ? 2 : 3;
                s = d.x;
                t = d.y >= 0f ? d.z : -d.z;
                m = ay;
            }
            else
            {
                face = d.z >= 0f ? 4 : 5;
                s = d.z >= 0f ? d.x : -d.x;
                t = -d.y;
                m = az;
            }

            // A cube map's faces are kept with their first row at the top
            var u = Mathf.Clamp( ( s / m * 0.5f + 0.5f ) * size - 0.5f, 0f, size - 1f );
            var v = Mathf.Clamp( ( t / m * 0.5f + 0.5f ) * size - 0.5f, 0f, size - 1f );
            var x0 = (int)u;
            var y0 = (int)v;
            var x1 = Mathf.Min( x0 + 1, size - 1 );
            var y1 = Mathf.Min( y0 + 1, size - 1 );
            var pixels = faces[face];
            return Color32.Lerp( Color32.Lerp( pixels[y0 * size + x0], pixels[y0 * size + x1], u - x0 ), Color32.Lerp( pixels[y1 * size + x0], pixels[y1 * size + x1], u - x0 ), v - y0 );
        }

        /// <summary>The images of an array side by side on one sheet, the first at its top left.</summary>
        public string ExportSheet( Texture texture, out int columns, out int rows, out int frames )
        {
            columns = rows = frames = 1;
            var array = texture as Texture2DArray;
            if ( array == null ) return texture is Texture2D ? Export( texture, TextureKind.Color ) : null;

            frames = Mathf.Clamp( array.depth, 1, 256 );
            columns = Mathf.CeilToInt( Mathf.Sqrt( frames ) );
            rows = ( frames + columns - 1 ) / columns;

            var key = array.GetInstanceID() + "|sheet";
            if ( written.TryGetValue( key, out var known ) ) return known;

            string result = null;
            try
            {
                var most = Mathf.Max( 4, maxSize / Mathf.Max( columns, rows ) / 4 * 4 );
                var shrink = Mathf.Min( 1f, (float)most / Mathf.Max( array.width, array.height ) );
                var width = Mathf.Max( 4, Mathf.RoundToInt( array.width * shrink ) / 4 * 4 );
                var height = Mathf.Max( 4, Mathf.RoundToInt( array.height * shrink ) / 4 * 4 );
                var size = new Vector2Int( width * columns, height * rows );
                var pixels = new Color32[size.x * size.y];
                for ( var i = 0; i < frames; i++ )
                {
                    var frame = ReadSlice( array, i, width, height );
                    var left = i % columns * width;
                    var bottom = ( rows - 1 - i / columns ) * height;
                    for ( var y = 0; y < height; y++ ) Array.Copy( frame, y * width, pixels, ( bottom + y ) * size.x + left, width );
                }

                if ( Bundled == null ) Directory.CreateDirectory( folder );
                result = Save( pixels, size, TextureKind.Color, false, array.name + "_sheet" );
            }
            catch ( Exception e )
            {
                report?.Warn( $"Texture '{array.name}' could not be exported: {e.Message}" );
            }

            written[key] = result;
            return result;
        }

        // One face of a cube map or one image of an array: copied on the graphics card, as neither has to be readable
        private static Color32[] ReadSlice( Texture texture, int slice, int width, int height )
        {
            var flat = new Texture2D( texture.width, texture.height, texture.graphicsFormat, TextureCreationFlags.None );
            try
            {
                Graphics.CopyTexture( texture, slice, 0, flat, 0, 0 );
                return Read( flat, width, height, true, OneToOne );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate( flat );
            }
        }

        private bool CanCopy( string assetPath, TextureImporter importer, TextureKind kind )
        {
            // The copy is read by what it is for: an image Unity reads another way has to be written anew
            if ( kind != TextureKind.Normal && importer.sRGBTexture != ( kind == TextureKind.Color ) ) return false;
            if ( kind == TextureKind.Normal && importer.textureType != TextureImporterType.NormalMap ) return false;
            if ( kind == TextureKind.Color && importer.alphaSource == TextureImporterAlphaSource.None ) return false;

            if ( !CopyableExtensions.Contains( Path.GetExtension( assetPath ) ) ) return false;
            if ( !File.Exists( assetPath ) ) return false;
            if ( importer.textureShape != TextureImporterShape.Texture2D ) return false;
            if ( importer.alphaSource == TextureImporterAlphaSource.FromGrayScale ) return false;
            if ( importer.convertToNormalmap || importer.flipGreenChannel ) return false;

            importer.GetSourceTextureWidthAndHeight( out var width, out var height );
            return width > 0 && height > 0 && width <= maxSize && height <= maxSize;
        }

        private Vector2Int FitSize( int width, int height )
        {
            var largest = Mathf.Max( width, height );
            if ( largest <= maxSize ) return new Vector2Int( Mathf.Max( 1, width ), Mathf.Max( 1, height ) );
            var scale = (float)maxSize / largest;
            return new Vector2Int( Mathf.Max( 1, Mathf.RoundToInt( width * scale ) ), Mathf.Max( 1, Mathf.RoundToInt( height * scale ) ) );
        }

        /// <summary>
        /// What a shader reads from the texture, top row last as Unity keeps them: as sRGB values for a colour, which keeps
        /// the source image's own for one, and as they are in linear light for a mask.
        /// </summary>
        private static Color32[] Read( Texture texture, int width, int height, bool srgb, Vector4 tiling )
        {
            var target = RenderTexture.GetTemporary( width, height, 0, RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear );
            var previous = RenderTexture.active;
            var copy = new Texture2D( width, height, TextureFormat.RGBA32, false, !srgb );
            try
            {
                Graphics.Blit( texture, target, new Vector2( tiling.x, tiling.y ), new Vector2( tiling.z, tiling.w ) );
                RenderTexture.active = target;
                copy.ReadPixels( new Rect( 0, 0, width, height ), 0, 0, false );
                copy.Apply( false, false );
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary( target );
                UnityEngine.Object.DestroyImmediate( copy );
            }
        }

        // Unity keeps a normal map's x in the alpha channel (DXT5nm) or the red one (BC5), and drops z
        private static void UnpackNormals( Color32[] pixels )
        {
            for ( var i = 0; i < pixels.Length; i++ )
            {
                var p = pixels[i];
                var x = p.r / 255f * ( p.a / 255f ) * 2f - 1f;
                var y = p.g / 255f * 2f - 1f;
                var z = Mathf.Sqrt( Mathf.Max( 0f, 1f - x * x - y * y ) );
                pixels[i] = new Color32( ToByte( x ), ToByte( y ), ToByte( z ), 255 );
            }
        }

        private static byte ToByte( float signed ) => (byte)Mathf.Clamp( Mathf.RoundToInt( ( signed * 0.5f + 0.5f ) * 255f ), 0, 255 );
    }
}
