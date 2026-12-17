using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// One material on its way to a VRC Toon material. What each Unity property became is written down as it is converted,
    /// so that an animation of the property can be turned into one of the parameter: the two can't disagree.
    ///
    /// The shader works in Unity's own terms where it can (texture coordinates from the bottom, sRGB colours), which keeps
    /// most parameters equal to the property they come from.
    /// </summary>
    internal sealed partial class MaterialConversion
    {
        private static readonly Color White = new Color( 1f, 1f, 1f, 1f );
        private static readonly Color Clear = new Color( 0f, 0f, 0f, 0f );
        private static readonly Color Grey = new Color( 0.5f, 0.5f, 0.5f, 1f );
        private static readonly Color FlatNormal = new Color( 0.5f, 0.5f, 1f, 1f );

        private readonly MaterialProps p;
        private readonly TextureExporter textures;
        private readonly Vmat vmat;
        private readonly ExportReport report;
        private readonly HashSet<string> animated = new HashSet<string>( StringComparer.Ordinal );
        private readonly HashSet<string> animatedBases = new HashSet<string>( StringComparer.Ordinal );

        // What the report says of the material: kept together so that it is one line for each kind
        private readonly List<string> approximated = new List<string>();
        private readonly List<string> missing = new List<string>();

        /// <summary>The parameters each property of the material decides, by its name with its channel ("_Color.r").</summary>
        public readonly Dictionary<string, List<MaterialConverter.AnimatedParameter>> Links =
            new Dictionary<string, List<MaterialConverter.AnimatedParameter>>( StringComparer.Ordinal );

        /// <param name="textures">Null to find out the links only: no image is read.</param>
        public MaterialConversion( MaterialProps props, TextureExporter textures, Vmat vmat, IEnumerable<string> animated, ExportReport report )
        {
            p = props;
            this.textures = textures;
            this.vmat = vmat;
            this.report = report;
            if ( animated == null ) return;
            foreach ( var property in animated )
            {
                SplitChannel( property, out var name, out var channel );
                name = p.Original( name );
                this.animated.Add( name + channel );
                animatedBases.Add( name );
            }
        }

        public void Run()
        {
            if ( MaterialConverter.IsPoiyomi( p ) ) Poiyomi();
            else if ( MaterialConverter.IsLilToon( p ) ) LilToon();
            else Generic();

            var name = p.Material != null ? p.Material.name : "";
            if ( approximated.Count > 0 ) report?.Info( $"Material '{name}': close but not the same: {string.Join( ", ", approximated.Distinct() )}." );
            if ( missing.Count > 0 ) report?.Warn( $"Material '{name}': not converted: {string.Join( ", ", missing.Distinct() )}." );
        }

        /// <summary>"_Color.r" is "_Color" and ".r".</summary>
        public static void SplitChannel( string property, out string name, out string channel )
        {
            var dot = property.LastIndexOf( '.' );
            if ( dot == property.Length - 2 && dot > 0 && "rgbaxyzw".IndexOf( property[dot + 1] ) >= 0 )
            {
                name = property.Substring( 0, dot );
                var letter = "rgbaxyzw".IndexOf( property[dot + 1] ) % 4;
                channel = "." + "rgba"[letter];
                return;
            }

            name = property;
            channel = "";
        }

        // ---- Whether something is wanted

        /// <summary>Whether an animation changes the property, or one number of it.</summary>
        private bool Moves( params string[] names )
        {
            // Asked only what property does what: any of them may be the one that moves
            if ( textures == null ) return true;
            foreach ( var name in names )
            {
                if ( animatedBases.Contains( name ) ) return true;
            }

            return false;
        }

        /// <summary>Whether the effect is on, or an animation may turn it on.</summary>
        private bool Wanted( string toggle, bool fallback = false ) => p.Toggle( toggle, fallback ) || Moves( toggle );

        /// <summary>
        /// Turns a feature on, as its toggle in the Unity material says. With an animated toggle the feature is written even
        /// when it is off, so that the avatar can turn it on.
        /// </summary>
        private void Switch( string feature, string toggle, bool fallback = false )
        {
            vmat.Feature( feature, p.Toggle( toggle, fallback ), Moves( toggle ) );
            Link( toggle, "", feature, -1, 1f, 0f );
        }

        // ---- Numbers

        private void Link( string property, string channel, string key, int component, float scale, float offset )
        {
            var name = property + channel;
            if ( !Links.TryGetValue( name, out var list ) ) Links[name] = list = new List<MaterialConverter.AnimatedParameter>();
            list.Add( new MaterialConverter.AnimatedParameter { Key = key, Component = component, Scale = scale, Offset = offset } );
        }

        private void Float( string key, string property, float fallback, float scale = 1f, float offset = 0f )
        {
            vmat.Float( key, p.Float( property, fallback ) * scale + offset );
            Link( property, "", key, -1, scale, offset );
        }

        /// <summary>A value kept within what makes sense. An animation goes by the same scale and is not held back.</summary>
        private void Clamped( string key, string property, float fallback, float low, float high )
        {
            vmat.Float( key, Mathf.Clamp( p.Float( property, fallback ), low, high ) );
            Link( property, "", key, -1, 1f, 0f );
        }

        /// <summary>A value that counts only when its own toggle is on.</summary>
        private void FloatIf( string toggle, string key, string property, float fallback, float scale = 1f, bool byDefault = false )
        {
            var on = p.Toggle( toggle, byDefault ) || animatedBases.Contains( toggle );
            vmat.Float( key, on ? p.Float( property, fallback ) * scale : 0f );
            if ( on ) Link( property, "", key, -1, scale, 0f );
        }

        private void Int( string key, string property, int fallback = 0 )
        {
            vmat.Int( key, p.Int( property, fallback ) );
            Link( property, "", key, -1, 1f, 0f );
        }

        private void Bool( string key, string property, bool fallback = false )
        {
            vmat.Bool( key, p.Toggle( property, fallback ) );
            Link( property, "", key, -1, 1f, 0f );
        }

        private void Vector2( string key, string property, Vector4 fallback, float scale = 1f )
        {
            var value = p.Vector( property, fallback ) * scale;
            vmat.Vector2( key, new Vector2( value.x, value.y ) );
            Link( property, ".r", key, 0, scale, 0f );
            Link( property, ".g", key, 1, scale, 0f );
        }

        private void Vector4( string key, string property, Vector4 fallback )
        {
            vmat.Vector4( key, p.Vector( property, fallback ) );
            for ( var i = 0; i < 4; i++ ) Link( property, "." + "rgba"[i], key, i, 1f, 0f );
        }

        // ---- Colours

        /// <summary>
        /// A colour the shader takes as sRGB, the way Unity stores one. An HDR colour is stored in linear light and is turned
        /// back, and one that follows a theme of the material takes the theme's.
        /// </summary>
        private Color Color( string key, string property, Color fallback )
        {
            var color = p.Color( property, fallback );
            var linear = p.IsHdr( property );
            var theme = p.Theme( property );
            if ( theme != null )
            {
                var themed = p.Color( theme, White );
                color = new Color( themed.r, themed.g, themed.b, color.a );
                linear = p.IsHdr( theme );
                Themed( theme );
            }
            else if ( !linear )
            {
                LinkColor( property, key );
            }

            if ( linear ) color = new Color( Encode( color.r ), Encode( color.g ), Encode( color.b ), color.a );
            vmat.Color( key, color );
            return color;
        }

        /// <summary>A colour the shader takes in linear light, which may pass 1.</summary>
        private Color LinearColor( string key, string property, Color fallback )
        {
            var color = p.Color( property, fallback );
            var linear = p.IsHdr( property );
            var theme = p.Theme( property );
            if ( theme != null )
            {
                var themed = p.Color( theme, White );
                color = new Color( themed.r, themed.g, themed.b, color.a );
                linear = p.IsHdr( theme );
                Themed( theme );
                if ( linear ) LinkColor( theme, key );
            }
            else if ( linear )
            {
                LinkColor( property, key );
            }

            if ( !linear ) color = new Color( Mathf.GammaToLinearSpace( color.r ), Mathf.GammaToLinearSpace( color.g ), Mathf.GammaToLinearSpace( color.b ), color.a );
            vmat.Color( key, color );
            return color;
        }

        /// <summary>A colour handed over as it is stored, for a material whose colours are all of one kind.</summary>
        private Color RawColor( string key, string property, Color fallback )
        {
            var color = p.Color( property, fallback );
            vmat.Color( key, color );
            LinkColor( property, key );
            return color;
        }

        private static float Encode( float linear ) => Mathf.LinearToGammaSpace( Mathf.Max( linear, 0f ) );

        private void Themed( string theme )
        {
            var number = theme.Substring( theme.Length - 1 );
            if ( Mathf.Abs( p.Float( "_GlobalThemeHue" + number, 0f ) ) > 0.001f || Mathf.Abs( p.Float( "_GlobalThemeSaturation" + number, 0f ) ) > 0.001f
                || Mathf.Abs( p.Float( "_GlobalThemeValue" + number, 0f ) ) > 0.001f || Mathf.Abs( p.Float( "_GlobalThemeHueSpeed" + number, 0f ) ) > 0.001f )
            {
                approximated.Add( "a theme colour without its own hue, saturation and value shift" );
            }
        }

        private void LinkColor( string property, string key )
        {
            for ( var i = 0; i < 3; i++ ) Link( property, "." + "rgb"[i], key, i, 1f, 0f );
        }

        /// <summary>The opacity of a colour, which the shader takes by itself.</summary>
        private void Alpha( string key, string property, Color fallback, float scale = 1f, float offset = 0f )
        {
            vmat.Float( key, p.Color( property, fallback ).a * scale + offset );
            Link( property, ".a", key, -1, scale, offset );
        }

        /// <summary>A hue turn: the shift, its speed, and which colour space it works in.</summary>
        private void Hue( string toggle, string key, string property, string speedKey, string speed, string modeKey = null, string space = null, string select = null )
        {
            // The shader has no switch for it, so a shift that is off stays off
            if ( !p.Toggle( toggle ) && !animatedBases.Contains( toggle ) )
            {
                vmat.Float( key, 0f );
                return;
            }

            Float( key, property, 0f );
            // Unity's slow clock: twenty seconds to a turn at a speed of 1
            Float( speedKey, speed, 0f, 0.05f );
            if ( modeKey == null ) return;
            vmat.Int( modeKey, ( space != null && p.Int( space, 0 ) == 1 ? 1 : 0 ) + ( select != null && p.Declares( select ) && p.Int( select, 1 ) == 0 ? 2 : 0 ) );
        }

        // ---- Images

        private string Export( Texture texture, TextureKind kind ) => textures?.Export( texture, kind );

        private string Export( Texture texture, TextureKind kind, TextureEdit edit ) => textures?.Export( texture, kind, edit );

        /// <summary>An image in colour, with where it lies, how it moves and which texture coordinates it is laid by.</summary>
        private void Map( string textureKey, string texture, Color fallback, string st = null, string pan = null, string uv = null, TextureKind kind = TextureKind.Color )
        {
            vmat.Texture( textureKey, Export( p.Texture( texture ), kind ), fallback );
            if ( p.Texture( texture ) == null && !Moves( texture + "_ST", texture + "Pan" ) ) return;
            if ( st != null ) Tiling( st, texture );
            if ( pan != null ) Vector2( pan, texture + "Pan", UnityEngine.Vector4.zero, 0.05f );
            if ( uv != null ) Uv( uv, texture + "UV" );
            if ( p.Toggle( texture + "Stochastic" ) ) approximated.Add( "stochastic sampling" );
        }

        private void Tiling( string key, string texture )
        {
            var scale = p.Scale( texture );
            var offset = p.Offset( texture );
            vmat.Vector4( key, new Vector4( scale.x, scale.y, offset.x, offset.y ) );
            for ( var i = 0; i < 4; i++ ) Link( texture + "_ST", "." + "rgba"[i], key, i, 1f, 0f );
        }

        /// <summary>The texture coordinates an image is laid by, when the game has them: the mesh's first two sets and a few made up ones.</summary>
        private void Uv( string key, string property )
        {
            var set = p.Int( property, 0 );
            switch ( set )
            {
                case 0: return;
                case 1:
                case 4:
                case 5:
                case 6:
                case 9:
                case 10:
                    vmat.Int( key, set );
                    if ( set == 4 || set == 5 || set == 6 ) approximated.Add( "texture coordinates made up from the view or the place" );
                    return;
                case 2:
                case 3:
                    approximated.Add( "the third and fourth texture coordinates, read as the first" );
                    return;
                default:
                    approximated.Add( "distorted or local texture coordinates, read as the first" );
                    return;
            }
        }

        /// <summary>
        /// A mask: one channel of an image, with its place and Poiyomi's shared masks baked in. Null when everything is let
        /// through.
        /// </summary>
        private string Mask( string texture, string channel, string invert, string shared = null )
        {
            var source = p.Texture( texture );
            var edit = TextureEdit.Mask( channel == null ? 0 : Mathf.Clamp( p.Int( channel, 0 ), 0, 3 ), invert != null && p.Toggle( invert ) );
            if ( source != null )
            {
                edit.Tiling = TilingOf( texture );
                if ( p.Vector( texture + "Pan", UnityEngine.Vector4.zero ) != UnityEngine.Vector4.zero ) approximated.Add( "a mask that moves, held still" );
                if ( p.Int( texture + "UV", 0 ) != 0 ) approximated.Add( "a mask on other texture coordinates than the first" );
            }

            var index = shared == null || !p.Toggle( "_GlobalMaskTexturesEnable" ) ? 0 : p.Int( shared, 0 );
            if ( index > 0 && index <= 16 )
            {
                var common = p.Texture( "_GlobalMaskTexture" + ( index - 1 ) / 4 );
                if ( common != null )
                {
                    edit.Second = common;
                    edit.SecondChannel = ( index - 1 ) % 4;
                    edit.SecondMode = p.Int( shared + "BlendType", 2 );
                    edit.SecondTiling = TilingOf( "_GlobalMaskTexture" + ( index - 1 ) / 4 );
                }
                else
                {
                    approximated.Add( "a shared mask that is painted at run time" );
                }
            }

            // Nothing to let through where a missing image is inverted
            if ( source == null && edit.Second == null ) return edit.Invert ? Export( Texture2D.blackTexture, TextureKind.Linear, TextureEdit.Mask( 0, false ) ) : null;
            return Export( source, TextureKind.Linear, edit );
        }

        private Vector4 TilingOf( string texture )
        {
            var scale = p.Scale( texture );
            var offset = p.Offset( texture );
            return new Vector4( scale.x, scale.y, offset.x, offset.y );
        }

        private void MaskMap( string key, string texture, string channel, string invert, string shared = null )
        {
            vmat.Texture( key, Mask( texture, channel, invert, shared ), White );
        }

        // ---- What every shader has

        // Unity counts a texture's rows from the bottom, s&box from the top
        private void ColorCoords( string texture, string pan = null, string uv = null )
        {
            var scale = p.Scale( texture );
            var offset = p.Offset( texture );
            var moves = Moves( texture + "_ST" );
            if ( moves || scale != UnityEngine.Vector2.one || offset != UnityEngine.Vector2.zero )
            {
                vmat.Vector2( "g_vTexCoordScale", scale );
                vmat.Vector2( "g_vTexCoordOffset", new Vector2( offset.x, 1f - scale.y - offset.y ) );
            }

            Link( texture + "_ST", ".r", "g_vTexCoordScale", 0, 1f, 0f );
            Link( texture + "_ST", ".g", "g_vTexCoordScale", 1, 1f, 0f );
            Link( texture + "_ST", ".g", "g_vTexCoordOffset", 1, -1f, 1f - offset.y );
            Link( texture + "_ST", ".b", "g_vTexCoordOffset", 0, 1f, 0f );
            Link( texture + "_ST", ".a", "g_vTexCoordOffset", 1, -1f, 1f - scale.y );

            if ( pan != null && ( Moves( pan ) || p.Vector( pan, UnityEngine.Vector4.zero ) != UnityEngine.Vector4.zero ) ) Vector2( "g_vColorPan", pan, UnityEngine.Vector4.zero, 0.05f );
            if ( uv != null ) Uv( "g_nColorUv", uv );
        }

        private void Culling( string property )
        {
            var cull = p.Has( property ) ? p.Int( property, 2 ) : 2;
            vmat.Feature( "F_RENDER_BACKFACES", cull == 0 );
            if ( cull == 1 ) vmat.Feature( "F_INSIDE_OUT" );
        }

        /// <summary>How the material lies over what is behind it.</summary>
        private enum Blending
        {
            Opaque,
            Cutout,
            Fade,
            Transparent,
            Additive,
            Multiply,
            Multiply2,
        }

        private Blending blends;

        // Toon shaders also drop the pixels under the cut off of what they blend
        private void SetBlending( Blending blending, bool depth, float cutoff = 0f )
        {
            blends = blending;
            var cut = blending > Blending.Cutout && cutoff > 0.005f;
            vmat.Feature( "F_CUTOUT", blending == Blending.Cutout || cut );
            if ( cut ) vmat.Float( "g_flAlphaCutoff", Mathf.Clamp( cutoff, 0.01f, 0.99f ) );
            vmat.Feature( "F_TRANSPARENT", blending == Blending.Fade );
            vmat.Feature( "F_PREMULTIPLIED", blending == Blending.Transparent );
            vmat.Feature( "F_ADDITIVE", blending == Blending.Additive );
            vmat.Feature( "F_MULTIPLICATIVE", blending == Blending.Multiply );
            vmat.Feature( "F_MULTIPLICATIVE_TWICE", blending == Blending.Multiply2 );
            if ( blending > Blending.Cutout ) vmat.Feature( "F_WRITE_DEPTH", depth, true );
        }

        // What Unity's blend factors amount to: 0 zero, 1 one, 2 dst colour, 3 src colour, 4 one minus dst colour, 5 src alpha,
        // 10 one minus src alpha
        private static Blending FromFactors( int source, int destination )
        {
            if ( destination == 0 ) return source == 2 ? Blending.Multiply : Blending.Opaque;
            if ( destination == 10 ) return source == 1 ? Blending.Transparent : Blending.Fade;
            if ( destination == 1 ) return Blending.Additive;
            if ( destination == 3 ) return source == 2 ? Blending.Multiply2 : Blending.Multiply;
            return Blending.Fade;
        }

        private void Generic()
        {
            // Unity's render queues: 2450 and up are alpha tested, 3000 and up are blended
            var queue = p.Material != null ? p.Material.renderQueue : 2000;
            var blending = queue >= 3000 ? Blending.Fade : queue >= 2450 ? Blending.Cutout : Blending.Opaque;
            if ( blending == Blending.Fade && p.Has( "_SrcBlend" ) && p.Has( "_DstBlend" ) ) blending = FromFactors( p.Int( "_SrcBlend", 5 ), p.Int( "_DstBlend", 10 ) );
            if ( blending == Blending.Fade && p.ShaderName.IndexOf( "Additive", StringComparison.OrdinalIgnoreCase ) >= 0 ) blending = Blending.Additive;
            if ( blending == Blending.Fade && p.ShaderName.IndexOf( "Multiply", StringComparison.OrdinalIgnoreCase ) >= 0 ) blending = Blending.Multiply;
            SetBlending( blending, p.Toggle( "_ZWrite" ) );
            Clamped( "g_flAlphaCutoff", "_Cutoff", 0.5f, 0.01f, 0.99f );
            Culling( "_Cull" );

            var mainTexture = p.Has( "_MainTex" ) ? "_MainTex" : p.Has( "_BaseMap" ) ? "_BaseMap" : "_BaseColorMap";
            var main = p.Has( "_Color" ) ? "_Color" : "_BaseColor";
            vmat.Texture( "TextureColor", Export( p.Texture( mainTexture ), TextureKind.Color ), White );
            Color( "g_vTint", main, White );
            Alpha( "g_flOpacityScale", main, White );
            vmat.Bool( "g_bForceOpaque", blending == Blending.Opaque );
            ColorCoords( mainTexture );

            var bump = p.Texture( "_BumpMap" );
            if ( bump != null )
            {
                vmat.Feature( "F_NORMAL_MAP" );
                vmat.Texture( "TextureBump", Export( bump, TextureKind.Normal ), FlatNormal );
                Float( "g_flBumpScale", "_BumpScale", 1f );
            }

            // Lit by the light's own falloff, as the Standard shader and VRChat's Standard Lite are
            var unlit = p.ShaderName.IndexOf( "Unlit", StringComparison.OrdinalIgnoreCase ) >= 0 || p.ShaderName.IndexOf( "Particles", StringComparison.OrdinalIgnoreCase ) >= 0;
            var toon = p.ShaderName.IndexOf( "Toon", StringComparison.OrdinalIgnoreCase ) >= 0;
            vmat.Int( "g_nShadingMode", unlit ? 0 : toon && p.Texture( "_Ramp" ) != null ? 1 : 4 );
            if ( unlit ) vmat.Float( "g_flUnlit", 1f );
            if ( toon && p.Texture( "_Ramp" ) != null ) vmat.Texture( "TextureRamp", Export( p.Texture( "_Ramp" ), TextureKind.Color ), White );
            vmat.Float( "g_flMinBrightness", 0f );
            vmat.Float( "g_flLightCap", 10f );

            var occlusion = p.Texture( "_OcclusionMap" );
            if ( occlusion != null )
            {
                vmat.Feature( "F_SHADE_MASKS" );
                vmat.Texture( "TextureOcclusionMap", Export( occlusion, TextureKind.Linear, TextureEdit.Mask( 1, false ) ), White );
                vmat.Texture( "TextureShadowMaskMap", null, White );
                Float( "g_flOcclusionStrength", "_OcclusionStrength", 1f );
            }

            var emission = p.Color( "_EmissionColor", UnityEngine.Color.black );
            var glows = p.Material != null && p.Material.IsKeywordEnabled( "_EMISSION" ) || toon && p.Texture( "_EmissionMap" ) != null;
            if ( glows && emission.maxColorComponent > 0.001f || Moves( "_EmissionColor" ) )
            {
                vmat.Feature( "F_USE_GLOW0" );
                Map( "TextureMapGlow0", "_EmissionMap", White );
                vmat.Texture( "TextureMaskGlow0", null, White );
                LinearColor( "g_vColorGlow0", "_EmissionColor", UnityEngine.Color.black );
                vmat.Float( "g_flStrengthGlow0", 1f );
            }

            var detail = p.Has( "_DetailAlbedoMap" ) ? p.Texture( "_DetailAlbedoMap" ) : null;
            var detailNormal = p.Has( "_DetailNormalMap" ) ? p.Texture( "_DetailNormalMap" ) : null;
            if ( detail != null || detailNormal != null )
            {
                vmat.Feature( "F_DETAIL" );
                Map( "TextureDetailMap", "_DetailAlbedoMap", Grey, "g_vDetailSt" );
                if ( p.Int( "_UVSec", 0 ) == 1 ) vmat.Int( "g_nDetailUv", 1 );
                vmat.Texture( "TextureDetailNormal", Export( detailNormal, TextureKind.Normal ), FlatNormal );
                Tiling( "g_vDetailNormalSt", "_DetailAlbedoMap" );
                if ( p.Int( "_UVSec", 0 ) == 1 ) vmat.Int( "g_nDetailNormalUv", 1 );
                vmat.Texture( "TextureDetailMask", Export( p.Texture( "_DetailMask" ), TextureKind.Linear, TextureEdit.Mask( 3, false ) ), White );
                if ( detailNormal != null )
                {
                    if ( bump == null )
                    {
                        // The detail is laid over a normal map: a flat one when the material has none
                        vmat.Feature( "F_NORMAL_MAP" );
                        vmat.Texture( "TextureBump", null, FlatNormal );
                    }

                    Float( "g_flDetailNormalScale", "_DetailNormalMapScale", 1f );
                }
            }

            if ( !unlit && p.Has( "_Metallic" ) && ( p.Has( "_Glossiness" ) || p.Has( "_Smoothness" ) ) )
            {
                vmat.Feature( "F_SPECULAR" );
                var maps = p.Texture( "_MetallicGlossMap" );
                var glossiness = p.Has( "_Glossiness" ) ? "_Glossiness" : "_Smoothness";
                // Red is how metallic and alpha how smooth; without an image the two sliders say it
                vmat.Texture( "TextureMetallicSmoothness", Export( maps, TextureKind.Linear, TextureEdit.Pack( 0, 3, TextureEdit.ChannelWhite, TextureEdit.ChannelWhite ) ), White );
                vmat.Texture( "TextureSpecularMask", null, White );
                if ( maps != null )
                {
                    vmat.Float( "g_flMetallic", 1f );
                    Float( "g_flSmoothness", p.Has( "_GlossMapScale" ) ? "_GlossMapScale" : glossiness, 1f );
                }
                else
                {
                    Float( "g_flMetallic", "_Metallic", 0f );
                    Float( "g_flSmoothness", glossiness, 0.5f );
                }

                if ( p.Has( "_SpecularHighlights" ) && !p.Toggle( "_SpecularHighlights", true ) ) vmat.Float( "g_flSpecularStrength", 0f );
                if ( p.Has( "_GlossyReflections" ) && !p.Toggle( "_GlossyReflections", true ) ) vmat.Float( "g_flReflectionStrength", 0f );
            }

            var known = p.ShaderName == "Standard" || p.ShaderName.StartsWith( "Standard", StringComparison.Ordinal ) || p.ShaderName.StartsWith( "VRChat/Mobile", StringComparison.Ordinal );
            if ( !known ) approximated.Add( $"its shader '{p.ShaderName}', read as Unity's Standard one" );
            if ( p.Texture( "_ParallaxMap" ) != null ) missing.Add( "height map" );
        }
    }
}
