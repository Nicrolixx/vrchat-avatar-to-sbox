using System;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// Poiyomi Toon, 9.x and 10.0. What each property does follows the shader's own code (MIT, Copyright (c) 2026 Poiyomi
    /// Labs). A part that is off, or that amounts to nothing, is not written unless an animation can bring it up.
    /// </summary>
    internal sealed partial class MaterialConversion
    {
        // Poiyomi's slow clock: most of its speeds count twenty seconds as one
        private const float SlowClock = 0.05f;

        private const float UnitsPerMeter = 39.3700787f;

        // What the toon shader has no counterpart for, by the toggle that turns it on
        private static readonly string[,] MissingInPoiyomi =
        {
            { "_EnablePathing", "pathing" },
            { "_EnableMirrorOptions", "mirror options" },
            { "_EnableTouchGlow", "touch glow" },
            { "_EnableDepthRimLighting", "depth rim lighting" },
            { "_EnableDepthBulge", "depth bulge" },
            { "_EnableTruchet", "truchet pattern" },
            { "_VoronoiEnabled", "voronoi pattern" },
            { "_EnableALDecal", "AudioLink decal" },
            { "_EnableAudioLink", "AudioLink reactions" },
            { "_EnableVolumeColor", "AudioLink volume colour" },
            { "_EnableDistortion", "texture coordinate distortion" },
            { "_PoiParallax", "parallax" },
            { "_PoiInternalParallax", "internal parallax" },
            { "_VideoEffectsEnable", "video effects" },
            { "_TextEnabled", "text" },
            { "_BlackLightMaskEnabled", "black light mask" },
            { "_PostProcess", "colour grading after the light" },
            { "_AlphaFresnel", "opacity by the angle of view" },
            { "_AlphaAngular", "opacity by the angle of the head" },
            { "_AlphaDistanceFade", "opacity by distance" },
            { "_EnableFlipbook1", "the second flipbook" },
        };

        private void Poiyomi()
        {
            PoiyomiBlending();
            PoiyomiColor();
            PoiyomiShading();
            PoiyomiOutline();
            for ( var i = 0; i < 4; i++ ) PoiyomiDecal( i );
            PoiyomiDissolve();
            PoiyomiFlipbook();
            PoiyomiHighlight();
            PoiyomiHair();
            PoiyomiMatcap( 1, "_Matcap", "_MatcapEnable" );
            PoiyomiMatcap( 2, "_Matcap2", "_Matcap2Enable" );
            PoiyomiMatcap( 3, "_Matcap3", "_Matcap3Enable" );
            PoiyomiMatcap( 4, "_Matcap4", "_Matcap4Enable" );
            PoiyomiCubeMap();
            PoiyomiRim( 1, "_Rim", "_EnableRimLighting", "" );
            PoiyomiRim( 2, "_Rim2", "_EnableRim2Lighting", "2" );
            PoiyomiEnvironmentRim();
            PoiyomiBacklight();
            PoiyomiGlitter();
            PoiyomiReflections();
            for ( var i = 0; i < 4; i++ ) PoiyomiEmission( i );
            PoiyomiVertices();

            for ( var i = 0; i < MissingInPoiyomi.GetLength( 0 ); i++ )
            {
                if ( p.Toggle( MissingInPoiyomi[i, 0] ) ) missing.Add( MissingInPoiyomi[i, 1] );
            }

            Stencil( "_StencilPassOp", "_StencilCompareFunction" );
        }

        // What a stencil hides or shows can't be told from the avatar alone, and the engine's materials have none
        private void Stencil( string pass, string compare )
        {
            var compares = p.Int( compare, 8 );
            if ( p.Int( pass, 0 ) != 0 || compares != 8 && compares != 0 ) missing.Add( "its stencil" );
        }

        private void PoiyomiBlending()
        {
            // 0 opaque, 1 cutout, 2 fade, 3 transparent, 4 additive, 5 soft additive, 6 multiplied, 7 multiplied twice,
            // 9 cutout with blending
            var mode = p.Int( "_Mode", 0 );
            var blending = Blending.Opaque;
            switch ( mode )
            {
                case 1: blending = Blending.Cutout; break;
                case 2: blending = Blending.Fade; break;
                case 3: blending = Blending.Transparent; break;
                case 4: blending = Blending.Additive; break;
                case 5: blending = Blending.Additive; break;
                case 6: blending = Blending.Multiply; break;
                case 7: blending = Blending.Multiply2; break;
                case 9: blending = Blending.Fade; break;
            }

            // It makes every pixel opaque, last of all
            if ( p.Toggle( "_AlphaForceOpaque" ) && blending <= Blending.Transparent ) blending = Blending.Opaque;

            if ( mode == 5 ) approximated.Add( "soft additive blending, as an additive one" );
            SetBlending( blending, p.Toggle( "_ZWrite", blending <= Blending.Cutout || mode == 9 ), p.Float( "_Cutoff", 0f ) );
            if ( blending == Blending.Cutout ) Clamped( "g_flAlphaCutoff", "_Cutoff", 0.5f, 0.01f, 0.99f );
            Culling( "_Cull" );
        }

        private void PoiyomiColor()
        {
            // The alpha of the colour image, with the alpha mask worked in. It only counts where something reads it
            var mode = p.Int( "_Mode", 0 );
            var opaque = mode == 0;
            var edit = TextureEdit.None;
            var maskMode = p.Int( "_MainAlphaMaskMode", 2 );
            var mask = maskMode != 0 && !opaque ? p.Texture( "_AlphaMask" ) : null;
            var ignored = p.Toggle( "_MainIgnoreTexAlpha" );
            if ( mask != null )
            {
                edit.AlphaMask = mask;
                edit.AlphaMaskMode = ignored && maskMode == 2 ? 1 : maskMode;
                edit.AlphaMaskInvert = p.Toggle( "_AlphaMaskInvert" );
                edit.AlphaMaskStrength = p.Float( "_AlphaMaskBlendStrength", 1f );
                edit.AlphaMaskOffset = p.Float( "_AlphaMaskValue", 0f );
                edit.AlphaMaskChannel = p.Declares( "_AlphaMaskR" ) ? Strongest( "_AlphaMask", out _ ) : 0;
                edit.AlphaMaskTiling = Relative( "_AlphaMask", "_MainTex" );
                if ( Moves( "_AlphaMaskValue", "_AlphaMaskBlendStrength" ) ) approximated.Add( "an animated alpha mask, held still" );
            }

            vmat.Texture( "TextureColor", Export( p.Texture( "_MainTex" ), TextureKind.Color, edit ), White );
            var color = Color( "g_vTint", "_Color", White );
            var forced = !opaque && p.Toggle( "_AlphaForceOpaque" );
            vmat.Bool( "g_bForceOpaque", forced || opaque || ignored && mask == null );
            vmat.Bool( "g_bMasksFollowColor", false );
            if ( !opaque && !forced )
            {
                var mod = p.Float( "_AlphaMod", 0f );
                vmat.Float( "g_flOpacityScale", Mathf.Clamp01( color.a + mod ) );
                Link( "_Color", ".a", "g_flOpacityScale", -1, 1f, mod );
                Link( "_AlphaMod", "", "g_flOpacityScale", -1, 1f, color.a );
            }

            ColorCoords( "_MainTex", "_MainTexPan", "_MainTexUV" );
            if ( p.Toggle( "_MainPixelMode" ) ) approximated.Add( "pixel art sampling" );
            if ( p.Toggle( "_MainTexStochastic" ) ) approximated.Add( "stochastic sampling" );

            if ( Wanted( "_MainColorAdjustToggle" ) )
            {
                Switch( "F_COLOR_ADJUST", "_MainColorAdjustToggle" );
                Float( "g_flSaturation", "_Saturation", 0f );
                Float( "g_flBrightness", "_MainBrightness", 0f );
                Float( "g_flGamma", "_MainGamma", 1f );
                if ( Wanted( "_MainHueShiftToggle" ) )
                {
                    Float( "g_flHueShift", "_MainHueShift", 0f );
                    Float( "g_flHueSpeed", "_MainHueShiftSpeed", 0f, SlowClock );
                    vmat.Bool( "g_bHueShiftHsv", p.Int( "_MainHueShiftColorSpace", 0 ) == 1 );
                    if ( p.Declares( "_MainHueShiftSelectOrShift" ) ) vmat.Bool( "g_bHueSelect", p.Int( "_MainHueShiftSelectOrShift", 1 ) == 0 );
                }

                vmat.Texture( "TextureColorAdjustMask", Tiled( "_MainColorAdjustTexture" ), White );
                if ( p.Toggle( "_ColorGradingToggle" ) && p.Float( "_MainGradationStrength", 0f ) > 0f ) missing.Add( "the gradation map" );
            }

            if ( p.Color( "_MainTintColor", Clear ).a > 0f ) missing.Add( "the tint that replaces the hue" );

            PoiyomiNormals();

            if ( Wanted( "_MainVertexColoringEnabled" ) && Counts( "_MainVertexColoring", "_MainUseVertexColorAlpha" ) )
            {
                Switch( "F_VERTEX_COLORS", "_MainVertexColoringEnabled" );
                Float( "g_flVertexColorStrength", "_MainVertexColoring", 0f );
                Float( "g_flVertexAlpha", "_MainUseVertexColorAlpha", 0f );
                Bool( "g_bVertexColorLinear", "_MainVertexColoringLinearSpace", true );
            }

            if ( Wanted( "_BackFaceEnabled" ) )
            {
                Switch( "F_BACK_FACE", "_BackFaceEnabled" );
                Map( "TextureBackFaceMap", "_BackFaceTexture", White, "g_vBackFaceSt", "g_vBackFacePan", "g_nBackFaceUv" );
                MaskMap( "TextureBackFaceMask", "_BackFaceMask", "_BackFaceMaskChannel", null );
                Color( "g_vBackFaceColor", "_BackFaceColor", White );
                Alpha( "g_flBackFaceAlpha", "_BackFaceColor", White );
                Bool( "g_bBackFaceReplaceAlpha", "_BackFaceReplaceAlpha" );
                Float( "g_flBackFaceEmission", "_BackFaceEmissionStrength", 0f );
                if ( p.Toggle( "_BackFaceHueShiftEnabled" ) ) approximated.Add( "the back face's colour without its hue shift" );
            }

            if ( Wanted( "_RGBMaskEnabled" ) )
            {
                Switch( "F_COLOR_MASK", "_RGBMaskEnabled" );
                vmat.Bool( "g_bColorMaskFromVertex", p.Int( "_RGBMaskType", 0 ) == 1 );
                vmat.Texture( "TextureColorMaskMap", Tiled( "_RGBMask" ), White );
                PoiyomiPaint( "PaintR", "_Red", "_RGBARed" );
                PoiyomiPaint( "PaintG", "_Green", "_RGBAGreen" );
                PoiyomiPaint( "PaintB", "_Blue", "_RGBABlue" );
                PoiyomiPaint( "PaintA", "_Alpha", "_RGBAAlpha" );
                if ( p.Texture( "_RGBAMetallicMaps" ) != null || p.Texture( "_RGBASmoothnessMaps" ) != null || p.Texture( "_RgbNormalR" ) != null ) missing.Add( "the colour mask's own normal, metallic and smoothness maps" );
            }
        }

        /// <summary>Whether one of the amounts is more than nothing, or may become so.</summary>
        private bool Counts( params string[] names )
        {
            foreach ( var name in names )
            {
                if ( Mathf.Abs( p.Float( name, 0f ) ) > 0.0001f ) return true;
            }

            return Moves( names );
        }

        // A map whose four channels each mean something, with its place worked in
        private string Tiled( string texture )
        {
            var edit = TextureEdit.None;
            edit.Tiling = TilingOf( texture );
            return Export( p.Texture( texture ), TextureKind.Linear, edit );
        }

        private void PoiyomiNormals()
        {
            var bump = p.Texture( "_BumpMap" );
            var detail = Wanted( "_DetailEnabled" );
            var detailNormal = detail && p.Texture( "_DetailNormalMap" ) != null ? "_DetailNormalMap" : null;
            var detailScale = "_DetailNormalMapScale";
            // 10.0 has a second normal map of its own
            if ( p.Texture( "_Bump2ndMap" ) != null )
            {
                if ( detailNormal != null )
                {
                    missing.Add( "the second normal map beside the detail one" );
                }
                else
                {
                    detailNormal = "_Bump2ndMap";
                    detailScale = "_Bump2ndScale";
                }
            }

            if ( bump != null || detailNormal != null )
            {
                vmat.Feature( "F_NORMAL_MAP" );
                vmat.Texture( "TextureBump", Export( bump, TextureKind.Normal ), FlatNormal );
                // The shader lays it by the colour's coordinates unless told otherwise
                if ( bump != null && ( Relative( "_BumpMap", "_MainTex" ) != new Vector4( 1f, 1f, 0f, 0f ) || p.Int( "_BumpMapUV", 0 ) != p.Int( "_MainTexUV", 0 ) || Moves( "_BumpMap_ST", "_MainTex_ST" ) ) )
                {
                    vmat.Bool( "g_bBumpOwnCoords", true );
                    Tiling( "g_vBumpSt", "_BumpMap" );
                    Vector2( "g_vBumpPan", "_BumpMapPan", UnityEngine.Vector4.zero, SlowClock );
                    Uv( "g_nBumpUv", "_BumpMapUV" );
                }

                Float( "g_flBumpScale", "_BumpScale", 1f );
            }

            if ( !detail && detailNormal == null ) return;

            if ( detailNormal == "_Bump2ndMap" ) vmat.Feature( "F_DETAIL" );
            else Switch( "F_DETAIL", "_DetailEnabled" );

            if ( detail )
            {
                Map( "TextureDetailMap", "_DetailTex", Grey, "g_vDetailSt", "g_vDetailPan", "g_nDetailUv" );
                Color( "g_vDetailTint", "_DetailTint", White );
                Float( "g_flDetailIntensity", "_DetailTexIntensity", 1f );
                Float( "g_flDetailBrightness", "_DetailBrightness", 1f );
                vmat.Texture( "TextureDetailMask", Tiled( "_DetailMask" ), White );
            }
            else
            {
                vmat.Float( "g_flDetailIntensity", 0f );
            }

            if ( detailNormal == null ) return;
            Map( "TextureDetailNormal", detailNormal, FlatNormal, "g_vDetailNormalSt", "g_vDetailNormalPan", "g_nDetailNormalUv", TextureKind.Normal );
            Float( "g_flDetailNormalScale", detailScale, 1f );
        }

        private void PoiyomiPaint( string layer, string name, string options )
        {
            var toggle = options + "Enable";
            if ( !Wanted( toggle ) )
            {
                vmat.Float( "g_flAlpha" + layer, 0f );
                return;
            }

            Map( "TextureMap" + layer, name + "Texture", White, "g_vSt" + layer, "g_vPan" + layer, "g_nUv" + layer );
            Color( "g_vColor" + layer, name + "Color", White );
            var on = p.Toggle( toggle );
            var alpha = p.Color( name + "Color", White ).a;
            vmat.Float( "g_flAlpha" + layer, on ? alpha : 0f );
            if ( on ) Link( name + "Color", ".a", "g_flAlpha" + layer, -1, 1f, 0f );
            Link( toggle, "", "g_flAlpha" + layer, -1, alpha, 0f );
            Int( "g_nBlendMode" + layer, options + "BlendType" );
            Float( "g_flEmission" + layer, options + "EmissionStrength", 0f );
        }

        /// <summary>The channel of a map that counts the most, by its four strengths. Poiyomi lets all four count.</summary>
        private int Strongest( string strengths, out float strength )
        {
            var best = 0;
            var used = 0;
            strength = 0f;
            for ( var i = 0; i < 4; i++ )
            {
                var value = p.Float( strengths + "RGBA"[i], i == 0 ? 1f : 0f );
                if ( value > 0.001f ) used++;
                if ( value <= strength ) continue;
                strength = value;
                best = i;
            }

            if ( used > 1 ) approximated.Add( "a map read from its strongest channel only" );
            return best;
        }

        // Where an image lies on the coordinates of another one: what both are laid by is the mesh's
        private Vector4 Relative( string texture, string to )
        {
            var own = TilingOf( texture );
            var other = TilingOf( to );
            if ( Mathf.Abs( other.x ) < 0.0001f || Mathf.Abs( other.y ) < 0.0001f ) return own;
            var x = own.x / other.x;
            var y = own.y / other.y;
            return new Vector4( x, y, own.z - other.z * x, own.w - other.w * y );
        }

        private void PoiyomiShading()
        {
            // 0 texture ramp, 1 multilayer math, 2 wrapped, 3 skin, 4 shade map, 5 flat, 6 realistic, 7 cloth, 8 SDF
            var lighting = p.Toggle( "_ShadingEnabled", true ) ? p.Int( "_LightingMode", 5 ) : 5;
            if ( Moves( "_LightingMode" ) ) approximated.Add( "an animated shading type, held still" );
            if ( lighting != 5 ) Float( "g_flShadowStrength", "_ShadowStrength", 1f );
            switch ( lighting )
            {
                case 0:
                    vmat.Int( "g_nShadingMode", 1 );
                    vmat.Texture( "TextureRamp", Export( p.Texture( "_ToonRamp" ), TextureKind.Color ), White );
                    Float( "g_flRampOffset", "_ShadowOffset", 0f );
                    Color( "g_vShadowTint", "_LightingShadowColor", White );
                    if ( p.Float( "_ToonRampCount", 1f ) > 1.5f ) approximated.Add( "several ramps in one image, the middle one for all" );
                    break;

                case 1:
                    vmat.Int( "g_nShadingMode", 3 );
                    LayeredShadows( true );
                    break;

                case 2:
                    vmat.Int( "g_nShadingMode", 4 );
                    Float( "g_flLightWrap", "_LightingWrappedWrap", 0f );
                    if ( p.Color( "_LightingWrappedColor", White ) != White ) approximated.Add( "wrapped shading without its colour" );
                    break;

                case 4:
                    PoiyomiShadeMaps();
                    break;

                case 5:
                    vmat.Int( "g_nShadingMode", 0 );
                    break;

                case 6:
                    vmat.Int( "g_nShadingMode", 4 );
                    break;

                default:
                    vmat.Int( "g_nShadingMode", 4 );
                    vmat.Float( "g_flLightWrap", 0.5f );
                    approximated.Add( lighting == 3 ? "skin shading, as a soft one" : lighting == 7 ? "cloth shading, as a soft one" : "shading by a distance field, as a soft one" );
                    break;
            }

            Clamped( "g_flMinBrightness", "_LightingMinLightBrightness", 0f, 0f, 1f );
            if ( p.Toggle( "_LightingCapEnabled", true ) ) Clamped( "g_flLightCap", "_LightingCap", 1f, 0f, 10f );
            else vmat.Float( "g_flLightCap", 10f );
            Float( "g_flMonochrome", "_LightingMonochromatic", 0f );
            if ( p.Toggle( "_LightingForceColorEnabled" ) ) missing.Add( "a light of a forced colour" );
            var direction = p.Int( "_LightingDirectionMode", 0 );
            if ( direction == 1 || direction == 2 ) missing.Add( "a light from a forced direction" );

            var occlusion = p.Texture( "_LightingAOMaps" ) != null ? "_LightingAOMaps" : p.Texture( "_LightingDetailShadowMaps" ) != null ? "_LightingDetailShadowMaps" : null;
            var border = lighting == 1 && p.Toggle( "_ShadowBorderMapToggle" ) ? p.Texture( "_ShadowBorderMask" ) : null;
            if ( occlusion != null && border != null ) missing.Add( "a map that moves the shadow's border beside the occlusion map" );
            var shadowMask = p.Texture( "_LightingShadowMasks" ) != null;
            if ( occlusion == null && border == null && !shadowMask || lighting == 5 ) return;

            vmat.Feature( "F_SHADE_MASKS" );
            vmat.Texture( "TextureOcclusionMap", occlusion == null && border != null ? ChannelOf( "_ShadowBorderMask", 0 ) : null, White );
            vmat.Texture( "TextureShadowMaskMap", null, White );
            if ( occlusion != null )
            {
                var strengths = occlusion == "_LightingAOMaps" ? "_LightDataAOStrength" : "_LightingDetailShadowStrength";
                var channel = Strongest( strengths, out _ );
                vmat.Texture( "TextureOcclusionMap", ChannelOf( occlusion, channel ), White );
                Float( "g_flOcclusionStrength", strengths + "RGBA"[channel], channel == 0 ? 1f : 0f );
                // An occlusion map darkens the shadow. Only a detail shadow map moves its edge
                if ( occlusion == "_LightingAOMaps" ) vmat.Bool( "g_bOcclusionInShadowOnly", true );
            }

            if ( shadowMask )
            {
                var channel = Strongest( "_LightingShadowMaskStrength", out _ );
                vmat.Texture( "TextureShadowMaskMap", ChannelOf( "_LightingShadowMasks", channel ), White );
                Float( "g_flShadowMaskStrength", "_LightingShadowMaskStrength" + "RGBA"[channel], channel == 0 ? 1f : 0f );
            }
        }

        private string ChannelOf( string texture, int channel )
        {
            var edit = TextureEdit.Mask( channel, false );
            edit.Tiling = TilingOf( texture );
            return Export( p.Texture( texture ), TextureKind.Linear, edit );
        }

        /// <summary>Up to three shadows over one another, each with its edge. lilToon has the same, under the same names.</summary>
        /// <param name="firstAlpha">Whether the first shadow's alpha says how strong it is: not in lilToon.</param>
        private void LayeredShadows( bool firstAlpha )
        {
            Color( "g_vShadowColor", "_ShadowColor", new Color( 0.82f, 0.76f, 0.85f, 1f ) );
            if ( firstAlpha ) Alpha( "g_flShadowAlpha", "_ShadowColor", White );
            Float( "g_flShadowBorder", "_ShadowBorder", 0.5f );
            Float( "g_flShadowBlur", "_ShadowBlur", 0.1f );
            Color( "g_vShadow2Color", "_Shadow2ndColor", Clear );
            Alpha( "g_flShadow2Alpha", "_Shadow2ndColor", Clear );
            Float( "g_flShadow2Border", "_Shadow2ndBorder", 0.5f );
            Float( "g_flShadow2Blur", "_Shadow2ndBlur", 0.3f );
            Color( "g_vShadow3Color", "_Shadow3rdColor", Clear );
            Alpha( "g_flShadow3Alpha", "_Shadow3rdColor", Clear );
            Float( "g_flShadow3Border", "_Shadow3rdBorder", 0.25f );
            Float( "g_flShadow3Blur", "_Shadow3rdBlur", 0.1f );
            Color( "g_vShadowEdgeColor", "_ShadowBorderColor", new Color( 1f, 0f, 0f, 1f ) );
            Float( "g_flShadowEdgeRange", "_ShadowBorderRange", 0f );
            Float( "g_flShadowMainStrength", "_ShadowMainStrength", 0f );
            Float( "g_flShadowAmbient", "_ShadowEnvStrength", 0f );
            if ( p.Texture( "_MultilayerMathBlurMap" ) != null || p.Texture( "_ShadowBlurMask" ) != null ) missing.Add( "a map that blurs the shadow's border" );

            var map1 = p.Texture( "_ShadowColorTex" );
            var map2 = p.Texture( "_Shadow2ndColorTex" );
            var map3 = p.Texture( "_Shadow3rdColorTex" );
            if ( map1 == null && map2 == null && map3 == null ) return;
            vmat.Feature( "F_SHADE_MAPS" );
            vmat.Texture( "TextureShadeMap1", Export( map1, TextureKind.Color ), Clear );
            vmat.Texture( "TextureShadeMap2", Export( map2, TextureKind.Color ), Clear );
            vmat.Texture( "TextureShadeMap3", Export( map3, TextureKind.Color ), Clear );
        }

        // UTS2's shade maps: two images the colour turns into under a step of light, with a feather below each step
        private void PoiyomiShadeMaps()
        {
            vmat.Int( "g_nShadingMode", 3 );
            Color( "g_vShadowColor", "_1st_ShadeColor", White );
            Step( "g_flShadowBorder", "g_flShadowBlur", "_BaseColor_Step", 0.5f, "_BaseShade_Feather" );
            Color( "g_vShadow2Color", "_2nd_ShadeColor", White );
            vmat.Float( "g_flShadow2Alpha", Counts( "_ShadeColor_Step" ) ? 1f : 0f );
            Step( "g_flShadow2Border", "g_flShadow2Blur", "_ShadeColor_Step", 0f, "_1st2nd_Shades_Feather" );

            // The shade is the image itself and not a tint of the colour, except where it is told to use the colour
            var multiplied = p.Int( "_ShadingShadeMapBlendType", 0 ) == 1;
            var firstIsBase = p.Toggle( "_Use_BaseAs1st" );
            var secondIsFirst = p.Toggle( "_Use_1stAs2nd" );
            var map1 = firstIsBase ? null : p.Texture( "_1st_ShadeMap" );
            var map2 = secondIsFirst ? map1 : p.Texture( "_2nd_ShadeMap" );
            var base1 = firstIsBase || multiplied && map1 == null;
            var base2 = secondIsFirst ? base1 : multiplied && map2 == null;
            if ( multiplied && ( map1 != null || map2 != null ) ) approximated.Add( "shade maps that multiply the colour, as ones that replace it" );
            if ( base1 && base2 ) return;
            vmat.Feature( "F_SHADE_MAPS" );
            vmat.Texture( "TextureShadeMap1", Export( map1, TextureKind.Color ), base1 ? Clear : White );
            vmat.Texture( "TextureShadeMap2", Export( map2, TextureKind.Color ), base2 ? Clear : White );
            vmat.Texture( "TextureShadeMap3", null, Clear );
        }

        private void Step( string border, string blur, string step, float fallback, string feather )
        {
            var soft = Mathf.Max( p.Float( feather, 0.0001f ), 0.0001f );
            vmat.Float( border, p.Float( step, fallback ) - soft * 0.5f );
            vmat.Float( blur, soft );
            Link( step, "", border, -1, 1f, soft * -0.5f );
            Link( feather, "", blur, -1, 1f, 0f );
        }

        private void PoiyomiOutline()
        {
            if ( !Wanted( "_EnableOutlines" ) ) return;
            if ( p.Float( "_LineWidth", 1f ) <= 0f && !Moves( "_LineWidth" ) ) return;

            Switch( "F_OUTLINE", "_EnableOutlines" );
            // Hundredths of a metre
            Float( "g_flOutlineWidth", "_LineWidth", 1f, UnitsPerMeter * 0.01f );
            Float( "g_flOutlineFixWidth", "_OutlineFixWidth", 0.5f, p.Toggle( "_OutlineFixedSize", true ) ? 1f : 0f );
            Float( "g_flOutlineMaxDistance", "_OutlinesMaxDistance", 1f, UnitsPerMeter );
            MaskMap( "TextureOutlineMask", "_OutlineMask", "_OutlineMaskChannel", null );
            Map( "TextureOutlineMap", "_OutlineTexture", White );
            Color( "g_vOutlineColor", "_LineColor", White );
            Alpha( "g_flOutlineAlpha", "_LineColor", White );
            Float( "g_flOutlineBaseMix", "_OutlineTintMix", 0f );
            Float( "g_flOutlineLit", "_OutlineLit", 1f );
            Float( "g_flOutlineShadow", "_OutlineShadowStrength", 0f );
            Float( "g_flOutlineEmission", "_OutlineEmission", 0f );
            Int( "g_nOutlineVertexColor", "_OutlineVertexColorMask" );
            Hue( "_OutlineHueShift", "g_flOutlineHueShift", "_OutlineHue", "g_flOutlineHueSpeed", "_OutlineHueOffsetSpeed" );
            if ( p.Int( "_OutlineExpansionMode", 1 ) != 1 ) approximated.Add( "an outline pushed to one side, as one all around" );
            if ( p.Toggle( "_OutlineUseVertexColorNormals" ) ) missing.Add( "outline directions kept in the vertex colours" );
        }

        private void PoiyomiDecal( int number )
        {
            var n = number == 0 ? "" : number.ToString();
            var layer = "Decal" + number;
            var toggle = "_DecalEnabled" + n;
            if ( !Wanted( toggle ) ) return;
            var color = p.Color( "_DecalColor" + n, White );
            var strength = p.Float( "_DecalAlphaIntensity" + n, 1f );
            if ( ( color.a <= 0f || strength <= 0f ) && !Moves( "_DecalColor" + n, "_DecalAlphaIntensity" + n ) ) return;

            var texture = "_DecalTexture" + n;
            Switch( "F_USE_DECAL" + number, toggle );
            Map( "TextureMap" + layer, texture, White, "g_vSt" + layer, "g_vPan" + layer );
            Uv( "g_nUv" + layer, texture + "UV" );
            // The decals share one mask, a channel each
            MaskMap( "TextureMask" + layer, "_DecalMask", "_Decal" + number + "MaskChannel", null, "_Decal" + number + "GlobalMask" );
            Color( "g_vColor" + layer, "_DecalColor" + n, White );
            vmat.Float( "g_flAlpha" + layer, color.a * strength );
            Link( "_DecalColor" + n, ".a", "g_flAlpha" + layer, -1, strength, 0f );
            Link( "_DecalAlphaIntensity" + n, "", "g_flAlpha" + layer, -1, color.a, 0f );
            Float( "g_flBlendAlpha" + layer, "_DecalBlendAlpha" + n, 1f );
            Int( "g_nBlendMode" + layer, "_DecalBlendType" + n );
            Float( "g_flEmission" + layer, "_DecalEmissionStrength" + n, 0f );
            Int( "g_nOverrideAlpha" + layer, "_DecalOverrideAlpha" + n );
            if ( p.Int( "_DecalOverrideAlpha" + n, 0 ) != 0 && p.Int( "_Decal" + number + "OverrideAlphaMode", 0 ) != 0 ) approximated.Add( "where a decal changes the opacity" );
            Vector2( "g_vPosition" + layer, "_DecalPosition" + n, new Vector4( 0.5f, 0.5f, 0f, 0f ) );
            Vector2( "g_vScale" + layer, "_DecalScale" + n, new Vector4( 1f, 1f, 1f, 0f ) );
            Float( "g_flRotation" + layer, "_DecalRotation" + n, 0f );
            Float( "g_flRotationSpeed" + layer, "_DecalRotationSpeed" + n, 0f, 2f );
            Vector4( "g_vSideOffset" + layer, "_DecalSideOffset" + n, UnityEngine.Vector4.zero );
            Int( "g_nSymmetry" + layer, "_DecalSymmetryMode" + n );
            Int( "g_nMirror" + layer, "_DecalMirroredUVMode" + n );
            Bool( "g_bTiled" + layer, "_DecalTiled" + n );
            Int( "g_nFace" + layer, "_Decal" + number + "FaceMask" );
            Hue( "_DecalHueShiftEnabled" + n, "g_flHueShift" + layer, "_DecalHueShift" + n, "g_flHueSpeed" + layer, "_DecalHueShiftSpeed" + n, "g_nHueMode" + layer, "_DecalHueShiftColorSpace" + n, "_DecalHueShiftSelectOrShift" + n );

            if ( p.Float( "_Decal" + number + "Depth", 0f ) != 0f ) approximated.Add( "a decal without its depth" );
            if ( p.Toggle( "_Decal" + number + "ChannelSeparationEnable" ) ) approximated.Add( "a decal without its colour fringes" );
            if ( p.Toggle( "_Decal" + number + "VideoEnabled" ) ) missing.Add( "a decal's video" );
            if ( p.Toggle( "_DecalColorAdjustEnabled" + n ) ) approximated.Add( "a decal without its colour adjustment" );
        }

        private void PoiyomiDissolve()
        {
            if ( !Wanted( "_EnableDissolve" ) ) return;
            // Nothing is dissolved, and nothing will be
            if ( !Counts( "_DissolveAlpha" ) && !Moves( "_EnableDissolve" ) ) return;

            Switch( "F_DISSOLVE", "_EnableDissolve" );
            var type = Mathf.Clamp( p.Int( "_DissolveType", 1 ), 1, 4 );
            vmat.Int( "g_nDissolveType", type == 2 ? 1 : type == 3 ? 2 : 0 );
            if ( type == 4 ) approximated.Add( "a dissolve from the middle, as one by its noise" );
            Float( "g_flDissolveAmount", "_DissolveAlpha", 0f );
            if ( p.Declares( "_DissolveEdgeEnabled" ) && !Wanted( "_DissolveEdgeEnabled" ) ) vmat.Float( "g_flDissolveEdgeWidth", 0f );
            else Float( "g_flDissolveEdgeWidth", "_DissolveEdgeWidth", 0.025f );
            Float( "g_flDissolveSoftness", "_DissolveSoftness", 0f );
            var inverted = p.Toggle( "_DissolveInvertNoise" );
            vmat.Texture( "TextureDissolveNoise", Export( p.Texture( "_DissolveNoiseTexture" ), TextureKind.Linear, TextureEdit.Mask( 0, inverted ) ), inverted ? UnityEngine.Color.black : White );
            Tiling( "g_vDissolveNoiseSt", "_DissolveNoiseTexture" );
            Vector2( "g_vDissolveNoisePan", "_DissolveNoiseTexturePan", UnityEngine.Vector4.zero, SlowClock );
            var detail = p.Texture( "_DissolveDetailNoise" );
            vmat.Texture( "TextureDissolveDetail", Export( detail, TextureKind.Linear, TextureEdit.Mask( 0, p.Toggle( "_DissolveInvertDetailNoise" ) ) ), Grey );
            Tiling( "g_vDissolveDetailSt", "_DissolveDetailNoise" );
            Vector2( "g_vDissolveDetailPan", "_DissolveDetailNoisePan", UnityEngine.Vector4.zero, SlowClock );
            Float( "g_flDissolveDetailStrength", "_DissolveDetailStrength", 0.1f, detail != null ? 1f : 0f );
            MaskMap( "TextureDissolveMask", "_DissolveMask", null, "_DissolveMaskInvert", "_DissolveMaskGlobalMask" );
            Map( "TextureDissolveMap", "_DissolveToTexture", White );
            Color( "g_vDissolveColor", "_DissolveTextureColor", White );
            Alpha( "g_flDissolveAlpha", "_DissolveTextureColor", White );
            Float( "g_flDissolveEmission", "_DissolveToEmissionStrength", 0f );
            Color( "g_vDissolveEdgeColor", "_DissolveEdgeColor", White );
            Float( "g_flDissolveEdgeEmission", "_DissolveEdgeEmission", 0f );
            if ( type == 2 )
            {
                Place( "g_vDissolveStart", "_DissolveStartPoint", new Vector4( 0f, -1f, 0f, 0f ), UnitsPerMeter );
                Place( "g_vDissolveEnd", "_DissolveEndPoint", new Vector4( 0f, 1f, 0f, 0f ), UnitsPerMeter );
            }
            else if ( type == 3 )
            {
                Place( "g_vDissolveStart", "_SphericalDissolveCenter", UnityEngine.Vector4.zero, UnitsPerMeter );
                Float( "g_flDissolveRadius", "_SphericalDissolveRadius", 1.5f, UnitsPerMeter );
            }

            if ( p.Float( "_ContinuousDissolve", 0f ) != 0f ) approximated.Add( "a dissolve that comes and goes by itself, held still" );
            if ( p.Toggle( "_UVTileDissolveEnabled" ) ) missing.Add( "dissolving by texture coordinate tile" );
        }

        /// <summary>A point or a direction of the mesh in Unity, as the engine has it: x forward, y left, z up.</summary>
        private void Place( string key, string property, Vector4 fallback, float scale )
        {
            var v = p.Vector( property, fallback ) * scale;
            vmat.Color( key, new Color( v.z, -v.x, v.y, 0f ) );
            Link( property, ".b", key, 0, scale, 0f );
            Link( property, ".r", key, 1, -scale, 0f );
            Link( property, ".g", key, 2, scale, 0f );
        }

        private void PoiyomiFlipbook()
        {
            if ( !Wanted( "_EnableFlipbook" ) ) return;
            var columns = 1;
            var rows = 1;
            var frames = 1;
            var sheet = textures?.ExportSheet( p.Texture( "_FlipbookTexArray" ), out columns, out rows, out frames );
            if ( textures != null && sheet == null )
            {
                missing.Add( "a flipbook without images" );
                return;
            }

            Switch( "F_FLIPBOOK", "_EnableFlipbook" );
            vmat.Texture( "TextureFlipbookMap", sheet, White );
            MaskMap( "TextureFlipbookMask", "_FlipbookMask", "_FlipbookMaskChannel", null, "_FlipbookMaskGlobalMask" );
            vmat.Vector2( "g_vFlipbookGrid", new Vector2( columns, rows ) );

            var first = 0;
            if ( p.Toggle( "_FlipbookStartAndEnd" ) )
            {
                first = Mathf.Clamp( p.Int( "_FlipbookStartFrame", 0 ), 0, frames - 1 );
                frames = Mathf.Clamp( p.Int( "_FlipbookEndFrame", frames ), first + 1, frames ) - first;
            }

            vmat.Float( "g_flFlipbookFirst", first );
            vmat.Float( "g_flFlipbookFrames", frames );
            Float( "g_flFlipbookFps", "_FlipbookFPS", 30f );
            Float( "g_flFlipbookOffset", "_FlipbookFrameOffset", 0f );
            Float( "g_flFlipbookFrame", "_FlipbookCurrentFrame", 0f );
            Bool( "g_bFlipbookManual", "_FlipbookManualFrameControl" );
            Bool( "g_bFlipbookCrossfade", "_FlipbookCrossfadeEnabled" );
            Vector2( "g_vFlipbookCrossfadeRange", "_FlipbookCrossfadeRange", new Vector4( 0.75f, 1f, 0f, 1f ) );
            Color( "g_vFlipbookColor", "_FlipbookColor", White );
            Alpha( "g_flFlipbookAlpha", "_FlipbookColor", White );
            Float( "g_flFlipbookStrength", p.Declares( "_FlipbookAlpha" ) ? "_FlipbookAlpha" : "_FlipbookReplace", 1f );
            Int( "g_nFlipbookBlendMode", "_FlipbookBlendType" );
            Float( "g_flFlipbookEmission", "_FlipbookEmissionStrength", 0f );
            Int( "g_nFlipbookOverrideAlpha", "_FlipbookAlphaControlsFinalAlpha" );
            Bool( "g_bFlipbookColorReplaces", "_FlipbookColorReplaces" );
            Bool( "g_bFlipbookLightIsAlpha", "_FlipbookIntensityControlsAlpha" );
            Bool( "g_bFlipbookTiled", "_FlipbookTiled" );
            if ( p.Declares( "_FlipbookPosition" ) )
            {
                Vector2( "g_vFlipbookPosition", "_FlipbookPosition", new Vector4( 0.5f, 0.5f, 0f, 0f ) );
                Vector2( "g_vFlipbookScale", "_FlipbookScale", new Vector4( 1f, 1f, 1f, 0f ) );
            }
            else
            {
                var place = p.Vector( "_FlipbookScaleOffset", new Vector4( 1f, 1f, 0f, 0f ) );
                vmat.Vector2( "g_vFlipbookScale", new Vector2( place.x, place.y ) );
                vmat.Vector2( "g_vFlipbookPosition", new Vector2( place.z + 0.5f, place.w + 0.5f ) );
                Link( "_FlipbookScaleOffset", ".r", "g_vFlipbookScale", 0, 1f, 0f );
                Link( "_FlipbookScaleOffset", ".g", "g_vFlipbookScale", 1, 1f, 0f );
                Link( "_FlipbookScaleOffset", ".b", "g_vFlipbookPosition", 0, 1f, 0.5f );
                Link( "_FlipbookScaleOffset", ".a", "g_vFlipbookPosition", 1, 1f, 0.5f );
            }

            Vector4( "g_vFlipbookSideOffset", "_FlipbookSideOffset", UnityEngine.Vector4.zero );
            Float( "g_flFlipbookRotation", "_FlipbookRotation", 0f );
            Float( "g_flFlipbookRotationSpeed", "_FlipbookRotationSpeed", 0f, 2f );
            Uv( "g_nFlipbookUv", "_FlipbookTexArrayUV" );
            Hue( "_FlipbookHueShiftEnabled", "g_flFlipbookHueShift", "_FlipbookHueShift", "g_flFlipbookHueSpeed", "_FlipbookHueShiftSpeed" );
        }

        private void PoiyomiHighlight()
        {
            if ( !Wanted( "_StylizedSpecular" ) ) return;
            if ( p.Int( "_StylizedReflectionMode", 0 ) == 1 )
            {
                LilReflections( "_StylizedSpecular" );
                return;
            }

            Switch( "F_HIGHLIGHT", "_StylizedSpecular" );
            Map( "TextureHighlightMap", "_HighColor_Tex", White );
            MaskMap( "TextureHighlightMask", "_Set_HighColorMask", "_Set_HighColorMaskChannel", "_StylizedSpecularInvertMask" );
            Color( "g_vHighlightColor", "_HighColor", White );
            Float( "g_flHighlightStrength", "_StylizedSpecularStrength", 1f );
            Float( "g_flHighlightSize", "_HighColor_Power", 0.2f );
            Float( "g_flHighlightFeather", "_StylizedSpecularFeather", 0f );
            Float( "g_flHighlight1Strength", "_Layer1Strength", 1f );
            Float( "g_flHighlight2Size", "_Layer2Size", 0f );
            Float( "g_flHighlight2Feather", "_StylizedSpecular2Feather", 0f );
            Float( "g_flHighlight2Strength", "_Layer2Strength", 0f );
            Bool( "g_bHighlightSoft", "_Is_SpecularToHighColor" );
            Int( "g_nHighlightBlendMode", "_Is_BlendAddToHiColor" );
            Float( "g_flHighlightLighting", "_UseLightColor", 1f );
            Float( "g_flHighlightInShadow", "_StylizedSpecularIgnoreShadow", 0f );
        }

        private void PoiyomiHair()
        {
            if ( !Wanted( "_EnableAniso" ) ) return;
            Switch( "F_HAIR", "_EnableAniso" );
            vmat.Texture( "TextureHairMap", Export( p.Texture( "_AnisoColorMap" ), TextureKind.Color ), new Color( 1f, 1f, 1f, 0f ) );
            Float( "g_flHairAdd", "_AnisoAdd", 1f );
            Float( "g_flHairReplace", "_AnisoReplace", 0f );
            Float( "g_flHairShadowMask", "_AnisoHideInShadow", 1f );
            Float( "g_flHairFade", "_AnisoFadeByLightDirection", 0f );
            Float( "g_flHairLightColor", "_AnisoUseLightColor", 1f );
            Float( "g_flHairBaseMix", "_AnisoUseBaseColor", 0f );
            Float( "g_flHairNormal", "_AnisoNormalBlend", 1f );
            for ( var i = 0; i < 2; i++ )
            {
                Color( "g_vColorHair" + i, "_Aniso" + i + "Tint", White );
                Float( "g_flPowerHair" + i, "_Aniso" + i + "Power", i == 0 ? 0f : 0.1f );
                Float( "g_flStrengthHair" + i, "_Aniso" + i + "Strength", 1f );
                Float( "g_flOffsetHair" + i, "_Aniso" + i + "Offset", 0f );
                Float( "g_flOffsetMapHair" + i, "_Aniso" + i + "OffsetMapStrength", 0f );
                Bool( "g_bAcrossHair" + i, "_Aniso" + i + "SwitchDirection" );
                Bool( "g_bToonHair" + i, "_Aniso" + i + "ToonMode" );
                Float( "g_flEdgeHair" + i, "_Aniso" + i + "Edge", 0.5f );
                Float( "g_flBlurHair" + i, "_Aniso" + i + "Blur", 0f );
            }
        }

        private static readonly string[] MatcapAmounts = { "Replace", "Multiply", "Add", "Screen", "Mixed", "AddToLight", "EmissionStrength" };

        private void PoiyomiMatcap( int number, string name, string toggle )
        {
            if ( !Wanted( toggle ) ) return;
            var layer = "Cap" + number;
            // Each way to lay it on the colour has its own amount, and only the first one starts at 1
            var seen = p.Color( name + "Color", White ).a > 0f || Moves( name + "Color" );
            var laid = false;
            foreach ( var amount in MatcapAmounts ) laid |= Counts( name + amount );
            if ( !seen || !laid ) return;

            Switch( "F_USE_CAP" + number, toggle );
            Map( "TextureMap" + layer, name, White, "g_vSt" + layer, "g_vPan" + layer );
            MaskMap( "TextureMask" + layer, name + "Mask", name + "MaskChannel", name + "MaskInvert", name + "MaskGlobalMask" );
            Color( "g_vColor" + layer, name + "Color", White );
            Alpha( "g_flAlpha" + layer, name + "Color", White );
            Float( "g_flBorder" + layer, name + "Border", 0.5f );
            Float( "g_flIntensity" + layer, name + "Intensity", 1f );
            Float( "g_flReplace" + layer, name + "Replace", 0f );
            Float( "g_flMultiply" + layer, name + "Multiply", 0f );
            Float( "g_flAdd" + layer, name + "Add", 0f );
            Float( "g_flScreen" + layer, name + "Screen", 0f );
            Float( "g_flMixed" + layer, name + "Mixed", 0f );
            Float( "g_flAddToLight" + layer, name + "AddToLight", 0f );
            Float( "g_flEmission" + layer, name + "EmissionStrength", 0f );
            Float( "g_flLightMask" + layer, name + "LightMask", 0f );
            Float( "g_flBaseColorMix" + layer, name + "BaseColorMix", 0f );
            Float( "g_flLighting" + layer, name + "LightColorMix", 0f );
            Float( "g_flNormalStrength" + layer, name + "Normal", 1f );
            Float( "g_flSmoothness" + layer, name + "Smoothness", 1f );
            Float( "g_flRotation" + layer, name + "Rotation", 0f );
            Int( "g_nUvMode" + layer, name + "UVMode", 1 );
            Hue( name + "HueShiftEnabled", "g_flHueShift" + layer, name + "HueShift", "g_flHueSpeed" + layer, name + "HueShiftSpeed", "g_nHueMode" + layer, name + "HueShiftColorSpace", name + "HueSelectOrShift" );

            // The first one's extras go by the number 0
            var extra = number == 1 ? "_Matcap0" : name;
            if ( p.Toggle( extra + "CustomNormal" ) ) approximated.Add( "a matcap without its own normal map" );
            if ( p.Toggle( name + "ApplyToAlphaEnabled" ) || p.Float( name + "AlphaOverride", 0f ) > 0f ) approximated.Add( "a matcap that doesn't change the opacity" );
            if ( p.Toggle( name + "MaskSmoothnessApply" ) ) approximated.Add( "a matcap blurred evenly" );
            if ( p.Toggle( extra + "CircleMaskEnabled" ) ) approximated.Add( "a matcap without its round mask" );
        }

        private void PoiyomiCubeMap()
        {
            if ( !Wanted( "_CubeMapEnabled" ) ) return;
            var cube = textures?.ExportCube( p.Texture( "_CubeMap" ) );
            if ( textures != null && cube == null ) return;

            Switch( "F_CUBE_MAP", "_CubeMapEnabled" );
            vmat.Texture( "TextureCubeMapMap", cube, Grey );
            MaskMap( "TextureCubeMapMask", "_CubeMapMask", "_CubeMapMaskChannel", "_CubeMapMaskInvert", "_CubeMapMaskGlobalMask" );
            vmat.Int( "g_nCubeMapMode", Mathf.Clamp( p.Int( "_CubeMapUVMode", 1 ), 0, 2 ) );
            Color( "g_vCubeMapColor", "_CubeMapColor", White );
            Float( "g_flCubeMapIntensity", "_CubeMapIntensity", 1f );
            Float( "g_flCubeMapStrength", "_CubeMapBlendAmount", 1f );
            Int( "g_nCubeMapBlendMode", "_CubemapBlendType" );
            Float( "g_flCubeMapEmission", "_CubeMapEmissionStrength", 0f );
            Float( "g_flCubeMapSmoothness", "_CubeMapSmoothness", 1f );
            Float( "g_flCubeMapNormal", "_CubeMapNormal", 1f );
            Float( "g_flCubeMapLightMask", "_CubeMapLightMask", 0f );
            Three( "g_vCubeMapRotation", "_CubeMapRotation" );
            Three( "g_vCubeMapRotationSpeed", "_CubeMapRotationPan" );
            Hue( "_CubeMapHueShiftEnabled", "g_flCubeMapHueShift", "_CubeMapHueShift", "g_flCubeMapHueSpeed", "_CubeMapHueShiftSpeed" );
            if ( p.Float( "_CubeMapBrightness", 0f ) != 0f || p.Float( "_CubeMapContrast", 1f ) != 1f || p.Float( "_CubeMapSaturation", 1f ) != 1f ) approximated.Add( "a cube map without its brightness, contrast and saturation" );
        }

        private void Three( string key, string property )
        {
            var v = p.Vector( property, UnityEngine.Vector4.zero );
            vmat.Color( key, new Color( v.x, v.y, v.z, 0f ) );
            LinkColor( property, key );
        }

        /// <param name="name">"_Rim" or "_Rim2".</param>
        /// <param name="uts">"" or "2": where the number goes in the names that come from UnityChan's shader.</param>
        private void PoiyomiRim( int number, string name, string toggle, string uts )
        {
            if ( !Wanted( toggle ) ) return;
            var layer = "Edge" + number;
            var style = Mathf.Clamp( p.Int( name + "Style", 0 ), 0, 2 );
            var color = style == 2 ? name + "Color" : name + "LightColor";
            if ( p.Color( color, White ).a <= 0f && !Moves( color ) ) return;

            Switch( "F_USE_EDGE" + number, toggle );
            vmat.Int( "g_nStyle" + layer, style );
            Color( "g_vColor" + layer, color, White );
            Alpha( "g_flAlpha" + layer, color, White );
            Hue( name + "HueShiftEnabled", "g_flHueShift" + layer, name + "HueShift", "g_flHueSpeed" + layer, name + "HueShiftSpeed", "g_nHueMode" + layer, name + "HueShiftColorSpace", name + "HueSelectOrShift" );

            if ( style == 2 )
            {
                LilRim( layer, name );
                return;
            }

            if ( style == 1 )
            {
                // UnityChan Toon Shader's: added to the colour, its mask in the green channel of its own image
                vmat.Texture( "TextureMap" + layer, null, White );
                MaskMap( "TextureMask" + layer, "_Set_Rim" + uts + "LightMask", "_Set_Rim" + uts + "LightMaskChannel", null, name + "GlobalMask" );
                Float( "g_flBias" + layer, "_Tweak_Rim" + uts + "LightMaskLevel", 0f );
                Float( "g_flWidth" + layer, "_Rim" + uts + "Light_Power", 0.1f );
                Float( "g_flBlur" + layer, "_Rim" + uts + "Light_InsideMask", 0.0001f );
                Bool( "g_bHardEdge" + layer, "_Rim" + uts + "Light_FeatherOff" );
                Float( "g_flLighting" + layer, "_Is_LightColor_Rim" + uts + "Light", 1f );
                Float( "g_flNormalStrength" + layer, "_Is_NormalMapToRim" + uts + "Light", 1f );
                vmat.Int( "g_nBlendMode" + layer, 0 );
                // Only towards the light, and perhaps another one away from it, whose colour's alpha says it is on
                Float( "g_flDirStrength" + layer, "_LightDirection_MaskOn" + uts, 0f );
                Float( "g_flDirRange" + layer, "_Tweak_LightDirection_MaskLevel" + uts, 0f );
                var away = p.Color( "_Ap_Rim" + uts + "LightColor", White );
                away.a = p.Toggle( "_Add_Antipodean_Rim" + uts + "Light" ) ? 1f : 0f;
                vmat.Vector4( "g_vIndirColor" + layer, away );
                Float( "g_flIndirRange" + layer, "_Is_LightColor_Ap_Rim" + uts + "Light", 1f );
                Float( "g_flIndirBorder" + layer, "_Ap_Rim" + uts + "Light_Power", 0.1f );
                Float( "g_flIndirBlur" + layer, "_Ap_Rim" + uts + "Light_FeatherOff", 0f );
                return;
            }

            Map( "TextureMap" + layer, name + "Tex", White );
            MaskMap( "TextureMask" + layer, name + "Mask", name + "MaskChannel", name + "MaskInvert", name + "GlobalMask" );
            Float( "g_flBias" + layer, name + "BiasIntensity", 0f );
            Float( "g_flWidth" + layer, name + "Width", 0.8f );
            if ( p.Declares( name + "Sharpness" ) )
            {
                // Before 10.0 the rim fell off between the sharpness and the width
                var edge = Mathf.Lerp( -0.05f, 1f, p.Float( name + "Width", 0.8f ) );
                vmat.Float( "g_flBlur" + layer, Mathf.Clamp01( edge - Mathf.Min( p.Float( name + "Sharpness", 0.25f ), edge ) ) );
                Link( name + "Sharpness", "", "g_flBlur" + layer, -1, -1f, edge );
            }
            else
            {
                Float( "g_flBlur" + layer, name + "Blur", 0.65f );
                Bool( "g_bLinear" + layer, name + "Linear" );
            }

            Float( "g_flPower" + layer, name + "Power", 1f );
            Bool( "g_bInvert" + layer, name + "LightingInvert" );
            Int( "g_nBlendMode" + layer, name + "PoiBlendMode" );
            Float( "g_flBlendStrength" + layer, name + "BlendStrength", 1f );
            Float( "g_flBaseColorMix" + layer, name + "BaseColorMix", 0f );
            Float( "g_flBrightness" + layer, name + "Brightness", 1f );
            Float( "g_flEmission" + layer, name + "Strength", 0f );
            FloatIf( name + "ShadowToggle", "g_flShadowMask" + layer, name + "ShadowMaskStrength", 1f );
            FloatIf( name + "ShadowToggle", "g_flShadowWidth" + layer, name + "ShadowWidth", 0f );
            vmat.Float( "g_flLighting" + layer, 0f );
            vmat.Float( "g_flNormalStrength" + layer, 1f );
        }

        private void PoiyomiEnvironmentRim()
        {
            if ( !Wanted( "_EnableEnvironmentalRim" ) ) return;
            if ( p.Float( "_RimEnviroIntensity", 1f ) <= 0f && !Moves( "_RimEnviroIntensity" ) ) return;
            Switch( "F_ENV_RIM", "_EnableEnvironmentalRim" );
            MaskMap( "TextureEnvRimMask", "_RimEnviroMask", "_RimEnviroChannel", null );
            Float( "g_flEnvRimWidth", "_RimEnviroWidth", 0.45f );
            Float( "g_flEnvRimSharpness", "_RimEnviroSharpness", 0f );
            Float( "g_flEnvRimMinBrightness", "_RimEnviroMinBrightness", 0f );
            Float( "g_flEnvRimIntensity", "_RimEnviroIntensity", 1f );
        }

        private void PoiyomiBacklight()
        {
            if ( Wanted( "_BacklightEnabled" ) && ( p.Color( "_BacklightColor", White ).maxColorComponent > 0f || Moves( "_BacklightColor" ) ) )
            {
                Switch( "F_BACKLIGHT", "_BacklightEnabled" );
                LinearColor( "g_vBacklightColor", "_BacklightColor", new Color( 0.85f, 0.8f, 0.7f, 1f ) );
                LilBacklight();
            }

            if ( !Wanted( "_SubsurfaceScattering" ) ) return;
            Switch( "F_SCATTERING", "_SubsurfaceScattering" );
            MaskMap( "TextureScatteringMask", "_SSSThicknessMap", null, null );
            Color( "g_vScatteringColor", "_SSSColor", new Color( 1f, 0f, 0f, 1f ) );
            Float( "g_flScatteringThickness", "_SSSThicknessMod", -1f );
            Float( "g_flScatteringStrength", "_SSSStrength", 0.25f );
            Float( "g_flScatteringSpread", "_SSSSpread", 5f );
            Float( "g_flScatteringDistortion", "_SSSDistortion", 1f );
            Float( "g_flScatteringBaseMix", "_SSSBaseColorMix", 0f );
        }

        private void PoiyomiGlitter()
        {
            if ( !Wanted( "_GlitterEnable" ) ) return;
            Switch( "F_GLITTER", "_GlitterEnable" );
            var mode = Mathf.Clamp( p.Int( "_GlitterMode", 0 ), 0, 2 );
            // Before 10.0 the linear glitter blinked; since then it is lilToon's
            var linear = mode == 1 && p.Declares( "_GlitterLinearSpeed" );
            vmat.Int( "g_nGlitterMode", mode == 1 && !linear ? 3 : mode );
            vmat.Texture( "TextureGlitterMap", Export( p.Texture( "_GlitterColorMap" ), TextureKind.Color ), White );
            vmat.Texture( "TextureGlitterShapeMap", Export( p.Texture( "_GlitterTexture" ), TextureKind.Color ), White );
            MaskMap( "TextureGlitterMask", "_GlitterMask", "_GlitterMaskChannel", "_GlitterMaskInvert", "_GlitterMaskGlobalMask" );
            Bool( "g_bGlitterSquare", "_GlitterShape" );
            LinearColor( "g_vGlitterColor", "_GlitterColor", White );
            Alpha( "g_flGlitterAlpha", "_GlitterColor", White );
            Uv( "g_nGlitterUv", "_GlitterUV" );
            vmat.Int( "g_nGlitterLayers", Mathf.Clamp( p.Int( "_GlitterLayers", 2 ), 1, 4 ) );
            var frequency = p.Float( "_GlitterFrequency", 300f );
            vmat.Vector2( "g_vGlitterFrequency", new Vector2( frequency, frequency ) );
            Link( "_GlitterFrequency", "", "g_vGlitterFrequency", 0, 1f, 0f );
            Link( "_GlitterFrequency", "", "g_vGlitterFrequency", 1, 1f, 0f );
            Vector2( "g_vGlitterPan", "_GlitterUVPanning", UnityEngine.Vector4.zero, SlowClock );
            if ( p.Toggle( "_GlitterRandomSize" ) )
            {
                Vector2( "g_vGlitterSize", "_GlitterMinMaxSize", new Vector4( 0.1f, 0.5f, 0f, 1f ) );
            }
            else
            {
                var size = p.Float( "_GlitterSize", 0.3f );
                vmat.Vector2( "g_vGlitterSize", new Vector2( size, size ) );
                Link( "_GlitterSize", "", "g_vGlitterSize", 0, 1f, 0f );
                Link( "_GlitterSize", "", "g_vGlitterSize", 1, 1f, 0f );
            }

            Float( "g_flGlitterJitter", "_GlitterRandomLocation", 1f );
            if ( linear )
            {
                Float( "g_flGlitterBrightness", "_GlitterLinearBrightness", 3f );
                Float( "g_flGlitterMinBrightness", "_GlitterLinearMinBrightness", 0f );
                Float( "g_flGlitterSpeed", "_GlitterLinearSpeed", 0.25f, SlowClock );
                Float( "g_flGlitterSensitivity", "_GlitterLinearSensitivity", 0.25f );
                Float( "g_flGlitterContrast", "_GlitterLinearContrast", 50f );
                Float( "g_flGlitterPostContrast", "_GlitterLinearPostContrast", 1f );
                Float( "g_flGlitterAngle", "_GlitterLinearAngle", 0f );
            }
            else
            {
                Float( "g_flGlitterBrightness", "_GlitterBrightness", 3f );
                Float( "g_flGlitterMinBrightness", "_GlitterMinBrightness", 0f );
                Float( "g_flGlitterSpeed", "_GlitterSpeed", 10f );
                Float( "g_flGlitterAngle", "_GlitterAngleRange", 90f );
                Float( "g_flGlitterBias", "_GlitterBias", 0.8f );
                if ( mode == 1 ) Float( "g_flGlitterContrast", "_GlitterCenterSize", 0.08f );
                else Float( "g_flGlitterContrast", "_GlitterContrast", 300f );
            }

            Float( "g_flGlitterBaseMix", "_GlitterUseSurfaceColor", 0f );
            Bool( "g_bGlitterRandomColors", "_GlitterRandomColors" );
            var saturation = p.Vector( "_GlitterMinMaxSaturation", new Vector4( 0.8f, 1f, 0f, 1f ) );
            var brightness = p.Vector( "_GlitterMinMaxBrightness", new Vector4( 0.8f, 1f, 0f, 1f ) );
            vmat.Vector4( "g_vGlitterColorRange", new Vector4( saturation.x, saturation.y, brightness.x, brightness.y ) );
            Float( "g_flGlitterShadowMask", "_GlitterHideInShadow", 0f );
            Float( "g_flGlitterLighting", "_GlitterScaleWithLighting", 0f );
            Float( "g_flGlitterNormal", "_GlitterUseNormals", 0f );
            Bool( "g_bGlitterReplace", "_GlitterBlendType" );
            Hue( "_GlitterHueShiftEnabled", "g_flGlitterHueShift", "_GlitterHueShift", "g_flGlitterHueSpeed", "_GlitterHueShiftSpeed" );
            if ( p.Toggle( "_GlitterRandomRotation" ) || p.Float( "_GlitterTextureRotation", 0f ) != 0f ) approximated.Add( "glitter whose flakes all point the same way" );
            if ( p.Toggle( "_GlitterSpriteSheetEnabled" ) ) approximated.Add( "glitter without its sprite sheet" );
        }

        private void PoiyomiReflections()
        {
            if ( Wanted( "_MochieBRDF" ) )
            {
                Switch( "F_SPECULAR", "_MochieBRDF" );
                var metallic = Channel( "_MochieMetallicMapsMetallicChannel", 0, "_MochieMetallicMapInvert" );
                var smooth = Channel( "_MochieMetallicMapsRoughnessChannel", 1, "_MochieRoughnessMapInvert" );
                var reflections = Channel( "_MochieMetallicMapsReflectionMaskChannel", 2, "_MochieReflectionMaskInvert" );
                var highlights = Channel( "_MochieMetallicMapsSpecularMaskChannel", 3, "_MochieSpecularMaskInvert" );
                vmat.Texture( "TextureMetallicSmoothness", Packed( "_MochieMetallicMaps", metallic, smooth ), Filled( metallic, smooth ) );
                vmat.Texture( "TextureSpecularMask", Packed( "_MochieMetallicMaps", reflections, highlights ), Filled( reflections, highlights ) );
                Float( "g_flMetallic", "_MochieMetallicMultiplier", 0f );
                // Named for the roughness, but it is how smooth the surface is
                Float( "g_flSmoothness", "_MochieRoughnessMultiplier", 1f );
                Float( "g_flSpecularStrength", "_MochieSpecularStrength", 1f );
                Float( "g_flReflectionStrength", "_MochieReflectionStrength", 1f );
                Color( "g_vSpecularTint", "_MochieSpecularTint", White );
                Color( "g_vReflectionTint", "_MochieReflectionTint", White );
                if ( p.Toggle( "_Specular2ndLayer" ) ) approximated.Add( "one highlight instead of two" );
                if ( p.Toggle( "_MochieForceFallback" ) && p.Texture( "_MochieReflCube" ) != null ) approximated.Add( "reflections of the map instead of the material's own cube map" );
            }

            if ( !Wanted( "_ClearCoatBRDF" ) ) return;
            Switch( "F_CLEAR_COAT", "_ClearCoatBRDF" );
            var pack = TextureEdit.Pack(
                Channel( "_ClearCoatMapsClearCoatMaskChannel", 0, "_ClearCoatMaskInvert" ),
                Channel( "_ClearCoatMapsRoughnessChannel", 1, "_ClearCoatSmoothnessMapInvert" ),
                Channel( "_ClearCoatMapsReflectionMaskChannel", 2, "_ClearCoatReflectionMaskInvert" ),
                Channel( "_ClearCoatMapsSpecularMaskChannel", 3, "_ClearCoatSpecularMaskInvert" ) );
            pack.Tiling = TilingOf( "_ClearCoatMaps" );
            vmat.Texture( "TextureClearCoatMap", Export( p.Texture( "_ClearCoatMaps" ), TextureKind.Linear, pack ), White );
            Float( "g_flClearCoatStrength", "_ClearCoatStrength", 1f );
            Float( "g_flClearCoatSmoothness", "_ClearCoatSmoothness", 1f );
            Float( "g_flClearCoatReflection", "_ClearCoatReflectionStrength", 1f );
            Float( "g_flClearCoatHighlight", "_ClearCoatSpecularStrength", 1f );
            Float( "g_flClearCoatNormal", "_ClearCoatNormalSelect", 0f );
            if ( p.Color( "_ClearCoatReflectionTint", White ) != White || p.Color( "_ClearCoatSpecularTint", White ) != White ) approximated.Add( "a clear coat without its tints" );
        }

        private int Channel( string property, int fallback, string invert )
        {
            var channel = p.Int( property, fallback );
            return ( channel < 0 || channel > 3 ? TextureEdit.ChannelWhite : channel ) + ( p.Toggle( invert ) ? TextureEdit.Inverted : 0 );
        }

        private string Packed( string texture, int red, int green )
        {
            var edit = TextureEdit.Pack( red, green, TextureEdit.ChannelWhite, TextureEdit.ChannelWhite );
            edit.Tiling = TilingOf( texture );
            return Export( p.Texture( texture ), TextureKind.Linear, edit );
        }

        // Without an image every channel is white, or black where it is turned around
        private static Color Filled( int red, int green )
        {
            return new Color( ( red & TextureEdit.Inverted ) != 0 ? 0f : 1f, ( green & TextureEdit.Inverted ) != 0 ? 0f : 1f, 1f, 1f );
        }

        private static readonly string[] InTheDark = { "_GITDEMinEmissionMultiplier", "_GITDEMaxEmissionMultiplier", "_GITDEMinLight", "_GITDEMaxLight" };

        private void PoiyomiEmission( int number )
        {
            var n = number == 0 ? "" : number.ToString();
            var layer = "Glow" + number;
            var toggle = "_EnableEmission" + n;
            if ( !Wanted( toggle ) ) return;
            var strength = "_EmissionStrength" + n;
            var color = "_EmissionColor" + n;
            if ( !Counts( strength ) ) return;
            if ( p.Color( color, White ).maxColorComponent <= 0f && p.Theme( color ) == null && !Moves( color ) ) return;

            Switch( "F_USE_GLOW" + number, toggle );
            Map( "TextureMap" + layer, "_EmissionMap" + n, White, "g_vSt" + layer, "g_vPan" + layer, "g_nUv" + layer );
            MaskMap( "TextureMask" + layer, "_EmissionMask" + n, "_EmissionMask" + n + "Channel", "_EmissionMaskInvert" + n, "_EmissionMask" + number + "GlobalMask" );
            LinearColor( "g_vColor" + layer, color, White );
            Float( "g_flStrength" + layer, strength, 0f );
            Float( "g_flBaseColorMix" + layer, "_EmissionBaseColorAsMap" + n, 0f );
            Float( "g_flReplace" + layer, "_EmissionReplace" + n, 0f );
            Hue( "_EmissionHueShiftEnabled" + n, "g_flHueShift" + layer, "_EmissionHueShift" + n, "g_flHueSpeed" + layer, "_EmissionHueShiftSpeed" + n, "g_nHueMode" + layer, "_EmissionHueShiftColorSpace" + n, "_EmissionHueSelectOrShift" + n );

            if ( Wanted( "_EmissionCenterOutEnabled" + n ) )
            {
                Bool( "g_bCenterOut" + layer, "_EmissionCenterOutEnabled" + n );
                Float( "g_flCenterOutSpeed" + layer, "_EmissionCenterOutSpeed" + n, 5f, SlowClock );
            }

            if ( Wanted( "_EmissionBlinkingEnabled" + n ) )
            {
                Bool( "g_bBlink" + layer, "_EmissionBlinkingEnabled" + n );
                Float( "g_flBlinkMin" + layer, "_EmissiveBlink_Min" + n, 0f );
                Float( "g_flBlinkMax" + layer, "_EmissiveBlink_Max" + n, 1f );
                Float( "g_flBlinkVelocity" + layer, "_EmissiveBlink_Velocity" + n, 4f );
                Float( "g_flBlinkOffset" + layer, "_EmissionBlinkingOffset" + n, 0f );
            }

            if ( Wanted( "_ScrollingEmission" + n ) )
            {
                Bool( "g_bScroll" + layer, "_ScrollingEmission" + n );
                // Along the mesh in metres: the engine's units are smaller
                Place( "g_vScrollDirection" + layer, "_EmissiveScroll_Direction" + n, new Vector4( 0f, -10f, 0f, 0f ), 1f / UnitsPerMeter );
                Float( "g_flScrollWidth" + layer, "_EmissiveScroll_Width" + n, 10f );
                Float( "g_flScrollVelocity" + layer, "_EmissiveScroll_Velocity" + n, 10f );
                Float( "g_flScrollInterval" + layer, "_EmissiveScroll_Interval" + n, 20f );
                Float( "g_flScrollOffset" + layer, "_EmissionScrollingOffset" + n, 0f );
                if ( p.Toggle( "_EmissionScrollingUseCurve" + n ) ) approximated.Add( "a scrolling emission without its own curve" );
            }

            if ( Wanted( "_EnableGITDEmission" + n ) )
            {
                Bool( "g_bDark" + layer, "_EnableGITDEmission" + n );
                vmat.Vector4( "g_vDarkRange" + layer, new Vector4( p.Float( InTheDark[0] + n, 1f ), p.Float( InTheDark[1] + n, 0f ), p.Float( InTheDark[2] + n, 0f ), p.Float( InTheDark[3] + n, 1f ) ) );
                for ( var i = 0; i < 4; i++ ) Link( InTheDark[i] + n, "", "g_vDarkRange" + layer, i, 1f, 0f );
            }

            if ( p.Float( "_EmissionFluorescence" + n, 0f ) > 0f ) approximated.Add( "emission without its fluorescence" );
            if ( p.Float( "_EmissionSaturation" + n, 0f ) != 0f ) approximated.Add( "emission without its saturation" );
        }

        private void PoiyomiVertices()
        {
            if ( p.Toggle( "_VertexManipulationsEnabled" ) )
            {
                var still = new Vector4( 0f, 0f, 0f, 1f );
                var one = new Vector4( 1f, 1f, 1f, 1f );
                var moved = p.Vector( "_VertexManipulationLocalTranslation", still ) != still || p.Vector( "_VertexManipulationWorldTranslation", still ) != still
                    || p.Vector( "_VertexManipulationLocalScale", one ) != one || p.Vector( "_VertexManipulationLocalRotation", still ) != still
                    || p.Float( "_VertexManipulationHeight", 0f ) != 0f;
                if ( moved || p.Toggle( "_VertexGlitchingEnabled" ) || p.Toggle( "_VertexWindEnabled" ) ) missing.Add( "vertices moved by the material" );
            }

            if ( p.Toggle( "_EnableUDIMFaceDiscardOptions" ) ) missing.Add( "faces hidden by their texture coordinate tile" );
            DiscardTiles( "_EnableUDIMDiscardOptions" );
        }

        /// <summary>Parts hidden by the square of texture coordinates they lie in. lilToon has it under the same names.</summary>
        private void DiscardTiles( string toggle )
        {
            if ( !Wanted( toggle ) ) return;
            Switch( "F_DISCARD_TILES", toggle );
            var set = p.Int( "_UDIMDiscardUV", 0 );
            vmat.Int( "g_nDiscardUv", set == 1 ? 1 : 0 );
            if ( set > 1 ) approximated.Add( "parts hidden by the third or fourth texture coordinates, read as the first" );
            for ( var row = 0; row < 4; row++ )
            {
                var hidden = UnityEngine.Vector4.zero;
                for ( var column = 0; column < 4; column++ )
                {
                    var name = "_UDIMDiscardRow" + row + "_" + column;
                    hidden[column] = p.Float( name, 0f );
                    Link( name, "", "g_vDiscardRow" + row, column, 1f, 0f );
                }

                vmat.Vector4( "g_vDiscardRow" + row, hidden );
            }

            // By the second coordinates the hidden pixels are cut out, which an opaque material has no test for
            if ( set == 1 && blends == Blending.Opaque ) vmat.Feature( "F_CUTOUT" );
        }
    }
}
