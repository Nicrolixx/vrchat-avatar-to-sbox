using System;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// lilToon. What each property does follows the shader's own code (MIT, Copyright (c) 2020-2026 lilxyzw). It lights the
    /// colour first and lays matcaps, rims and the rest over it, and it keeps every colour as sRGB values, the bright ones too.
    /// </summary>
    internal sealed partial class MaterialConversion
    {
        private bool ShaderIs( string word ) => p.ShaderName.IndexOf( word, StringComparison.OrdinalIgnoreCase ) >= 0;

        private void LilToon()
        {
            vmat.Bool( "g_bLayersOverLight", true );
            vmat.Bool( "g_bGammaColors", true );

            LilBlending( out var opaque );
            LilColor( opaque );
            LilLayer( 0, "2nd" );
            LilLayer( 1, "3rd" );
            LilShading();
            LilOutline();

            if ( Wanted( "_UseRimShade" ) )
            {
                // A rim that darkens: the second rim layer, multiplied
                Switch( "F_USE_EDGE2", "_UseRimShade" );
                vmat.Int( "g_nStyleEdge2", 2 );
                vmat.Int( "g_nBlendModeEdge2", 2 );
                vmat.Texture( "TextureMapEdge2", null, White );
                MaskMap( "TextureMaskEdge2", "_RimShadeMask", null, null );
                Color( "g_vColorEdge2", "_RimShadeColor", Grey );
                Alpha( "g_flAlphaEdge2", "_RimShadeColor", Grey );
                Float( "g_flWidthEdge2", "_RimShadeBorder", 0.5f );
                Float( "g_flBlurEdge2", "_RimShadeBlur", 1f );
                Float( "g_flPowerEdge2", "_RimShadeFresnelPower", 1f );
                Float( "g_flNormalStrengthEdge2", "_RimShadeNormalStrength", 1f );
                approximated.Add( "the darkening rim, laid with the other rim" );
            }

            if ( Wanted( "_UseBacklight" ) )
            {
                Switch( "F_BACKLIGHT", "_UseBacklight" );
                RawColor( "g_vBacklightColor", "_BacklightColor", new Color( 0.85f, 0.8f, 0.7f, 1f ) );
                LilBacklight();
            }

            LilReflections( "_UseReflection" );
            LilMatcap( 1, "_MatCap", "_UseMatCap" );
            LilMatcap( 2, "_MatCap2nd", "_UseMatCap2nd" );

            if ( Wanted( "_UseRim" ) )
            {
                Switch( "F_USE_EDGE1", "_UseRim" );
                vmat.Int( "g_nStyleEdge1", 2 );
                Color( "g_vColorEdge1", "_RimColor", new Color( 0.66f, 0.5f, 0.48f, 1f ) );
                Alpha( "g_flAlphaEdge1", "_RimColor", White );
                LilRim( "Edge1", "_Rim" );
            }

            LilGlitter();
            LilEmission( 0, "_Emission", "_UseEmission" );
            LilEmission( 1, "_Emission2nd", "_UseEmission2nd" );
            LilDissolve();
            DiscardTiles( "_UDIMDiscardCompile" );

            if ( p.Toggle( "_UseParallax" ) ) missing.Add( "parallax" );
            if ( p.Toggle( "_UseAnisotropy" ) ) missing.Add( "anisotropic highlights" );
            if ( p.Toggle( "_UseAudioLink" ) ) missing.Add( "AudioLink reactions" );
            if ( p.Toggle( "_IDMaskCompile" ) ) missing.Add( "parts hidden by the numbers of their vertices" );
            if ( p.Vector( "_DistanceFade", UnityEngine.Vector4.zero ).z > 0f ) missing.Add( "fading up close" );
            if ( ShaderIs( "Fur" ) ) missing.Add( "fur" );
            if ( ShaderIs( "Gem" ) ) missing.Add( "the gem's refraction" );
            if ( ShaderIs( "Refraction" ) ) missing.Add( "refraction" );
            if ( ShaderIs( "FakeShadow" ) ) missing.Add( "the fake shadow's place by the light" );
            if ( ShaderIs( "Lite" ) ) approximated.Add( "lilToon Lite, read as the full shader" );
            Stencil( "_StencilPass", "_StencilComp" );
        }

        private void LilBlending( out bool opaque )
        {
            // The variant of the shader says it, or the multi variant's own setting: 0 opaque, 1 cutout, 2 transparent,
            // 3 refraction, 4 fur, 5 fur cut out, 6 gem
            var mode = ShaderIs( "Multi" ) ? p.Int( "_TransparentMode", 0 ) : ShaderIs( "Cutout" ) ? 1 : 0;
            var blends = mode >= 2 && mode != 5 || ShaderIs( "Trans" ) || ShaderIs( "Overlay" ) || ShaderIs( "FakeShadow" ) || ShaderIs( "Refraction" ) || ShaderIs( "Gem" );
            if ( !blends && mode == 0 && p.Material != null && p.Material.renderQueue >= 2450 && p.Int( "_DstBlend", 0 ) != 0 ) blends = true;

            var blending = mode == 1 || mode == 5 ? Blending.Cutout : blends ? Blending.Fade : Blending.Opaque;
            if ( blending == Blending.Fade )
            {
                // lilToon multiplies its colour by the opacity itself, highlights included
                blending = FromFactors( p.Int( "_SrcBlend", 1 ), p.Int( "_DstBlend", 10 ) );
                if ( blending == Blending.Transparent || blending == Blending.Opaque ) blending = Blending.Fade;
            }

            opaque = blending == Blending.Opaque;
            SetBlending( blending, p.Toggle( "_ZWrite", true ), p.Float( "_Cutoff", 0f ) );
            if ( blending == Blending.Cutout )
            {
                Clamped( "g_flAlphaCutoff", "_Cutoff", 0.5f, 0.01f, 0.99f );
                if ( p.Toggle( "_UseDither" ) ) vmat.Bool( "g_bDither", true );
            }

            Culling( "_Cull" );
        }

        private void LilColor( bool opaque )
        {
            var edit = TextureEdit.None;
            var mask = p.Int( "_AlphaMaskMode", 0 ) != 0 && !opaque ? p.Texture( "_AlphaMask" ) : null;
            if ( mask != null )
            {
                edit.AlphaMask = mask;
                edit.AlphaMaskMode = p.Int( "_AlphaMaskMode", 0 );
                edit.AlphaMaskStrength = p.Float( "_AlphaMaskScale", 1f );
                edit.AlphaMaskOffset = p.Float( "_AlphaMaskValue", 0f );
            }

            vmat.Texture( "TextureColor", Export( p.Texture( "_MainTex" ), TextureKind.Color, edit ), White );
            Color( "g_vTint", "_Color", White );
            if ( opaque ) vmat.Bool( "g_bForceOpaque", true );
            else Alpha( "g_flOpacityScale", "_Color", White );
            ColorCoords( "_MainTex" );
            var scroll = p.Vector( "_MainTex_ScrollRotate", UnityEngine.Vector4.zero );
            if ( scroll.x != 0f || scroll.y != 0f || Moves( "_MainTex_ScrollRotate" ) ) Vector2( "g_vColorPan", "_MainTex_ScrollRotate", UnityEngine.Vector4.zero );
            if ( scroll.z != 0f || scroll.w != 0f ) approximated.Add( "a colour image that isn't turned" );

            // Hue, saturation, value and gamma
            var tone = p.Vector( "_MainTexHSVG", new Vector4( 0f, 1f, 1f, 1f ) );
            if ( tone != new Vector4( 0f, 1f, 1f, 1f ) || Moves( "_MainTexHSVG" ) )
            {
                vmat.Feature( "F_COLOR_ADJUST" );
                vmat.Bool( "g_bHueShiftHsv", true );
                vmat.Float( "g_flHueShift", tone.x );
                vmat.Float( "g_flSaturation", tone.y - 1f );
                vmat.Float( "g_flBrightness", tone.z - 1f );
                vmat.Float( "g_flGamma", Mathf.Max( tone.w, 0.01f ) );
                Link( "_MainTexHSVG", ".r", "g_flHueShift", -1, 1f, 0f );
                Link( "_MainTexHSVG", ".g", "g_flSaturation", -1, 1f, -1f );
                Link( "_MainTexHSVG", ".b", "g_flBrightness", -1, 1f, -1f );
                Link( "_MainTexHSVG", ".a", "g_flGamma", -1, 1f, 0f );
                MaskMap( "TextureColorAdjustMask", "_MainColorAdjustMask", null, null );
            }

            if ( p.Float( "_MainGradationStrength", 0f ) > 0f ) missing.Add( "the gradation map" );

            var bump = Wanted( "_UseBumpMap" ) ? p.Texture( "_BumpMap" ) : null;
            var second = Wanted( "_UseBump2ndMap" ) ? p.Texture( "_Bump2ndMap" ) : null;
            if ( bump != null || second != null )
            {
                vmat.Feature( "F_NORMAL_MAP" );
                vmat.Texture( "TextureBump", Export( bump, TextureKind.Normal ), FlatNormal );
                FloatIf( "_UseBumpMap", "g_flBumpScale", "_BumpScale", 1f );
            }

            if ( second != null )
            {
                vmat.Feature( "F_DETAIL" );
                vmat.Float( "g_flDetailIntensity", 0f );
                vmat.Texture( "TextureDetailMap", null, Grey );
                vmat.Texture( "TextureDetailNormal", Export( second, TextureKind.Normal ), FlatNormal );
                Tiling( "g_vDetailNormalSt", "_Bump2ndMap" );
                Uv( "g_nDetailNormalUv", "_Bump2ndMap_UVMode" );
                FloatIf( "_UseBump2ndMap", "g_flDetailNormalScale", "_Bump2ndScale", 1f );
                vmat.Texture( "TextureDetailMask", Export( p.Texture( "_Bump2ndScaleMask" ), TextureKind.Linear, TextureEdit.Mask( 0, false ) ), White );
            }

            var back = p.Color( "_BackfaceColor", Clear );
            if ( back.a > 0f || Moves( "_BackfaceColor" ) )
            {
                vmat.Feature( "F_BACK_FACE" );
                vmat.Texture( "TextureBackFaceMap", null, White );
                vmat.Texture( "TextureBackFaceMask", null, White );
                Color( "g_vBackFaceColor", "_BackfaceColor", Clear );
                Alpha( "g_flBackFaceAlpha", "_BackfaceColor", Clear );
            }
        }

        /// <summary>The second and third colours: a decal, or an image over all of the mesh.</summary>
        private void LilLayer( int number, string name )
        {
            var toggle = "_UseMain" + name + "Tex";
            if ( !Wanted( toggle ) ) return;
            var layer = "Decal" + number;
            var texture = "_Main" + name + "Tex";
            Switch( "F_USE_DECAL" + number, toggle );
            vmat.Texture( "TextureMap" + layer, Export( p.Texture( texture ), TextureKind.Color ), White );
            MaskMap( "TextureMask" + layer, "_Main" + name + "BlendMask", null, null );
            Color( "g_vColor" + layer, "_Color" + name, White );
            Alpha( "g_flAlpha" + layer, "_Color" + name, White );
            // Normal, add, screen, multiply
            vmat.Int( "g_nBlendMode" + layer, new[] { 0, 8, 6, 2 }[Mathf.Clamp( p.Int( texture + "BlendMode", 0 ), 0, 3 )] );
            Int( "g_nOverrideAlpha" + layer, texture + "AlphaMode" );
            // Which side is left out, where the toon shader counts the side that is kept
            var cull = p.Int( texture + "_Cull", 0 );
            vmat.Int( "g_nFace" + layer, cull == 1 ? 2 : cull == 2 ? 1 : 0 );
            var set = p.Int( texture + "_UVMode", 0 );
            if ( set == 4 ) vmat.Int( "g_nUv" + layer, 9 );
            else Uv( "g_nUv" + layer, texture + "_UVMode" );

            // lilToon turns the coordinates around the middle of the image and then scales them; a decal has a place, a
            // size and turns around itself. The same thing, from the other end
            var st = TilingOf( texture );
            var sx = Mathf.Abs( st.x ) < 0.0001f ? 0.0001f : st.x;
            var sy = Mathf.Abs( st.y ) < 0.0001f ? 0.0001f : st.y;
            var scroll = p.Vector( texture + "_ScrollRotate", UnityEngine.Vector4.zero );
            var angle = p.Float( texture + "Angle", 0f );
            var x = ( 0.5f - st.z ) / sx - 0.5f;
            var y = ( 0.5f - st.w ) / sy - 0.5f;
            var sin = Mathf.Sin( -angle );
            var cos = Mathf.Cos( -angle );
            vmat.Vector2( "g_vPosition" + layer, new Vector2( 0.5f + x * cos - y * sin, 0.5f + x * sin + y * cos ) );
            vmat.Vector2( "g_vScale" + layer, new Vector2( 1f / sx, 1f / sy ) );
            Float( "g_flRotation" + layer, texture + "Angle", 0f, Mathf.Rad2Deg );
            vmat.Float( "g_flRotationSpeed" + layer, scroll.w * Mathf.Rad2Deg );
            Link( texture + "_ScrollRotate", ".a", "g_flRotationSpeed" + layer, -1, Mathf.Rad2Deg, 0f );
            Vector2( "g_vPan" + layer, texture + "_ScrollRotate", UnityEngine.Vector4.zero );

            var decal = p.Toggle( texture + "IsDecal" );
            vmat.Bool( "g_bTiled" + layer, !decal );
            if ( decal )
            {
                var left = p.Toggle( texture + "IsLeftOnly" );
                var right = p.Toggle( texture + "IsRightOnly" );
                vmat.Int( "g_nMirror" + layer, left ? 2 : right ? 3 : p.Toggle( texture + "ShouldFlipMirror" ) ? 1 : 0 );
                if ( p.Toggle( texture + "ShouldCopy" ) ) vmat.Int( "g_nSymmetry" + layer, p.Toggle( texture + "ShouldFlipCopy" ) ? 2 : 1 );
                if ( p.Vector( texture + "DecalAnimation", new Vector4( 1f, 1f, 1f, 30f ) ).z > 1f ) approximated.Add( "an animated decal, held on its sheet" );
            }

            if ( p.Float( "_Main" + name + "EnableLighting", 1f ) < 0.99f ) approximated.Add( "a colour layer that light doesn't change, lit with the rest" );
            if ( p.Toggle( texture + "IsMSDF" ) ) approximated.Add( "a decal drawn by its outline (MSDF), as a plain image" );
            if ( p.Vector( "_Main" + name + "DissolveParams", UnityEngine.Vector4.zero ).x > 0f ) missing.Add( "a colour layer's dissolve" );
            if ( p.Vector( "_Main" + name + "DistanceFade", UnityEngine.Vector4.zero ).z > 0f ) missing.Add( "a colour layer's fade by distance" );
        }

        private void LilShading()
        {
            if ( Wanted( "_UseShadow" ) )
            {
                vmat.Int( "g_nShadingMode", 3 );
                LayeredShadows( false );
                FloatIf( "_UseShadow", "g_flShadowStrength", "_ShadowStrength", 1f );
                if ( Moves( "_UseShadow" ) ) Link( "_UseShadow", "", "g_flShadowStrength", -1, p.Float( "_ShadowStrength", 1f ), 0f );

                // The border mask stands for the light that doesn't reach a place, the strength mask for where shadows show
                var border = p.Texture( "_ShadowBorderMask" );
                var strength = p.Int( "_ShadowMaskType", 0 ) == 0 ? p.Texture( "_ShadowStrengthMask" ) : null;
                if ( p.Int( "_ShadowMaskType", 0 ) != 0 && p.Texture( "_ShadowStrengthMask" ) != null ) missing.Add( "the face's flat shadow mask" );
                if ( border != null || strength != null )
                {
                    vmat.Feature( "F_SHADE_MASKS" );
                    vmat.Texture( "TextureOcclusionMap", Export( border, TextureKind.Linear, TextureEdit.Mask( 0, false ) ), White );
                    vmat.Texture( "TextureShadowMaskMap", Export( strength, TextureKind.Linear, TextureEdit.Mask( 0, false ) ), White );
                    if ( border != null && p.Vector( "_ShadowAOShift", new Vector4( 1f, 0f, 1f, 0f ) ) != new Vector4( 1f, 0f, 1f, 0f ) ) approximated.Add( "a shadow border mask read without its shift" );
                }
            }
            else
            {
                vmat.Int( "g_nShadingMode", 0 );
            }

            Clamped( "g_flMinBrightness", "_LightMinLimit", 0.05f, 0f, 1f );
            Clamped( "g_flLightCap", "_LightMaxLimit", 1f, 0f, 10f );
            Float( "g_flMonochrome", "_MonochromeLighting", 0f );
            Float( "g_flUnlit", "_AsUnlit", 0f );
        }

        private void LilOutline()
        {
            // In the multi variant a setting, in the others a shader of its own
            var multi = ShaderIs( "Multi" );
            if ( multi ? !p.Toggle( "_UseOutline" ) && !ShaderIs( "Outline" ) : !ShaderIs( "Outline" ) ) return;
            if ( p.Float( "_OutlineWidth", 0.08f ) <= 0f && !Moves( "_OutlineWidth" ) ) return;
            if ( ShaderIs( "OutlineOnly" ) ) missing.Add( "an outline without its surface" );

            vmat.Feature( "F_OUTLINE" );
            Float( "g_flOutlineWidth", "_OutlineWidth", 0.08f, UnitsPerMeter * 0.01f );
            Float( "g_flOutlineFixWidth", "_OutlineFixWidth", 0.5f );
            MaskMap( "TextureOutlineMask", "_OutlineWidthMask", null, null );
            vmat.Texture( "TextureOutlineMap", Export( p.Texture( "_OutlineTex" ), TextureKind.Color ), White );
            Color( "g_vOutlineColor", "_OutlineColor", new Color( 0.6f, 0.56f, 0.73f, 1f ) );
            Alpha( "g_flOutlineAlpha", "_OutlineColor", White );
            Float( "g_flOutlineLit", "_OutlineEnableLighting", 1f );
            var vertex = p.Int( "_OutlineVertexR2Width", 0 );
            vmat.Int( "g_nOutlineVertexColor", vertex == 1 ? 1 : vertex == 2 ? 4 : 0 );
            var tone = p.Vector( "_OutlineTexHSVG", new Vector4( 0f, 1f, 1f, 1f ) );
            vmat.Float( "g_flOutlineHueShift", tone.x );
            Link( "_OutlineTexHSVG", ".r", "g_flOutlineHueShift", -1, 1f, 0f );
            if ( tone.y != 1f || tone.z != 1f || tone.w != 1f ) approximated.Add( "an outline without its saturation, value and gamma" );
            if ( p.Color( "_OutlineLitColor", Clear ).a > 0f ) approximated.Add( "an outline without its colour in the light" );
            if ( p.Texture( "_OutlineVectorTex" ) != null ) approximated.Add( "an outline without its direction map" );
        }

        private void LilMatcap( int number, string name, string toggle )
        {
            if ( !Wanted( toggle ) ) return;
            var layer = "Cap" + number;
            Switch( "F_USE_CAP" + number, toggle );
            vmat.Texture( "TextureMap" + layer, Export( p.Texture( name + "Tex" ), TextureKind.Color ), White );
            Tiling( "g_vSt" + layer, name + "Tex" );
            MaskMap( "TextureMask" + layer, name + "BlendMask", null, null );
            Color( "g_vColor" + layer, name + "Color", White );
            Alpha( "g_flAlpha" + layer, name + "Color", White );
            // Normal, add, screen, multiply: one amount of the four, by how much the matcap counts
            var modes = new[] { "g_flReplace", "g_flAdd", "g_flScreen", "g_flMultiply" };
            var mode = Mathf.Clamp( p.Int( name + "BlendMode", 1 ), 0, 3 );
            for ( var i = 0; i < 4; i++ )
            {
                if ( i == mode ) Float( modes[i] + layer, name + "Blend", 1f );
                else vmat.Float( modes[i] + layer, 0f );
            }

            Float( "g_flLighting" + layer, name + "EnableLighting", 1f );
            Float( "g_flLightMask" + layer, name + "ShadowMask", 0f );
            Float( "g_flBaseColorMix" + layer, name + "MainStrength", 0f );
            Float( "g_flNormalStrength" + layer, name + "NormalStrength", 1f );
            Float( "g_flSmoothness" + layer, name + "Lod", 0f, -0.125f, 1f );
            if ( p.Toggle( name + "CustomNormal" ) ) approximated.Add( "a matcap without its own normal map" );
        }

        /// <summary>lilToon's rim light, which Poiyomi has under the same names. Its colour is the caller's.</summary>
        private void LilRim( string layer, string name )
        {
            // Colour and mask in one image
            Map( "TextureMap" + layer, name + "ColorTex", White );
            vmat.Texture( "TextureMask" + layer, null, White );
            Float( "g_flWidth" + layer, name + "Border", 0.5f );
            Float( "g_flBlur" + layer, name + "Blur", 0.65f );
            Float( "g_flPower" + layer, name + "FresnelPower", 3.5f );
            Float( "g_flBaseColorMix" + layer, name + "MainStrength", 0f );
            Float( "g_flNormalStrength" + layer, name + "NormalStrength", 1f );
            Float( "g_flLighting" + layer, name + "EnableLighting", 1f );
            Float( "g_flShadowMask" + layer, name + "ShadowMask", 0.5f );
            Float( "g_flDirStrength" + layer, name + "DirStrength", 0f );
            Float( "g_flDirRange" + layer, name + "DirRange", 0f );
            Float( "g_flIndirRange" + layer, name + "IndirRange", 0f );
            Vector4( "g_vIndirColor" + layer, name + "IndirColor", new Vector4( 1f, 1f, 1f, 1f ) );
            Float( "g_flIndirBorder" + layer, name + "IndirBorder", 0.5f );
            Float( "g_flIndirBlur" + layer, name + "IndirBlur", 0.1f );
            // Normal, add, screen, multiply
            vmat.Int( "g_nBlendMode" + layer, new[] { 1, 0, 4, 2 }[Mathf.Clamp( p.Int( name + "BlendMode", 1 ), 0, 3 )] );
        }

        /// <summary>lilToon's backlight, which Poiyomi has under the same names. Its colour is the caller's.</summary>
        private void LilBacklight()
        {
            Map( "TextureBacklightMap", "_BacklightColorTex", White );
            Alpha( "g_flBacklightAlpha", "_BacklightColor", White );
            Float( "g_flBacklightBaseMix", "_BacklightMainStrength", 0f );
            Float( "g_flBacklightBorder", "_BacklightBorder", 0.35f );
            Float( "g_flBacklightBlur", "_BacklightBlur", 0.05f );
            Float( "g_flBacklightDirectivity", "_BacklightDirectivity", 5f );
            Float( "g_flBacklightView", "_BacklightViewStrength", 1f );
            Bool( "g_bBacklightFrontOnly", "_BacklightBackfaceMask", true );
        }

        /// <summary>Its metallic look: highlights with the edge of a toon or of a real surface, and what surrounds the avatar.</summary>
        private void LilReflections( string toggle )
        {
            if ( !Wanted( toggle ) ) return;
            var metallic = p.Float( "_Metallic", 0f );
            var smoothness = p.Float( "_Smoothness", 1f );
            var highlights = p.Toggle( "_ApplySpecular", true );
            var reflections = p.Toggle( "_ApplyReflection" );
            var toon = p.Toggle( "_SpecularToon", true );
            var color = p.Color( "_ReflectionColor", White );

            if ( metallic > 0f || reflections || highlights && !toon || Moves( "_Metallic" ) )
            {
                Switch( "F_SPECULAR", toggle );
                var smooth = p.Texture( "_SmoothnessTex" );
                var metal = p.Texture( "_MetallicGlossMap" );
                if ( smooth != null && metal != null ) approximated.Add( "a metallic surface without its metallic mask" );
                var pack = smooth != null ? TextureEdit.Pack( TextureEdit.ChannelWhite, 0, TextureEdit.ChannelWhite, TextureEdit.ChannelWhite )
                    : TextureEdit.Pack( 0, TextureEdit.ChannelWhite, TextureEdit.ChannelWhite, TextureEdit.ChannelWhite );
                vmat.Texture( "TextureMetallicSmoothness", Export( smooth != null ? smooth : metal, TextureKind.Linear, pack ), White );
                vmat.Texture( "TextureSpecularMask", null, White );
                Float( "g_flMetallic", "_Metallic", 0f );
                Float( "g_flSmoothness", "_Smoothness", 1f );
                vmat.Float( "g_flSpecularStrength", highlights && !toon ? color.a : 0f );
                vmat.Float( "g_flReflectionStrength", reflections ? color.a : 0f );
                Color( "g_vSpecularTint", "_ReflectionColor", White );
                Color( "g_vReflectionTint", "_ReflectionColor", White );
                if ( p.Texture( "_ReflectionCubeTex" ) != null && p.Toggle( "_ReflectionCubeOverride" ) ) approximated.Add( "reflections of the map instead of the material's own cube map" );
            }

            if ( !highlights || !toon ) return;
            Switch( "F_HIGHLIGHT", toggle );
            vmat.Texture( "TextureHighlightMap", Export( p.Texture( "_ReflectionColorTex" ), TextureKind.Color ), White );
            vmat.Texture( "TextureHighlightMask", null, White );
            Color( "g_vHighlightColor", "_ReflectionColor", White );
            // As much as the surface gives back: next to nothing, unless it is a metal
            vmat.Float( "g_flHighlightStrength", color.a * Mathf.Lerp( p.Float( "_Reflectance", 0.04f ), 0.8f, metallic ) );
            // How close to the highlight's middle it starts, from the roughness and the border, in the shader's own measure
            var rough = ( 1f - smoothness ) * ( 1f - smoothness );
            var at = Mathf.Pow( Mathf.Clamp( p.Float( "_SpecularBorder", 0.5f ), 0.001f, 1f ), Mathf.Max( rough * rough, 0.002f ) );
            vmat.Float( "g_flHighlightSize", Mathf.Pow( Mathf.Max( ( 1f - at ) * 0.5f, 0f ), 0.2f ) );
            vmat.Float( "g_flHighlightFeather", p.Float( "_SpecularBlur", 0f ) * ( 1f - at ) * 0.5f );
            vmat.Int( "g_nHighlightBlendMode", Mathf.Clamp( p.Int( "_ReflectionBlendMode", 1 ), 0, 3 ) );
            approximated.Add( "the toon highlight's strength and size" );
        }

        private void LilEmission( int number, string name, string toggle )
        {
            if ( !Wanted( toggle ) ) return;
            var layer = "Glow" + number;
            Switch( "F_USE_GLOW" + number, toggle );
            vmat.Texture( "TextureMap" + layer, Export( p.Texture( name + "Map" ), TextureKind.Color ), White );
            Tiling( "g_vSt" + layer, name + "Map" );
            Vector2( "g_vPan" + layer, name + "Map_ScrollRotate", UnityEngine.Vector4.zero );
            Uv( "g_nUv" + layer, name + "Map_UVMode" );
            MaskMap( "TextureMask" + layer, name + "BlendMask", null, null );
            var color = RawColor( "g_vColor" + layer, name + "Color", White );
            var blend = p.Float( name + "Blend", 1f );
            vmat.Float( "g_flStrength" + layer, blend * color.a );
            Link( name + "Blend", "", "g_flStrength" + layer, -1, color.a, 0f );
            Link( name + "Color", ".a", "g_flStrength" + layer, -1, blend, 0f );
            Float( "g_flBaseColorMix" + layer, name + "MainStrength", 0f );
            var mode = p.Int( name + "BlendMode", 1 );
            // Laid over the colour, added, screened or multiplied
            vmat.Float( "g_flReplace" + layer, new[] { 2f, 0f, 3f, 4f }[Mathf.Clamp( mode, 0, 3 )] );

            // How much, hard or soft, how fast and from when
            var blink = p.Vector( name + "Blink", new Vector4( 0f, 0f, 3.141593f, 0f ) );
            if ( blink.x > 0f || Moves( name + "Blink" ) )
            {
                vmat.Bool( "g_bBlink" + layer, true );
                vmat.Float( "g_flBlinkMin" + layer, 1f - blink.x );
                vmat.Float( "g_flBlinkMax" + layer, 1f );
                vmat.Bool( "g_bBlinkHard" + layer, blink.y > 0.5f );
                vmat.Float( "g_flBlinkVelocity" + layer, blink.z );
                vmat.Float( "g_flBlinkOffset" + layer, Mathf.Abs( blink.z ) < 0.0001f ? 0f : blink.w / blink.z );
                Link( name + "Blink", ".r", "g_flBlinkMin" + layer, -1, -1f, 1f );
                Link( name + "Blink", ".b", "g_flBlinkVelocity" + layer, -1, 1f, 0f );
            }

            if ( p.Toggle( name + "UseGrad" ) ) missing.Add( "an emission's colours in turn" );
            if ( p.Float( name + "ParallaxDepth", 0f ) != 0f ) approximated.Add( "emission without its depth" );
            if ( p.Float( name + "Fluorescence", 0f ) > 0f ) approximated.Add( "emission without its fluorescence" );
        }

        private void LilGlitter()
        {
            if ( !Wanted( "_UseGlitter" ) ) return;
            Switch( "F_GLITTER", "_UseGlitter" );
            vmat.Int( "g_nGlitterMode", 1 );
            vmat.Int( "g_nGlitterLayers", 1 );
            vmat.Texture( "TextureGlitterMap", Export( p.Texture( "_GlitterColorTex" ), TextureKind.Color ), White );
            var shape = p.Toggle( "_GlitterApplyShape" ) ? p.Texture( "_GlitterShapeTex" ) : null;
            vmat.Texture( "TextureGlitterShapeMap", Export( shape, TextureKind.Color ), White );
            vmat.Texture( "TextureGlitterMask", null, White );
            RawColor( "g_vGlitterColor", "_GlitterColor", White );
            Alpha( "g_flGlitterAlpha", "_GlitterColor", White );
            Uv( "g_nGlitterUv", "_GlitterUVMode" );

            var look = p.Vector( "_GlitterParams1", new Vector4( 256f, 256f, 0.16f, 50f ) );
            vmat.Vector2( "g_vGlitterFrequency", new Vector2( look.x, look.y ) );
            vmat.Vector2( "g_vGlitterSize", new Vector2( look.z * ( 1f - p.Float( "_GlitterScaleRandomize", 0f ) ), look.z ) );
            vmat.Float( "g_flGlitterContrast", look.w );
            Link( "_GlitterParams1", ".r", "g_vGlitterFrequency", 0, 1f, 0f );
            Link( "_GlitterParams1", ".g", "g_vGlitterFrequency", 1, 1f, 0f );
            Link( "_GlitterParams1", ".a", "g_flGlitterContrast", -1, 1f, 0f );
            var motion = p.Vector( "_GlitterParams2", new Vector4( 0.25f, 0f, 0f, 0f ) );
            vmat.Float( "g_flGlitterSpeed", motion.x * SlowClock );
            vmat.Float( "g_flGlitterAngle", motion.y );
            vmat.Float( "g_flGlitterColorVariation", motion.w );
            if ( motion.z != 0f ) approximated.Add( "glitter that doesn't follow the light" );

            vmat.Float( "g_flGlitterBrightness", 1f );
            Float( "g_flGlitterSensitivity", "_GlitterSensitivity", 0.25f );
            Float( "g_flGlitterPostContrast", "_GlitterPostContrast", 1f );
            Float( "g_flGlitterBaseMix", "_GlitterMainStrength", 0f );
            Float( "g_flGlitterNormal", "_GlitterNormalStrength", 1f );
            Float( "g_flGlitterLighting", "_GlitterEnableLighting", 1f );
            Float( "g_flGlitterShadowMask", "_GlitterShadowMask", 0f );
        }

        private void LilDissolve()
        {
            // What it goes by (0 nothing, 1 a mask, 2 texture coordinates, 3 a place), then its shape, border and blur
            var settings = p.Vector( "_DissolveParams", new Vector4( 0f, 0f, 0.5f, 0.1f ) );
            if ( settings.x < 0.5f ) return;
            vmat.Feature( "F_DISSOLVE" );
            var line = settings.y > 0.5f;
            if ( settings.x > 2.5f )
            {
                vmat.Int( "g_nDissolveType", line ? 6 : 7 );
                Place( "g_vDissolveStart", "_DissolvePos", UnityEngine.Vector4.zero, UnitsPerMeter );
            }
            else if ( settings.x > 1.5f )
            {
                var at = p.Vector( "_DissolvePos", UnityEngine.Vector4.zero );
                vmat.Int( "g_nDissolveType", line ? 4 : 5 );
                vmat.Color( "g_vDissolveStart", new Color( at.x, at.y, 0f, 0f ) );
            }
            else
            {
                vmat.Int( "g_nDissolveType", 3 );
            }

            vmat.Texture( "TextureDissolveNoise", Export( p.Texture( "_DissolveMask" ), TextureKind.Linear, TextureEdit.Mask( 0, false ) ), White );
            Tiling( "g_vDissolveNoiseSt", "_DissolveMask" );
            vmat.Texture( "TextureDissolveDetail", Export( p.Texture( "_DissolveNoiseMask" ), TextureKind.Linear, TextureEdit.Mask( 0, false ) ), Grey );
            Tiling( "g_vDissolveDetailSt", "_DissolveNoiseMask" );
            Float( "g_flDissolveDetailStrength", "_DissolveNoiseStrength", 0.1f );
            vmat.Texture( "TextureDissolveMask", null, White );
            vmat.Texture( "TextureDissolveMap", null, White );
            vmat.Float( "g_flDissolveAlpha", 0f );
            vmat.Float( "g_flDissolveAmount", settings.z );
            vmat.Float( "g_flDissolveEdgeWidth", Mathf.Max( settings.w, 0f ) );
            Link( "_DissolveParams", ".b", "g_flDissolveAmount", -1, 1f, 0f );
            Link( "_DissolveParams", ".a", "g_flDissolveEdgeWidth", -1, 1f, 0f );
            Color( "g_vDissolveEdgeColor", "_DissolveColor", White );
            vmat.Float( "g_flDissolveEdgeEmission", 1f );
        }
    }
}
