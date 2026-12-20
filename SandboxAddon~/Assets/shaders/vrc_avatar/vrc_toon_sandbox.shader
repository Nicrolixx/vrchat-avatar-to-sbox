// VRC Toon: the toon material the VRChat avatar exporter converts Poiyomi Toon, lilToon and Unity's Standard materials to.
//
// One light map for the whole pixel, as Poiyomi builds it: every light's half-Lambert term, weighted by the light it
// gives, read through a ramp texture, an edge or layers of them. The surface's own colour comes first (detail, masks,
// dissolve, decals), then the layers laid on it (matcaps, rims, glitter, emission), then what the light adds.
//
// The maths of the effects follows Poiyomi Toon 9.3 and 10.0 (MIT, Copyright (c) 2026 Poiyomi Labs) and lilToon 2.4 (MIT,
// Copyright (c) 2020-2026 lilxyzw), so a converted material keeps its look.
//
// The effects are [noinline]: put into one function, this shader takes the compiler ten minutes instead of one.
import sbox.surface.v1;

/// The mesh's own data, carried to the pixel: its vertex colour, and where the vertex was before any bone moved it.
public struct ToonVaryings
{
	public float4 Color : COLOR0;
	public float3 BindPosition : TEXCOORD4;
	// The vertex's row among those its part's morphs move, from 1, and the part
	public float2 Morph : TEXCOORD2;
}

/// What the layers read of the pixel. The engine's own input holds matrices and more, and is copied for each function.
struct ToonPixel
{
	float3 Position;
	float3 Normal;
	float3 TangentU;
	float3 TangentV;
	float3 View;
	float2 Uv;
	float2 Uv2;
	float2 UvDdx;
	float2 UvDdy;
	float2 ScreenUv;
	float2 ScreenPosition;
	float Time;
	bool FrontFace;
	bool Gradients;
	float3 BindPosition;
	float4 VertexColor;
	float4 VertexTint;

	__init( SurfaceInput<ToonVaryings> i )
	{
		Position = i.Position;
		Normal = i.Normal;
		TangentU = i.TangentU;
		TangentV = i.TangentV;
		View = i.View;
		Uv = i.Uv;
		Uv2 = i.Uv2;
		UvDdx = i.UvDdx;
		UvDdy = i.UvDdy;
		ScreenUv = i.ScreenUv;
		ScreenPosition = i.ScreenPosition.xy;
		Time = i.Time;
		FrontFace = i.FrontFace;
		Gradients = i.Gradients;
		BindPosition = i.Varyings.BindPosition;
		VertexColor = i.Varyings.Color;
		VertexTint = i.VertexTint;
	}

	float4 Sample( MaterialTexture2D texture, float2 uv ) { return Sample( texture, uv, g_MaterialFiltering ); }

	float4 Sample( MaterialTexture2D texture, float2 uv, SamplerState filtering )
	{
		// Where the engine has no derivatives to pick a mip with
		if ( kSampleWithGradients || Gradients ) return texture.SampleGrad( filtering, uv, UvDdx, UvDdy );
		return texture.Sample( filtering, uv );
	}

	float4 SampleGrad( MaterialTexture2D texture, float2 uv, float2 dx, float2 dy ) { return texture.SampleGrad( g_MaterialFiltering, uv, dx, dy ); }
	float4 SampleLevel( MaterialTexture2D texture, float2 uv, float level ) { return texture.SampleLevel( g_MaterialFiltering, uv, level ); }
	float4 SampleLevel( MaterialTexture2D texture, float2 uv, float level, SamplerState filtering ) { return texture.SampleLevel( filtering, uv, level ); }
}

/// What an emission slot past the first holds: each instance's keys carry its name (MapGlow1, g_flStrengthGlow1).
public struct GlowLayer
{
	[Srgb, Input( Inputs.Map, "", 5, 1 ), InputSpace( Inputs.Map, ColorSpace.Srgb ), InputDefault( Inputs.Map, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.Map )] Texture2D Map;
	[Input( Inputs.Mask, "", 5, 2 ), InputSpace( Inputs.Mask, ColorSpace.Linear ), InputDefault( Inputs.Mask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.Mask )] Texture2D Mask;
	[Order( 10 )] float3 Color = float3( 1, 1, 1 );   // linear, as Unity stores an HDR colour
	[Order( 11 ), Range( 0, 20 )] float Strength;
	[Order( 12 ), Range( 0, 1 )] float BaseColorMix;
	[Order( 13 ), Range( 0, 4 )] float Replace;
	[Order( 14 )] float4 St = float4( 1, 1, 0, 0 );
	[Order( 15 )] float2 Pan;
	[Order( 16 ), Range( 0, 10 )] int Uv;
	[Order( 20 )] bool CenterOut;
	[Order( 21 )] float CenterOutSpeed;
	[Order( 30 )] bool Scroll;
	[Order( 31 )] float3 ScrollDirection;
	[Order( 32 )] float ScrollWidth = 10;
	[Order( 33 )] float ScrollVelocity = 10;
	[Order( 34 )] float ScrollInterval = 20;
	[Order( 35 )] float ScrollOffset;
	[Order( 40 )] bool Blink;
	[Order( 41 )] float BlinkMin;
	[Order( 42 )] float BlinkMax = 1;
	[Order( 43 )] float BlinkVelocity = 4;
	[Order( 44 )] float BlinkOffset;
	[Order( 45 )] bool BlinkHard;
	[Order( 50 )] float HueShift;
	[Order( 51 )] float HueSpeed;
	[Order( 52 ), Range( 0, 3 )] int HueMode;
	[Order( 60 )] bool Dark;                                  // brighter or dimmer by how lit the pixel is
	[Order( 61 )] float4 DarkRange = float4( 1, 0, 0, 1 );   // strength in the dark and in the light, then both amounts of light
}

/// What a matcap past the second holds, and what the first two add to their older parameters.
public struct MatcapLayer
{
	[Srgb, Input( Inputs.Map, "", 5, 1 ), InputSpace( Inputs.Map, ColorSpace.Srgb ), InputDefault( Inputs.Map, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.Map )] Texture2D Map;
	[Input( Inputs.Mask, "", 5, 2 ), InputSpace( Inputs.Mask, ColorSpace.Linear ), InputDefault( Inputs.Mask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.Mask )] Texture2D Mask;
	[Order( 10 ), Color] float3 Color = float3( 1, 1, 1 );
	[Order( 11 ), Range( 0, 1 )] float Alpha = 1;
	[Order( 12 ), Range( 0, 5 )] float Border = 0.5;
	[Order( 13 ), Range( 0, 5 )] float Intensity = 1;
	[Order( 14 ), Range( 0, 1 )] float Replace;
	[Order( 15 ), Range( 0, 1 )] float Multiply;
	[Order( 16 ), Range( 0, 1 )] float Add;
	[Order( 17 ), Range( 0, 1 )] float Screen;
	[Order( 18 ), Range( 0, 1 )] float Mixed;
	[Order( 19 ), Range( 0, 20 )] float Emission;
	[Order( 20 ), Range( 0, 1 )] float LightMask;
	[Order( 21 ), Range( 0, 1 )] float AddToLight;
	[Order( 22 ), Range( 0, 1 )] float BaseColorMix;
	[Order( 23 ), Range( 0, 1 )] float Lighting;          // how much the light's colour tints it
	[Order( 24 ), Range( 0, 1 )] float NormalStrength = 1;
	[Order( 25 ), Range( 0, 1 )] float Smoothness = 1;
	[Order( 26 ), Range( -1, 1 )] float Rotation;         // half turns
	[Order( 27 ), Range( 0, 4 )] int UvMode = 1;
	[Order( 28 )] float4 St = float4( 1, 1, 0, 0 );
	[Order( 29 )] float2 Pan;
	[Order( 30 )] float HueShift;
	[Order( 31 )] float HueSpeed;
	[Order( 32 ), Range( 0, 3 )] int HueMode;
}

/// One of the two bands of light across hair.
public struct HairLayer
{
	[Order( 10 ), Color] float3 Color = float3( 1, 1, 1 );
	[Order( 11 ), Range( 0, 1 )] float Power;
	[Order( 12 ), Range( 0, 1 )] float Strength = 1;
	[Order( 13 ), Range( -1, 1 )] float Offset;
	[Order( 14 ), Range( 0, 1 )] float OffsetMap;
	[Order( 15 )] bool Across;
	[Order( 16 )] bool Toon;
	[Order( 17 ), Range( 0, 1 )] float Edge = 0.5;
	[Order( 18 ), Range( 0, 1 )] float Blur;
}

/// What the second rim light holds, and what the first adds to its older parameters.
public struct RimLayer
{
	[Srgb, Input( Inputs.Map, "", 5, 1 ), InputSpace( Inputs.Map, ColorSpace.Srgb ), InputDefault( Inputs.Map, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.Map )] Texture2D Map;
	[Input( Inputs.Mask, "", 5, 2 ), InputSpace( Inputs.Mask, ColorSpace.Linear ), InputDefault( Inputs.Mask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.Mask )] Texture2D Mask;
	[Order( 10 ), Options( "Poiyomi | UTS2 | lilToon" ), Range( 0, 2 )] int Style;
	[Order( 11 ), Color] float3 Color = float3( 1, 1, 1 );
	[Order( 12 ), Range( 0, 1 )] float Alpha = 1;
	[Order( 13 ), Range( 0, 1 )] float Width = 0.8;       // UTS2: its power. lilToon: its border
	[Order( 14 ), Range( 0, 1 )] float Blur = 0.65;       // UTS2: the inside mask
	[Order( 15 ), Range( 0, 50 )] float Power = 1;
	[Order( 16 )] bool Linear;
	[Order( 17 )] bool Invert;
	[Order( 18 )] bool HardEdge;                          // UTS2: no feather
	[Order( 19 ), Options( "Add | Replace | Multiply | Mixed | Screen" ), Range( 0, 4 )] int BlendMode;
	[Order( 20 ), Range( 0, 1 )] float BlendStrength = 1;
	[Order( 21 ), Range( 0, 1 )] float BaseColorMix;
	[Order( 22 ), Range( 0, 10 )] float Brightness = 1;
	[Order( 23 ), Range( 0, 20 )] float Emission;
	[Order( 24 ), Range( 0, 1 )] float ShadowMask;
	[Order( 25 ), Range( 0, 1 )] float ShadowWidth;
	[Order( 26 ), Range( 0, 1 )] float Lighting;
	[Order( 27 ), Range( 0, 1 )] float NormalStrength = 1;
	[Order( 28 ), Range( 0, 1 )] float Bias;
	[Order( 30 ), Range( 0, 1 )] float DirStrength;       // lilToon: how much the light's side matters
	[Order( 31 ), Range( -1, 1 )] float DirRange;
	[Order( 32 ), Range( -1, 1 )] float IndirRange;
	[Order( 33 )] float4 IndirColor = float4( 1, 1, 1, 1 );
	[Order( 34 ), Range( 0, 1 )] float IndirBorder = 0.5;
	[Order( 35 ), Range( 0, 1 )] float IndirBlur = 0.1;
	[Order( 40 )] float HueShift;
	[Order( 41 )] float HueSpeed;
	[Order( 42 ), Range( 0, 3 )] int HueMode;
}

/// A decal: an image placed on the texture coordinates. Positions are Unity's, v counted from the bottom.
public struct DecalLayer
{
	[Srgb, Input( Inputs.Map, "", 5, 1 ), InputSpace( Inputs.Map, ColorSpace.Srgb ), InputDefault( Inputs.Map, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.Map )] Texture2D Map;
	[Input( Inputs.Mask, "", 5, 2 ), InputSpace( Inputs.Mask, ColorSpace.Linear ), InputDefault( Inputs.Mask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.Mask )] Texture2D Mask;
	[Order( 10 ), Color] float3 Color = float3( 1, 1, 1 );
	[Order( 11 ), Range( 0, 1 )] float Alpha = 1;
	[Order( 12 ), Range( 0, 1 )] float BlendAlpha = 1;
	[Order( 13 ), Range( 0, 20 )] int BlendMode;
	[Order( 14 ), Range( 0, 20 )] float Emission;
	[Order( 15 ), Range( 0, 6 )] int OverrideAlpha;
	[Order( 20 )] float2 Position = float2( 0.5, 0.5 );
	[Order( 21 )] float2 Scale = float2( 1, 1 );
	[Order( 22 )] float Rotation;
	[Order( 23 )] float RotationSpeed;
	[Order( 24 )] float4 SideOffset;
	[Order( 25 ), Range( 0, 2 )] int Symmetry;
	[Order( 26 ), Range( 0, 4 )] int Mirror;
	[Order( 27 )] bool Tiled;
	[Order( 28 ), Range( 0, 10 )] int Uv;
	[Order( 29 )] float4 St = float4( 1, 1, 0, 0 );
	[Order( 30 )] float2 Pan;
	[Order( 31 ), Range( 0, 2 )] int Face;
	[Order( 40 )] float HueShift;
	[Order( 41 )] float HueSpeed;
	[Order( 42 ), Range( 0, 3 )] int HueMode;
}

/// The colour a channel of the RGBA mask paints.
public struct MaskedColor
{
	[Srgb, Input( Inputs.Map, "", 5, 1 ), InputSpace( Inputs.Map, ColorSpace.Srgb ), InputDefault( Inputs.Map, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.Map )] Texture2D Map;
	[Order( 10 ), Color] float3 Color = float3( 1, 1, 1 );
	[Order( 11 ), Range( 0, 1 )] float Alpha;
	[Order( 12 ), Range( 0, 20 )] int BlendMode;
	[Order( 13 ), Range( 0, 20 )] float Emission;
	[Order( 14 )] float4 St = float4( 1, 1, 0, 0 );
	[Order( 15 )] float2 Pan;
	[Order( 16 ), Range( 0, 10 )] int Uv;
}

/// The surface before any light: what the layers below and the lighting work on.
struct ToonBase
{
	float3 Color;
	float Alpha;
	float3 Normal;
	float3 Emission;
	float2 Uv;       // the colour map's
	float2 MaskUv;   // the masks'
	float3 FlipColor;
	float FlipAlpha;
}

/// The light of the pixel, as the layers ask about it.
struct ToonLight
{
	float3 Color;         // all of it, between the floor and the cap
	float3 Ramped;        // the light map through the ramp
	float Map;            // 0 turned from the light, 1 facing it
	float RampedAmount;
	float ToLight;        // the normal against the light's direction, -1 to 1
	float3 Direction;     // towards the light, as near as one direction can tell
	float ViewToLight;    // the view against it
	float ToView;         // the normal against the view, 0 to 1
}

[Subsurface( SubsurfaceModel.Wrap ), Stream( Stream.Color ), Stream( Stream.SecondaryUv ), ShaderFlagIf( "NoZPrepass", "SkipPrepass" )]
public struct VrcToon : ISurface
{
	typealias Varyings = ToonVaryings;

	// The ramp and the matcaps must not wrap at their edges
	[Sampler( Filter.Trilinear, Address.Clamp )] SamplerState g_VrcToonClamp;

	[Group( "Rendering" ), Feature, AlphaTest] bool Cutout;
	[Group( "Rendering" ), Feature, Blend( BlendMode.Alpha )] bool Transparent;
	[Group( "Rendering" ), Range( 0.01, 0.99 ), ShowIf( "Cutout != 0" )] float AlphaCutoff = 0.5;
	[Group( "Rendering" ), Range( 0, 1 )] float OpacityScale = 1;

	[Srgb, Input( Inputs.Color, "Color", 10, 10 ), InputSpace( Inputs.Color, ColorSpace.Srgb ), InputDefault( Inputs.Color, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.Color )] Texture2D ColorMap;
	[Group( "Color" ), Color] float3 Tint = float3( 1, 1, 1 );
	[Group( "Color" )] float2 TexCoordScale = float2( 1, 1 );
	[Group( "Color" )] float2 TexCoordOffset;

	// Poiyomi's colour adjust: 0 leaves saturation and brightness as they are
	[Group( "Color Adjust" ), Feature] bool ColorAdjust;
	[Group( "Color Adjust" ), Range( 0, 1 ), ShowIf( "ColorAdjust != 0" )] float HueShift;
	[Group( "Color Adjust" ), ShowIf( "ColorAdjust != 0" )] bool HueShiftHsv;
	[Group( "Color Adjust" ), Range( -1, 10 ), ShowIf( "ColorAdjust != 0" )] float Saturation;
	[Group( "Color Adjust" ), Range( -1, 2 ), ShowIf( "ColorAdjust != 0" )] float Brightness;
	[Group( "Color Adjust" ), Range( 0.01, 5 ), ShowIf( "ColorAdjust != 0" )] float Gamma = 1;

	[Group( "Normal" ), Feature] bool NormalMap;
	[When( "NormalMap" ), Input( Inputs.Bump, "Normal", 10, 10 ), InputSpace( Inputs.Bump, ColorSpace.Linear ), Process( Inputs.Bump, ImageOp.NormalizeNormals ), InputDefault( Inputs.Bump, 0.5, 0.5, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.Bump )] Texture2D Bump;
	[Group( "Normal" ), Range( 0, 10 ), ShowIf( "NormalMap != 0" )] float BumpScale = 1;

	// 0 flat, 1 ramp texture, 2 one edge, 3 layered edges, 4 lit
	[Group( "Shading" ), Options( "Flat | Ramp Texture | Two Tone | Layered | Lit" ), Range( 0, 4 )] int ShadingMode = 1;
	[Srgb, Input( Inputs.Ramp, "Shading", 10, 10 ), InputSpace( Inputs.Ramp, ColorSpace.Srgb ), InputDefault( Inputs.Ramp, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.Ramp )] Texture2D Ramp;
	[Group( "Shading" ), Range( -1, 1 ), ShowIf( "ShadingMode == 1" )] float RampOffset;
	[Group( "Shading" ), Color, ShowIf( "ShadingMode >= 2" )] float3 ShadowColor = float3( 0.7, 0.75, 0.85 );
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode >= 2" )] float ShadowBorder = 0.5;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode >= 2" )] float ShadowBlur = 0.1;
	[Group( "Shading" ), Range( 0, 1 )] float ShadowStrength = 1;
	[Group( "Shading" ), Color] float3 ShadowTint = float3( 1, 1, 1 );
	// How much the light keeps of its direction: 0 lights the avatar evenly from everywhere
	[Group( "Lighting" ), Range( 0, 1 )] float MinBrightness = 0.05;
	[Group( "Lighting" ), Range( 0, 10 )] float LightCap = 1.5;
	[Group( "Lighting" ), Range( 0, 1 )] float AmbientNormalInfluence = 0.25;
	[Group( "Lighting" ), Range( 0, 1 )] float ReceiveShadows = 0.5;

	// Linear, as Unity stores an HDR colour




	// The engine's own highlights and reflections, for materials that had Poiyomi's reflections and specular on
	[Group( "Specular" ), Feature] bool Specular;
	[When( "Specular" ), Input( Inputs.MetallicSmoothness, "Specular", 10, 10 ), InputSpace( Inputs.MetallicSmoothness, ColorSpace.Linear ), InputDefault( Inputs.MetallicSmoothness, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.MetallicSmoothness )] Texture2D MetallicSmoothness;   // r metalness, g smoothness
	[Group( "Specular" ), Range( 0, 1 ), ShowIf( "Specular != 0" )] float Metallic;
	[Group( "Specular" ), Range( 0, 1 ), ShowIf( "Specular != 0" )] float Smoothness = 0.5;
	[Group( "Specular" ), Range( 0, 5 ), ShowIf( "Specular != 0" )] float SpecularStrength = 1;
	[Group( "Specular" ), Range( 0, 1 ), ShowIf( "Specular != 0" )] float ReflectionStrength = 1;

	// ---- What follows is off unless the material turns it on. A switch is a value of the material, not a variant of the
	// shader: nothing is compiled for a combination, and what is off costs a branch. Speeds are per second, and texture
	// coordinates (St: scale then offset) are Unity's, v counted from the bottom.

	[Group( "Rendering" ), Feature, Blend( BlendMode.Premultiplied )] bool Premultiplied;
	[Group( "Rendering" ), Feature, Blend( BlendMode.Additive )] bool Additive;
	[Group( "Rendering" ), Feature, Blend( BlendMode.Multiply )] bool Multiplicative;
	[Group( "Rendering" ), Feature, Blend( BlendMode.Mod2x )] bool MultiplicativeTwice;
	[Group( "Rendering" ), Feature, DepthWrite] bool WriteDepth = true;   // a blended material says which
	// The opacity needs what the depth passes can't read (dissolve, a decal or flipbook that sets it, the vertex colour's
	// alpha, another set of texture coordinates): the game sets it, and the draw stays out of the depth prepass
	[Group( "Rendering" ), Feature] bool SkipPrepass;
	// Only the far side is drawn: the game turns the triangles over, and this the normals
	[Group( "Rendering" ), Feature] bool InsideOut;
	[Group( "Rendering" )] bool ForceOpaque;               // the image's alpha means nothing
	[Group( "Rendering" )] bool Dither;                    // a half transparent edge as a pattern of kept and dropped pixels
	[Group( "Rendering" )] bool MasksFollowColor = true;   // masks share the colour map's scale and offset

	// The mesh drawn again, inside out and pushed along its normals (VrcAvatarBuilder adds it). The same shader draws both,
	// so whatever is animated on the material is animated on its outline.
	[Group( "Outline" ), Feature] bool Outline;
	[Group( "Outline" )] bool OutlinePass;
	[Srgb, When( "Outline" ), Input( Inputs.OutlineMap, "Outline", 10, 10 ), InputSpace( Inputs.OutlineMap, ColorSpace.Srgb ), InputDefault( Inputs.OutlineMap, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.OutlineMap )] Texture2D OutlineMap;
	[When( "Outline" ), Input( Inputs.OutlineMask, "Outline", 10, 20 ), InputSpace( Inputs.OutlineMask, ColorSpace.Linear ), InputDefault( Inputs.OutlineMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.OutlineMask )] Texture2D OutlineMask;
	[Group( "Outline" ), Color, ShowIf( "Outline != 0" )] float3 OutlineColor = float3( 1, 1, 1 );
	[Group( "Outline" ), Range( 0, 1 ), ShowIf( "Outline != 0" )] float OutlineAlpha = 1;
	[Group( "Outline" ), Range( 0, 2 ), ShowIf( "Outline != 0" )] float OutlineWidth = 0.04;     // units
	[Group( "Outline" ), Range( 0, 1 ), ShowIf( "Outline != 0" )] float OutlineFixWidth = 0.5;   // how much thinner up close
	[Group( "Outline" ), ShowIf( "Outline != 0" )] float OutlineMaxDistance = 39.37;
	[Group( "Outline" ), Range( 0, 1 ), ShowIf( "Outline != 0" )] float OutlineBaseMix;
	[Group( "Outline" ), Range( 0, 1 ), ShowIf( "Outline != 0" )] float OutlineLit = 1;
	[Group( "Outline" ), Range( 0, 1 ), ShowIf( "Outline != 0" )] float OutlineShadow;
	[Group( "Outline" ), Range( 0, 20 ), ShowIf( "Outline != 0" )] float OutlineEmission;
	[Group( "Outline" ), Range( 0, 4 ), ShowIf( "Outline != 0" )] int OutlineVertexColor;        // 1 to 4: a channel of the vertex colour thins it
	[Group( "Outline" ), ShowIf( "Outline != 0" )] float OutlineHueShift;
	[Group( "Outline" ), ShowIf( "Outline != 0" )] float OutlineHueSpeed;

	// Unity's UDIM discard: the mesh's parts by the square of texture coordinates they lie in, 1 to hide
	[Group( "Discarded Tiles" ), Feature] bool DiscardTiles;
	[Group( "Discarded Tiles" ), Range( 0, 1 ), ShowIf( "DiscardTiles != 0" )] int DiscardUv;
	[Group( "Discarded Tiles" ), ShowIf( "DiscardTiles != 0" )] float4 DiscardRow0;
	[Group( "Discarded Tiles" ), ShowIf( "DiscardTiles != 0" )] float4 DiscardRow1;
	[Group( "Discarded Tiles" ), ShowIf( "DiscardTiles != 0" )] float4 DiscardRow2;
	[Group( "Discarded Tiles" ), ShowIf( "DiscardTiles != 0" )] float4 DiscardRow3;

	[Group( "Color" ), Range( 0, 10 )] int ColorUv;
	[Group( "Color" )] float2 ColorPan;
	[Group( "Color Adjust" ), ShowIf( "ColorAdjust != 0" )] float HueSpeed;
	[Group( "Color Adjust" ), ShowIf( "ColorAdjust != 0" )] bool HueSelect;
	// r hue, g brightness, b saturation
	[When( "ColorAdjust" ), Input( Inputs.ColorAdjustMask, "Color Adjust", 10, 10 ), InputSpace( Inputs.ColorAdjustMask, ColorSpace.Linear ), InputDefault( Inputs.ColorAdjustMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.ColorAdjustMask )] Texture2D ColorAdjustMask;

	[Group( "Vertex Color" ), Feature] bool VertexColors;
	[Group( "Vertex Color" ), Range( 0, 1 ), ShowIf( "VertexColors != 0" )] float VertexColorStrength = 1;
	[Group( "Vertex Color" ), ShowIf( "VertexColors != 0" )] bool VertexColorLinear;
	[Group( "Vertex Color" ), Range( 0, 1 ), ShowIf( "VertexColors != 0" )] float VertexAlpha;

	[Group( "Detail" ), Feature] bool Detail;
	[Srgb, When( "Detail" ), Input( Inputs.DetailMap, "Detail", 10, 10 ), InputSpace( Inputs.DetailMap, ColorSpace.Srgb ), InputDefault( Inputs.DetailMap, 0.5, 0.5, 0.5 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.DetailMap )] Texture2D DetailMap;
	[When( "Detail" ), Input( Inputs.DetailNormal, "Detail", 10, 20 ), InputSpace( Inputs.DetailNormal, ColorSpace.Linear ), InputDefault( Inputs.DetailNormal, 0.5, 0.5, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.DetailNormal )] Texture2D DetailNormal;
	[When( "Detail" ), Input( Inputs.DetailMask, "Detail", 10, 30 ), InputSpace( Inputs.DetailMask, ColorSpace.Linear ), InputDefault( Inputs.DetailMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.DetailMask )] Texture2D DetailMask;   // r colour, g normal
	[Group( "Detail" ), Color, ShowIf( "Detail != 0" )] float3 DetailTint = float3( 1, 1, 1 );
	[Group( "Detail" ), Range( 0, 10 ), ShowIf( "Detail != 0" )] float DetailIntensity = 1;
	[Group( "Detail" ), Range( 0, 2 ), ShowIf( "Detail != 0" )] float DetailBrightness = 1;
	[Group( "Detail" ), Range( 0, 10 ), ShowIf( "Detail != 0" )] float DetailNormalScale;
	[Group( "Detail" ), ShowIf( "Detail != 0" )] float4 DetailSt = float4( 1, 1, 0, 0 );
	[Group( "Detail" ), ShowIf( "Detail != 0" )] float2 DetailPan;
	[Group( "Detail" ), Range( 0, 10 ), ShowIf( "Detail != 0" )] int DetailUv;
	[Group( "Detail" ), ShowIf( "Detail != 0" )] float4 DetailNormalSt = float4( 1, 1, 0, 0 );
	[Group( "Detail" ), ShowIf( "Detail != 0" )] float2 DetailNormalPan;
	[Group( "Detail" ), Range( 0, 10 ), ShowIf( "Detail != 0" )] int DetailNormalUv;

	[Group( "Back Face" ), Feature] bool BackFace;
	[Srgb, When( "BackFace" ), Input( Inputs.BackFaceMap, "Back Face", 10, 10 ), InputSpace( Inputs.BackFaceMap, ColorSpace.Srgb ), InputDefault( Inputs.BackFaceMap, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.BackFaceMap )] Texture2D BackFaceMap;
	[When( "BackFace" ), Input( Inputs.BackFaceMask, "Back Face", 10, 20 ), InputSpace( Inputs.BackFaceMask, ColorSpace.Linear ), InputDefault( Inputs.BackFaceMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.BackFaceMask )] Texture2D BackFaceMask;
	[Group( "Back Face" ), Color, ShowIf( "BackFace != 0" )] float3 BackFaceColor = float3( 1, 1, 1 );
	[Group( "Back Face" ), Range( 0, 1 ), ShowIf( "BackFace != 0" )] float BackFaceAlpha = 1;
	[Group( "Back Face" ), ShowIf( "BackFace != 0" )] bool BackFaceReplaceAlpha;
	[Group( "Back Face" ), Range( 0, 20 ), ShowIf( "BackFace != 0" )] float BackFaceEmission;
	[Group( "Back Face" ), ShowIf( "BackFace != 0" )] float4 BackFaceSt = float4( 1, 1, 0, 0 );
	[Group( "Back Face" ), ShowIf( "BackFace != 0" )] float2 BackFacePan;
	[Group( "Back Face" ), Range( 0, 10 ), ShowIf( "BackFace != 0" )] int BackFaceUv;

	[Group( "Color Mask" ), Feature] bool ColorMask;
	[When( "ColorMask" ), Input( Inputs.ColorMaskMap, "Color Mask", 10, 10 ), InputSpace( Inputs.ColorMaskMap, ColorSpace.Linear ), InputDefault( Inputs.ColorMaskMap, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.ColorMaskMap )] Texture2D ColorMaskMap;
	[Group( "Color Mask" ), ShowIf( "ColorMask != 0" )] bool ColorMaskFromVertex;
	[Group( "Color Mask, Red" ), When( "ColorMask" )] MaskedColor PaintR;
	[Group( "Color Mask, Green" ), When( "ColorMask" )] MaskedColor PaintG;
	[Group( "Color Mask, Blue" ), When( "ColorMask" )] MaskedColor PaintB;
	[Group( "Color Mask, Alpha" ), When( "ColorMask" )] MaskedColor PaintA;

	[Group( "Decal 0" ), Feature] bool UseDecal0;
	[Group( "Decal 0" ), When( "UseDecal0" )] DecalLayer Decal0;
	[Group( "Decal 1" ), Feature] bool UseDecal1;
	[Group( "Decal 1" ), When( "UseDecal1" )] DecalLayer Decal1;
	[Group( "Decal 2" ), Feature] bool UseDecal2;
	[Group( "Decal 2" ), When( "UseDecal2" )] DecalLayer Decal2;
	[Group( "Decal 3" ), Feature] bool UseDecal3;
	[Group( "Decal 3" ), When( "UseDecal3" )] DecalLayer Decal3;

	[Group( "Dissolve" ), Feature] bool Dissolve;
	[When( "Dissolve" ), Input( Inputs.DissolveNoise, "Dissolve", 10, 10 ), InputSpace( Inputs.DissolveNoise, ColorSpace.Linear ), InputDefault( Inputs.DissolveNoise, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.DissolveNoise )] Texture2D DissolveNoise;
	[When( "Dissolve" ), Input( Inputs.DissolveDetail, "Dissolve", 10, 20 ), InputSpace( Inputs.DissolveDetail, ColorSpace.Linear ), InputDefault( Inputs.DissolveDetail, 0.5, 0.5, 0.5 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.DissolveDetail )] Texture2D DissolveDetail;
	[When( "Dissolve" ), Input( Inputs.DissolveMask, "Dissolve", 10, 30 ), InputSpace( Inputs.DissolveMask, ColorSpace.Linear ), InputDefault( Inputs.DissolveMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.DissolveMask )] Texture2D DissolveMask;
	[Srgb, When( "Dissolve" ), Input( Inputs.DissolveMap, "Dissolve", 10, 40 ), InputSpace( Inputs.DissolveMap, ColorSpace.Srgb ), InputDefault( Inputs.DissolveMap, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.DissolveMap )] Texture2D DissolveMap;
	[Group( "Dissolve" ), Options( "Noise | Point To Point | Spherical | lilToon Mask | lilToon Uv Line | lilToon Uv Distance | lilToon Line | lilToon Distance" ), Range( 0, 7 ), ShowIf( "Dissolve != 0" )] int DissolveType;
	[Group( "Dissolve" ), Range( -10, 10 ), ShowIf( "Dissolve != 0" )] float DissolveAmount;
	[Group( "Dissolve" ), Range( 0, 1 ), ShowIf( "Dissolve != 0" )] float DissolveSoftness;
	[Group( "Dissolve" ), Range( 0, 1 ), ShowIf( "Dissolve != 0" )] float DissolveEdgeWidth = 0.025;
	[Group( "Dissolve" ), Range( 0, 1 ), ShowIf( "Dissolve != 0" )] float DissolveDetailStrength;
	[Group( "Dissolve" ), Color, ShowIf( "Dissolve != 0" )] float3 DissolveColor = float3( 1, 1, 1 );
	[Group( "Dissolve" ), Range( 0, 1 ), ShowIf( "Dissolve != 0" )] float DissolveAlpha;   // the opacity of what is dissolved
	[Group( "Dissolve" ), Range( 0, 20 ), ShowIf( "Dissolve != 0" )] float DissolveEmission;
	[Group( "Dissolve" ), Color, ShowIf( "Dissolve != 0" )] float3 DissolveEdgeColor = float3( 1, 1, 1 );
	[Group( "Dissolve" ), Range( 0, 20 ), ShowIf( "Dissolve != 0" )] float DissolveEdgeEmission;
	[Group( "Dissolve" ), ShowIf( "Dissolve != 0" )] float4 DissolveNoiseSt = float4( 1, 1, 0, 0 );
	[Group( "Dissolve" ), ShowIf( "Dissolve != 0" )] float2 DissolveNoisePan;
	[Group( "Dissolve" ), ShowIf( "Dissolve != 0" )] float4 DissolveDetailSt = float4( 1, 1, 0, 0 );
	[Group( "Dissolve" ), ShowIf( "Dissolve != 0" )] float2 DissolveDetailPan;
	[Group( "Dissolve" ), ShowIf( "Dissolve != 0" )] float3 DissolveStart;   // units, in the mesh as it was bound
	[Group( "Dissolve" ), ShowIf( "Dissolve != 0" )] float3 DissolveEnd = float3( 0, 0, 1 );
	[Group( "Dissolve" ), ShowIf( "Dissolve != 0" )] float DissolveRadius = 39.37;

	[Group( "Flipbook" ), Feature] bool Flipbook;
	[Srgb, When( "Flipbook" ), Input( Inputs.FlipbookMap, "Flipbook", 10, 10 ), InputSpace( Inputs.FlipbookMap, ColorSpace.Srgb ), InputDefault( Inputs.FlipbookMap, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.FlipbookMap )] Texture2D FlipbookMap;
	[When( "Flipbook" ), Input( Inputs.FlipbookMask, "Flipbook", 10, 20 ), InputSpace( Inputs.FlipbookMask, ColorSpace.Linear ), InputDefault( Inputs.FlipbookMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.FlipbookMask )] Texture2D FlipbookMask;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float2 FlipbookGrid = float2( 1, 1 );   // columns and rows of the sheet
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float FlipbookFrames = 1;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float FlipbookFps = 30;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float FlipbookOffset;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float FlipbookFirst;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float FlipbookFrame;                    // the one shown, when told by hand
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] bool FlipbookManual;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] bool FlipbookCrossfade;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float2 FlipbookCrossfadeRange = float2( 0.75, 1 );
	[Group( "Flipbook" ), Color, ShowIf( "Flipbook != 0" )] float3 FlipbookColor = float3( 1, 1, 1 );
	[Group( "Flipbook" ), Range( 0, 1 ), ShowIf( "Flipbook != 0" )] float FlipbookAlpha = 1;
	[Group( "Flipbook" ), Range( 0, 1 ), ShowIf( "Flipbook != 0" )] float FlipbookStrength = 1;
	[Group( "Flipbook" ), Range( 0, 20 ), ShowIf( "Flipbook != 0" )] int FlipbookBlendMode;
	[Group( "Flipbook" ), Range( 0, 20 ), ShowIf( "Flipbook != 0" )] float FlipbookEmission;
	[Group( "Flipbook" ), Range( 0, 2 ), ShowIf( "Flipbook != 0" )] int FlipbookOverrideAlpha;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] bool FlipbookColorReplaces;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] bool FlipbookLightIsAlpha;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] bool FlipbookTiled;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float2 FlipbookPosition = float2( 0.5, 0.5 );
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float2 FlipbookScale = float2( 1, 1 );
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float4 FlipbookSideOffset;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float FlipbookRotation;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float FlipbookRotationSpeed;
	[Group( "Flipbook" ), Range( 0, 10 ), ShowIf( "Flipbook != 0" )] int FlipbookUv;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float FlipbookHueShift;
	[Group( "Flipbook" ), ShowIf( "Flipbook != 0" )] float FlipbookHueSpeed;

	// More of the shading. Mode 3: up to three shadow layers over one another, each with its edge (Poiyomi's multilayer
	// math, lilToon's shadow). Mode 4: the light's own falloff, as a lit shader has it
	[Group( "Shading" ), Range( 0, 1 )] float ShadowAlpha = 1;
	[Group( "Shading" ), Range( -1, 1 ), ShowIf( "ShadingMode == 4" )] float LightWrap;
	[Group( "Shading" ), Feature] bool ShadeMaps;
	[Srgb, When( "ShadeMaps" ), Input( Inputs.ShadeMap1, "Shading", 20, 10 ), InputSpace( Inputs.ShadeMap1, ColorSpace.Srgb ), InputDefault( Inputs.ShadeMap1, 0.0, 0.0, 0.0, 0.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.ShadeMap1 )] Texture2D ShadeMap1;
	[Srgb, When( "ShadeMaps" ), Input( Inputs.ShadeMap2, "Shading", 20, 20 ), InputSpace( Inputs.ShadeMap2, ColorSpace.Srgb ), InputDefault( Inputs.ShadeMap2, 0.0, 0.0, 0.0, 0.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.ShadeMap2 )] Texture2D ShadeMap2;
	[Srgb, When( "ShadeMaps" ), Input( Inputs.ShadeMap3, "Shading", 20, 30 ), InputSpace( Inputs.ShadeMap3, ColorSpace.Srgb ), InputDefault( Inputs.ShadeMap3, 0.0, 0.0, 0.0, 0.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.ShadeMap3 )] Texture2D ShadeMap3;
	[Group( "Shading" ), Color, ShowIf( "ShadingMode == 3" )] float3 Shadow2Color;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode == 3" )] float Shadow2Alpha;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode == 3" )] float Shadow2Border = 0.5;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode == 3" )] float Shadow2Blur = 0.3;
	[Group( "Shading" ), Color, ShowIf( "ShadingMode == 3" )] float3 Shadow3Color;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode == 3" )] float Shadow3Alpha;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode == 3" )] float Shadow3Border = 0.25;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode == 3" )] float Shadow3Blur = 0.1;
	[Group( "Shading" ), Color, ShowIf( "ShadingMode == 3" )] float3 ShadowEdgeColor = float3( 1, 0, 0 );
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode == 3" )] float ShadowEdgeRange;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode == 3" )] float ShadowMainStrength;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadingMode == 3" )] float ShadowAmbient;
	[Group( "Shading" ), Feature] bool ShadeMasks;
	[When( "ShadeMasks" ), Input( Inputs.OcclusionMap, "Shading", 20, 40 ), InputSpace( Inputs.OcclusionMap, ColorSpace.Linear ), InputDefault( Inputs.OcclusionMap, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.OcclusionMap )] Texture2D OcclusionMap;
	[When( "ShadeMasks" ), Input( Inputs.ShadowMaskMap, "Shading", 20, 50 ), InputSpace( Inputs.ShadowMaskMap, ColorSpace.Linear ), InputDefault( Inputs.ShadowMaskMap, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.ShadowMaskMap )] Texture2D ShadowMaskMap;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadeMasks != 0" )] float OcclusionStrength = 1;
	[Group( "Shading" ), ShowIf( "ShadeMasks != 0" )] bool OcclusionInShadowOnly;   // it darkens the shadow, and moves no edge
	[Group( "Normal" ), ShowIf( "NormalMap != 0" )] bool BumpOwnCoords;   // laid apart from the colour
	[Group( "Normal" ), ShowIf( "NormalMap != 0" )] int BumpUv;
	[Group( "Normal" ), ShowIf( "NormalMap != 0" )] float4 BumpSt = float4( 1, 1, 0, 0 );
	[Group( "Normal" ), ShowIf( "NormalMap != 0" )] float2 BumpPan;
	[Group( "Shading" ), Range( 0, 1 ), ShowIf( "ShadeMasks != 0" )] float ShadowMaskStrength = 1;
	[Group( "Lighting" ), Range( 0, 1 )] float Monochrome;
	[Group( "Lighting" ), Range( 0, 1 )] float Unlit;
	// lilToon lights the colour first and lays matcaps and rims over it; Poiyomi lays them on the colour and lights the whole
	[Group( "Lighting" )] bool LayersOverLight;
	// The emission, glitter and backlight colours are given as they look rather than as light (lilToon's)
	[Group( "Lighting" )] bool GammaColors;

	[Group( "Backlight" ), Feature] bool Backlight;
	[Srgb, When( "Backlight" ), Input( Inputs.BacklightMap, "Backlight", 10, 10 ), InputSpace( Inputs.BacklightMap, ColorSpace.Srgb ), InputDefault( Inputs.BacklightMap, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.BacklightMap )] Texture2D BacklightMap;
	[Group( "Backlight" ), ShowIf( "Backlight != 0" )] float3 BacklightColor = float3( 0.69, 0.6, 0.45 );   // linear: it may pass 1
	[Group( "Backlight" ), Range( 0, 1 ), ShowIf( "Backlight != 0" )] float BacklightAlpha = 1;
	[Group( "Backlight" ), Range( 0, 1 ), ShowIf( "Backlight != 0" )] float BacklightBaseMix;
	[Group( "Backlight" ), Range( 0, 1 ), ShowIf( "Backlight != 0" )] float BacklightBorder = 0.35;
	[Group( "Backlight" ), Range( 0, 1 ), ShowIf( "Backlight != 0" )] float BacklightBlur = 0.05;
	[Group( "Backlight" ), ShowIf( "Backlight != 0" )] float BacklightDirectivity = 5;
	[Group( "Backlight" ), Range( 0, 1 ), ShowIf( "Backlight != 0" )] float BacklightView = 1;
	[Group( "Backlight" ), ShowIf( "Backlight != 0" )] bool BacklightFrontOnly = true;

	[Group( "Scattering" ), Feature] bool Scattering;
	[When( "Scattering" ), Input( Inputs.ScatteringMask, "Scattering", 10, 10 ), InputSpace( Inputs.ScatteringMask, ColorSpace.Linear ), InputDefault( Inputs.ScatteringMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.ScatteringMask )] Texture2D ScatteringMask;   // the thickness
	[Group( "Scattering" ), Color, ShowIf( "Scattering != 0" )] float3 ScatteringColor = float3( 1, 0, 0 );
	[Group( "Scattering" ), Range( -1, 1 ), ShowIf( "Scattering != 0" )] float ScatteringThickness = -1;
	[Group( "Scattering" ), Range( 0, 5 ), ShowIf( "Scattering != 0" )] float ScatteringStrength = 0.25;
	[Group( "Scattering" ), ShowIf( "Scattering != 0" )] float ScatteringSpread = 5;
	[Group( "Scattering" ), Range( 0, 1 ), ShowIf( "Scattering != 0" )] float ScatteringDistortion = 1;
	[Group( "Scattering" ), Range( 0, 1 ), ShowIf( "Scattering != 0" )] float ScatteringBaseMix;

	// The bands of light across hair: each strand is a thread, which shines all around itself
	[Group( "Hair" ), Feature] bool Hair;
	[Srgb, When( "Hair" ), Input( Inputs.HairMap, "Hair", 10, 10 ), InputSpace( Inputs.HairMap, ColorSpace.Srgb ), InputDefault( Inputs.HairMap, 1.0, 1.0, 1.0, 0.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.HairMap )] Texture2D HairMap;   // the alpha moves the bands
	[Group( "Hair" ), Range( 0, 1 ), ShowIf( "Hair != 0" )] float HairAdd = 1;
	[Group( "Hair" ), Range( 0, 1 ), ShowIf( "Hair != 0" )] float HairReplace;
	[Group( "Hair" ), Range( 0, 1 ), ShowIf( "Hair != 0" )] float HairShadowMask = 1;
	[Group( "Hair" ), Range( 0, 1 ), ShowIf( "Hair != 0" )] float HairFade;
	[Group( "Hair" ), Range( 0, 1 ), ShowIf( "Hair != 0" )] float HairLightColor = 1;
	[Group( "Hair" ), Range( 0, 1 ), ShowIf( "Hair != 0" )] float HairBaseMix;
	[Group( "Hair" ), Range( 0, 1 ), ShowIf( "Hair != 0" )] float HairNormal = 1;
	[Group( "Hair 0" ), When( "Hair" )] HairLayer Hair0;
	[Group( "Hair 1" ), When( "Hair" )] HairLayer Hair1;

	[Group( "Highlight" ), Feature] bool Highlight;
	[Srgb, When( "Highlight" ), Input( Inputs.HighlightMap, "Highlight", 10, 10 ), InputSpace( Inputs.HighlightMap, ColorSpace.Srgb ), InputDefault( Inputs.HighlightMap, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.HighlightMap )] Texture2D HighlightMap;
	[When( "Highlight" ), Input( Inputs.HighlightMask, "Highlight", 10, 20 ), InputSpace( Inputs.HighlightMask, ColorSpace.Linear ), InputDefault( Inputs.HighlightMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.HighlightMask )] Texture2D HighlightMask;
	[Group( "Highlight" ), Color, ShowIf( "Highlight != 0" )] float3 HighlightColor = float3( 1, 1, 1 );
	[Group( "Highlight" ), Range( 0, 1 ), ShowIf( "Highlight != 0" )] float HighlightStrength = 1;
	[Group( "Highlight" ), Range( 0, 1 ), ShowIf( "Highlight != 0" )] float HighlightSize = 0.2;
	[Group( "Highlight" ), Range( 0, 1 ), ShowIf( "Highlight != 0" )] float HighlightFeather;
	[Group( "Highlight" ), Range( 0, 1 ), ShowIf( "Highlight != 0" )] float Highlight1Strength = 1;
	[Group( "Highlight" ), Range( 0, 1 ), ShowIf( "Highlight != 0" )] float Highlight2Size;
	[Group( "Highlight" ), Range( 0, 1 ), ShowIf( "Highlight != 0" )] float Highlight2Feather;
	[Group( "Highlight" ), Range( 0, 1 ), ShowIf( "Highlight != 0" )] float Highlight2Strength;
	[Group( "Highlight" ), ShowIf( "Highlight != 0" )] bool HighlightSoft;
	[Group( "Highlight" ), Options( "Replace | Add | Screen | Multiply" ), Range( 0, 3 ), ShowIf( "Highlight != 0" )] int HighlightBlendMode;
	[Group( "Highlight" ), Range( 0, 1 ), ShowIf( "Highlight != 0" )] float HighlightLighting = 1;
	[Group( "Highlight" ), Range( 0, 1 ), ShowIf( "Highlight != 0" )] float HighlightInShadow;

	[Group( "Matcap Layer 1" ), Feature] bool UseCap1;
	[Group( "Matcap Layer 1" ), When( "UseCap1" )] MatcapLayer Cap1;
	[Group( "Matcap Layer 2" ), Feature] bool UseCap2;
	[Group( "Matcap Layer 2" ), When( "UseCap2" )] MatcapLayer Cap2;
	[Group( "Matcap Layer 3" ), Feature] bool UseCap3;
	[Group( "Matcap Layer 3" ), When( "UseCap3" )] MatcapLayer Cap3;
	[Group( "Matcap Layer 4" ), Feature] bool UseCap4;
	[Group( "Matcap Layer 4" ), When( "UseCap4" )] MatcapLayer Cap4;

	// A cube map as a square image: the octahedron its directions fold into, Unity's axes (TextureExporter writes it so)
	[Group( "Cube Map" ), Feature] bool CubeMap;
	[Srgb, When( "CubeMap" ), Input( Inputs.CubeMapMap, "Cube Map", 10, 10 ), InputSpace( Inputs.CubeMapMap, ColorSpace.Srgb ), InputDefault( Inputs.CubeMapMap, 0.5, 0.5, 0.5, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.CubeMapMap )] Texture2D CubeMapMap;
	[When( "CubeMap" ), Input( Inputs.CubeMapMask, "Cube Map", 10, 20 ), InputSpace( Inputs.CubeMapMask, ColorSpace.Linear ), InputDefault( Inputs.CubeMapMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.CubeMapMask )] Texture2D CubeMapMask;
	[Group( "Cube Map" ), Options( "Sky | Reflection | Normal" ), Range( 0, 2 ), ShowIf( "CubeMap != 0" )] int CubeMapMode = 1;
	[Group( "Cube Map" ), Color, ShowIf( "CubeMap != 0" )] float3 CubeMapColor = float3( 1, 1, 1 );
	[Group( "Cube Map" ), Range( 0, 10 ), ShowIf( "CubeMap != 0" )] float CubeMapIntensity = 1;
	[Group( "Cube Map" ), Range( 0, 1 ), ShowIf( "CubeMap != 0" )] float CubeMapStrength = 1;
	[Group( "Cube Map" ), Options( "Replace | Multiply | Add" ), Range( 0, 2 ), ShowIf( "CubeMap != 0" )] int CubeMapBlendMode;
	[Group( "Cube Map" ), Range( 0, 20 ), ShowIf( "CubeMap != 0" )] float CubeMapEmission;
	[Group( "Cube Map" ), Range( 0, 1 ), ShowIf( "CubeMap != 0" )] float CubeMapSmoothness = 1;
	[Group( "Cube Map" ), Range( 0, 1 ), ShowIf( "CubeMap != 0" )] float CubeMapNormal = 1;
	[Group( "Cube Map" ), Range( 0, 1 ), ShowIf( "CubeMap != 0" )] float CubeMapLightMask;
	[Group( "Cube Map" ), ShowIf( "CubeMap != 0" )] float3 CubeMapRotation;        // degrees
	[Group( "Cube Map" ), ShowIf( "CubeMap != 0" )] float3 CubeMapRotationSpeed;
	[Group( "Cube Map" ), ShowIf( "CubeMap != 0" )] float CubeMapHueShift;
	[Group( "Cube Map" ), ShowIf( "CubeMap != 0" )] float CubeMapHueSpeed;

	[Group( "Rim Layer 1" ), Feature] bool UseEdge1;
	[Group( "Rim Layer 1" ), When( "UseEdge1" )] RimLayer Edge1;
	[Group( "Rim Layer 2" ), Feature] bool UseEdge2;
	[Group( "Rim Layer 2" ), When( "UseEdge2" )] RimLayer Edge2;

	[Group( "Environment Rim" ), Feature] bool EnvRim;
	[When( "EnvRim" ), Input( Inputs.EnvRimMask, "Environment Rim", 10, 10 ), InputSpace( Inputs.EnvRimMask, ColorSpace.Linear ), InputDefault( Inputs.EnvRimMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.EnvRimMask )] Texture2D EnvRimMask;
	[Group( "Environment Rim" ), Range( 0, 1 ), ShowIf( "EnvRim != 0" )] float EnvRimWidth = 0.45;
	[Group( "Environment Rim" ), Range( 0, 1 ), ShowIf( "EnvRim != 0" )] float EnvRimSharpness;
	[Group( "Environment Rim" ), Range( 0, 2 ), ShowIf( "EnvRim != 0" )] float EnvRimMinBrightness;
	[Group( "Environment Rim" ), Range( 0, 1 ), ShowIf( "EnvRim != 0" )] float EnvRimIntensity = 1;

	[Group( "Glitter" ), Feature] bool Glitter;
	[Srgb, When( "Glitter" ), Input( Inputs.GlitterMap, "Glitter", 10, 10 ), InputSpace( Inputs.GlitterMap, ColorSpace.Srgb ), InputDefault( Inputs.GlitterMap, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.GlitterMap )] Texture2D GlitterMap;
	[Srgb, When( "Glitter" ), Input( Inputs.GlitterShapeMap, "Glitter", 10, 20 ), InputSpace( Inputs.GlitterShapeMap, ColorSpace.Srgb ), InputDefault( Inputs.GlitterShapeMap, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.GlitterShapeMap )] Texture2D GlitterShapeMap;
	[When( "Glitter" ), Input( Inputs.GlitterMask, "Glitter", 10, 30 ), InputSpace( Inputs.GlitterMask, ColorSpace.Linear ), InputDefault( Inputs.GlitterMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.GlitterMask )] Texture2D GlitterMask;
	[Group( "Glitter" ), Options( "Angle | Linear | Light Reflections | Blink" ), Range( 0, 3 ), ShowIf( "Glitter != 0" )] int GlitterMode;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] bool GlitterSquare;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float3 GlitterColor = float3( 1, 1, 1 );   // linear: it may pass 1
	[Group( "Glitter" ), Range( 0, 1 ), ShowIf( "Glitter != 0" )] float GlitterAlpha = 1;
	[Group( "Glitter" ), Range( 0, 10 ), ShowIf( "Glitter != 0" )] int GlitterUv;
	[Group( "Glitter" ), Range( 1, 4 ), ShowIf( "Glitter != 0" )] int GlitterLayers = 1;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float2 GlitterFrequency = float2( 300, 300 );
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float2 GlitterPan;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float2 GlitterSize = float2( 0.3, 0.3 );   // the smallest and the largest
	[Group( "Glitter" ), Range( 0, 1 ), ShowIf( "Glitter != 0" )] float GlitterJitter = 1;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float GlitterBrightness = 3;
	[Group( "Glitter" ), Range( 0, 1 ), ShowIf( "Glitter != 0" )] float GlitterMinBrightness;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float GlitterSpeed = 10;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float GlitterAngle = 90;
	[Group( "Glitter" ), Range( 0, 1 ), ShowIf( "Glitter != 0" )] float GlitterBias = 0.8;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float GlitterContrast = 300;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float GlitterSensitivity = 0.25;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float GlitterPostContrast = 1;
	[Group( "Glitter" ), Range( 0, 1 ), ShowIf( "Glitter != 0" )] float GlitterBaseMix;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] bool GlitterRandomColors;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float4 GlitterColorRange = float4( 0.8, 1, 0.8, 1 );   // saturation, then brightness
	[Group( "Glitter" ), Range( 0, 1 ), ShowIf( "Glitter != 0" )] float GlitterColorVariation;
	[Group( "Glitter" ), Range( 0, 1 ), ShowIf( "Glitter != 0" )] float GlitterShadowMask;
	[Group( "Glitter" ), Range( 0, 1 ), ShowIf( "Glitter != 0" )] float GlitterLighting;
	[Group( "Glitter" ), Range( 0, 1 ), ShowIf( "Glitter != 0" )] float GlitterNormal;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] bool GlitterReplace;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float GlitterHueShift;
	[Group( "Glitter" ), ShowIf( "Glitter != 0" )] float GlitterHueSpeed;

	[Group( "Clear Coat" ), Feature] bool ClearCoat;
	[When( "ClearCoat" ), Input( Inputs.ClearCoatMap, "Clear Coat", 10, 10 ), InputSpace( Inputs.ClearCoatMap, ColorSpace.Linear ), InputDefault( Inputs.ClearCoatMap, 1.0, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGBA, Inputs.ClearCoatMap )] Texture2D ClearCoatMap;   // r coat, g smoothness, b reflection, a highlights
	[Group( "Clear Coat" ), Range( 0, 1 ), ShowIf( "ClearCoat != 0" )] float ClearCoatStrength = 1;
	[Group( "Clear Coat" ), Range( 0, 1 ), ShowIf( "ClearCoat != 0" )] float ClearCoatSmoothness = 1;
	[Group( "Clear Coat" ), Range( 0, 5 ), ShowIf( "ClearCoat != 0" )] float ClearCoatReflection = 1;
	[Group( "Clear Coat" ), Range( 0, 5 ), ShowIf( "ClearCoat != 0" )] float ClearCoatHighlight = 1;
	[Group( "Clear Coat" ), Range( 0, 1 ), ShowIf( "ClearCoat != 0" )] float ClearCoatNormal;

	[When( "Specular" ), Input( Inputs.SpecularMask, "Specular", 10, 20 ), InputSpace( Inputs.SpecularMask, ColorSpace.Linear ), InputDefault( Inputs.SpecularMask, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.SpecularMask )] Texture2D SpecularMask;   // r reflections, g highlights
	[Group( "Specular" ), Color, ShowIf( "Specular != 0" )] float3 SpecularTint = float3( 1, 1, 1 );
	[Group( "Specular" ), Color, ShowIf( "Specular != 0" )] float3 ReflectionTint = float3( 1, 1, 1 );

	[Group( "Emission Layer 0" ), Feature] bool UseGlow0;
	[Group( "Emission Layer 0" ), When( "UseGlow0" )] GlowLayer Glow0;
	[Group( "Emission Layer 1" ), Feature] bool UseGlow1;
	[Group( "Emission Layer 1" ), When( "UseGlow1" )] GlowLayer Glow1;
	[Group( "Emission Layer 2" ), Feature] bool UseGlow2;
	[Group( "Emission Layer 2" ), When( "UseGlow2" )] GlowLayer Glow2;
	[Group( "Emission Layer 3" ), Feature] bool UseGlow3;
	[Group( "Emission Layer 3" ), When( "UseGlow3" )] GlowLayer Glow3;

	static float Luminance( float3 c )
	{
		return dot( c, float3( 0.2126, 0.7152, 0.0722 ) );
	}

	static float3 RgbToHsv( float3 c )
	{
		float4 k = float4( 0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0 );
		float4 p = c.g < c.b ? float4( c.bg, k.wz ) : float4( c.gb, k.xy );
		float4 q = c.r < p.x ? float4( p.xyw, c.r ) : float4( c.r, p.yzx );
		float d = q.x - min( q.w, q.y );
		float e = 1.0e-10;
		return float3( abs( q.z + ( q.w - q.y ) / ( 6.0 * d + e ) ), d / ( q.x + e ), q.x );
	}

	static float3 HsvToRgb( float3 c )
	{
		float4 k = float4( 1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0 );
		float3 p = abs( frac( c.xxx + k.xyz ) * 6.0 - k.www );
		return c.z * lerp( k.xxx, saturate( p - k.xxx ), c.y );
	}

	// A hue rotation in OKLab, which keeps the lightness the eye sees (Poiyomi's default colour space). With select, the
	// shift is the hue itself rather than a turn from the colour's own.
	static float3 HueShiftOklab( float3 c, float shift, bool select )
	{
		float l = 0.4122214708 * c.r + 0.5363325363 * c.g + 0.0514459929 * c.b;
		float m = 0.2119034982 * c.r + 0.6806995451 * c.g + 0.1073969566 * c.b;
		float s = 0.0883024619 * c.r + 0.2817188376 * c.g + 0.6299787005 * c.b;
		float3 lms = float3( pow( max( l, 0.0 ), 1.0 / 3.0 ), pow( max( m, 0.0 ), 1.0 / 3.0 ), pow( max( s, 0.0 ), 1.0 / 3.0 ) );

		float okL = 0.2104542553 * lms.x + 0.7936177850 * lms.y - 0.0040720468 * lms.z;
		float okA = 1.9779984951 * lms.x - 2.4285922050 * lms.y + 0.4505937099 * lms.z;
		float okB = 0.0259040371 * lms.x + 0.7827717662 * lms.y - 0.8086757660 * lms.z;

		if ( select )
		{
			okA = length( float2( okA, okB ) );
			okB = 0.0;
		}

		float angle = shift * 6.28318530718;
		float sn = sin( angle );
		float cs = cos( angle );
		float a2 = okA * cs - okB * sn;
		float b2 = okA * sn + okB * cs;

		float l2 = okL + 0.3963377774 * a2 + 0.2158037573 * b2;
		float m2 = okL - 0.1055613458 * a2 - 0.0638541728 * b2;
		float s2 = okL - 0.0894841775 * a2 - 1.2914855480 * b2;
		l2 = l2 * l2 * l2;
		m2 = m2 * m2 * m2;
		s2 = s2 * s2 * s2;

		return max( float3(
			4.0767416621 * l2 - 3.3077115913 * m2 + 0.2309699292 * s2,
			-1.2684380046 * l2 + 2.6097574011 * m2 - 0.3413193965 * s2,
			-0.0041960863 * l2 - 0.7034186147 * m2 + 1.7076147010 * s2 ), 0.0 );
	}

	/// mode: 1 is HSV instead of OKLab, 2 picks the hue instead of turning it, and their sum.
	[noinline] static float3 Hue( float3 color, float shift, int mode )
	{
		bool select = mode >= 2;
		if ( shift == 0.0 && !select ) return color;
		if ( ( mode & 1 ) == 0 ) return HueShiftOklab( color, shift, select );

		float3 hsv = RgbToHsv( color );
		hsv.x = frac( select ? shift : hsv.x + shift );
		return HsvToRgb( hsv );
	}

	/// A colour that may pass 1, in linear light whichever way its material gives it.
	float3 AsLight( float3 color )
	{
		return GammaColors ? SrgbGammaToLinear( max( color, 0.0 ) ) : color;
	}

	static float3 Screen( float3 a, float3 b )
	{
		return 1.0 - ( 1.0 - a ) * ( 1.0 - b );
	}

	// Poiyomi's blend modes, with their numbers
	[noinline] static float3 BlendColor( float3 base, float3 blend, int mode )
	{
		if ( mode == 1 ) return min( base, blend );
		if ( mode == 2 ) return base * blend;
		if ( mode == 5 ) return max( base, blend );
		if ( mode == 6 ) return Screen( base, blend );
		if ( mode == 7 ) return max( base - blend, 0.0 );
		if ( mode == 8 ) return base + blend;
		if ( mode == 9 ) return lerp( 2.0 * base * blend, 1.0 - 2.0 * ( 1.0 - base ) * ( 1.0 - blend ), step( 0.5, base ) );
		if ( mode == 20 ) return base + base * blend;
		return blend;
	}

	// A rim's: add, replace, multiply, mixed, screen
	[noinline] static float3 BlendRim( float3 base, float3 blend, int mode, float amount )
	{
		if ( mode == 0 ) return base + blend * amount;
		if ( mode == 1 ) return lerp( base, blend, amount );
		if ( mode == 2 ) return lerp( base, base * blend, amount );
		if ( mode == 3 ) return lerp( base, base + base * blend, amount );
		return lerp( base, Screen( base, blend ), amount );
	}

	/// Poiyomi's and lilToon's edge: 0 under the border, 1 over it, blurred around it and never sharper than a pixel.
	static float Edge( float value, float border, float blur, float widen, float pixel )
	{
		float low = saturate( border - blur * 0.5 - widen );
		float high = saturate( border + blur * 0.5 );
		return saturate( ( value - low ) / max( saturate( high - low + pixel ), 0.0001 ) );
	}

	static float2 Turn( float2 p, float angle )
	{
		float s = sin( angle );
		float c = cos( angle );
		return float2( p.x * c - p.y * s, p.x * s + p.y * c );
	}

	// A normal map's normal, its depth taken from its slopes as Unity does
	static float3 Unpack( float3 texel, float scale )
	{
		float2 slopes = ( 2.0 * texel.xy - 1.0 ) * scale;
		return float3( slopes, sqrt( 1.0 - saturate( dot( slopes, slopes ) ) ) );
	}

	// "Hash without Sine", Dave Hoskins (MIT), as Poiyomi scatters its glitter
	static float Random( float2 p )
	{
		float3 q = frac( p.xyx * 0.1031 );
		q += dot( q, q.yzx + 33.33 );
		return frac( ( q.x + q.y ) * q.z );
	}

	static float2 Random2( float2 p )
	{
		float3 q = frac( p.xyx * 0.1031 );
		q += dot( q, q.yzx + 33.33 );
		return frac( ( q.xx + q.yz ) * q.zy );
	}

	static float3 Random3( float2 p )
	{
		float3 q = frac( p.xyx * 0.1031 );
		q += dot( q, q.yzx + 33.33 );
		return frac( ( q.xxy + q.yzz ) * q.zyx );
	}

	// An s&box direction along Unity's axes: x right, y up, z forward
	static float3 ToUnity( float3 d )
	{
		return float3( -d.y, d.z, d.x );
	}

	// Where a direction lies in the square image of a cube map
	static float2 Octahedron( float3 d )
	{
		d /= abs( d.x ) + abs( d.y ) + abs( d.z );
		float2 p = d.y >= 0.0 ? d.xz : ( 1.0 - abs( d.zx ) ) * float2( d.x >= 0.0 ? 1.0 : -1.0, d.z >= 0.0 ? 1.0 : -1.0 );
		// Not to the very border, past which there is nothing to blend with
		return p * 0.498 + 0.5;
	}

	// Poiyomi's "top pinch" matcap coordinates: the normal against the view's right and up, which holds when the camera
	// looks up or down. The image's top row is v 0 here.
	static float2 MatcapUv( ToonPixel i, float3 normal, float border )
	{
		float3 worldUp = float3( 0, 0, 1 );
		float3 viewUp = normalize( worldUp - i.View * dot( i.View, worldUp ) );
		float3 viewRight = normalize( cross( viewUp, i.View ) );
		return float2( dot( viewRight, normal ), -dot( viewUp, normal ) ) * border + 0.5;
	}

	/// Texture coordinates as Unity counts them, v from the bottom. 0 and 1 are the mesh's own.
	[noinline] static float2 PickUv( ToonPixel i, int set )
	{
		if ( set == 1 ) return float2( i.Uv2.x, 1.0 - i.Uv2.y );
		if ( set == 4 )
		{
			// The direction the pixel is seen in, around and up
			float3 d = ToUnity( -i.View );
			return float2( atan2( d.x, d.z ) / 6.28318530718 + 0.5, acos( clamp( -d.y, -1.0, 1.0 ) ) / 3.14159265 );
		}
		if ( set == 5 ) return ToUnity( i.Position ).xz / 39.37;
		if ( set == 6 )
		{
			float2 d = float2( i.Uv.x, 1.0 - i.Uv.y ) - 0.5;
			return float2( length( d ) * 2.0, atan2( d.x, d.y ) / 6.28318530718 );
		}
		if ( set == 9 )
		{
			float2 m = MatcapUv( i, i.Normal, 0.5 );
			return float2( m.x, 1.0 - m.y );
		}
		if ( set == 10 ) return float2( i.ScreenUv.x, 1.0 - i.ScreenUv.y );
		return float2( i.Uv.x, 1.0 - i.Uv.y );
	}

	/// Coordinates to sample at, v from the top.
	static float2 MapUv( ToonPixel i, int set, float4 st, float2 pan )
	{
		float2 uv = PickUv( i, set ) * st.xy + st.zw + i.Time * pan;
		return float2( uv.x, 1.0 - uv.y );
	}

	/// Where a pixel falls in a decal or a flipbook, 0 to 1 from its bottom left corner. False outside of it.
	[noinline] static bool Place( ToonPixel i, float2 uv, float2 position, float2 scale, float4 side, float degrees, int symmetry, int mirror, bool tiled, out float2 placed )
	{
		float4 offset = float4( -side.x, side.y, -side.z, side.w );
		float2 center = position + float2( offset.x + offset.y, offset.z + offset.w ) * 0.5;

		if ( symmetry == 1 ) uv.x = abs( uv.x - 0.5 ) + 0.5;
		if ( symmetry == 2 && uv.x < 0.5 ) uv.x += 0.5;

		// A part whose texture coordinates are mirrored: the other half of a symmetrical mesh
		bool right = dot( cross( i.Normal, i.TangentU ), i.TangentV ) > 0.0;
		if ( ( mirror == 1 || mirror == 4 ) && right ) uv.x = 1.0 - uv.x;

		uv = center + Turn( uv - center, radians( degrees ) );
		float2 low = position - scale * 0.5 + offset.xz;
		float2 high = position + scale * 0.5 + offset.yw;
		float2 size = high - low;
		size = float2( abs( size.x ) < 1.0e-5 ? 1.0e-5 : size.x, abs( size.y ) < 1.0e-5 ? 1.0e-5 : size.y );
		placed = ( uv - low ) / size;

		if ( mirror == 2 && right ) return false;
		if ( ( mirror == 3 || mirror == 4 ) && !right ) return false;
		return tiled || ( placed.x >= 0.0 && placed.y >= 0.0 && placed.x <= 1.0 && placed.y <= 1.0 );
	}

	static float DiscardedTile( float2 uv, float4 row0, float4 row1, float4 row2, float4 row3 )
	{
		int2 tile = int2( floor( uv ) );
		if ( tile.x < 0 || tile.x > 3 || tile.y < 0 || tile.y > 3 ) return 0.0;
		float4 row = tile.y == 0 ? row0 : tile.y == 1 ? row1 : tile.y == 2 ? row2 : row3;
		return row[tile.x];
	}

	// Morphs a script can give: the avatar's file has them as a texture, and the script says which ones are on
	[Group( "Morphs" )] int MorphCount;
	[Group( "Morphs" )] float4 MorphSlots0;
	[Group( "Morphs" )] float4 MorphSlots1;
	[Group( "Morphs" )] float4 MorphSlots2;
	[Group( "Morphs" )] float4 MorphSlots3;
	[Group( "Morphs" )] float4 MorphWeights0;
	[Group( "Morphs" )] float4 MorphWeights1;
	[Group( "Morphs" )] float4 MorphWeights2;
	[Group( "Morphs" )] float4 MorphWeights3;
	[Input( Inputs.MorphAtlas, "Morphs", 10, 10 ), InputSpace( Inputs.MorphAtlas, ColorSpace.Linear ), InputDefault( Inputs.MorphAtlas, 0.0, 0.0, 0.0, 0.0 ), Pack( TextureFormat.RGBA16161616F ), Channel( Mask.RGBA, Inputs.MorphAtlas )] Texture2D MorphAtlas;

	float4 MorphTexel( int at ) { return MorphAtlas.Load( int3( at & 2047, at >> 11, 0 ) ); }

	float3 MorphMove( float2 place )
	{
		float4 slots[4] = { MorphSlots0, MorphSlots1, MorphSlots2, MorphSlots3 };
		float4 weights[4] = { MorphWeights0, MorphWeights1, MorphWeights2, MorphWeights3 };
		int row = int( place.x + 0.5 );
		int part = int( place.y + 0.5 );
		float3 move = 0.0;
		for ( int i = 0; i < 16; i++ )
		{
			float weight = weights[i >> 2][i & 3];
			if ( weight == 0.0 ) continue;

			// Where this morph's vertices of this part are: the numbers are in two halves
			int entry = ( part * MorphCount + int( slots[i >> 2][i & 3] + 0.5 ) ) * 2;
			float4 where = MorphTexel( entry );
			float2 count = MorphTexel( entry + 1 ).xy;
			int from = row - int( where.z * 2048.0 + where.w + 0.5 );
			if ( from < 0 || from >= int( count.x * 2048.0 + count.y + 0.5 ) ) continue;

			move += MorphTexel( int( where.x * 2048.0 + where.y + 0.5 ) + from ).xyz * weight;
		}
		return move;
	}

	public void Vertex( inout WorldVertexInput v, inout Varyings values )
	{
		if ( MorphCount > 0 && values.Morph.x > 0.5 )
		{
			float3 move = MorphMove( values.Morph );
			float3 normal = normalize( v.Normal );
			float3 tangent = normalize( v.TangentU );
			v.Position += tangent * move.x + cross( normal, tangent ) * move.y + normal * move.z;
		}

		values.BindPosition = v.ObjectPosition;
		if ( InsideOut ) v.Normal = -v.Normal;
		// A mesh without vertex colours has none of any channel: white
		if ( all( values.Color == 0.0 ) ) values.Color = float4( 1, 1, 1, 1 );

		if ( DiscardTiles && DiscardUv == 0 && DiscardedTile( float2( v.Uv.x, 1.0 - v.Uv.y ), DiscardRow0, DiscardRow1, DiscardRow2, DiscardRow3 ) > 0.5 )
		{
			// Not a number: the triangles that use the vertex are thrown away, even at the edge of the hidden part
			v.Position = asfloat( uint3( 0x7FC00000, 0x7FC00000, 0x7FC00000 ) );
			return;
		}

		if ( OutlinePass )
		{
			float width = OutlineWidth * OutlineMask.SampleLevel( g_VrcToonClamp, v.Uv, 0 ).r;
			if ( OutlineVertexColor >= 1 ) width *= values.Color[min( OutlineVertexColor, 4 ) - 1];
			float distance = length( v.Position - v.Camera );
			width *= lerp( 1.0, clamp( distance, 0.0, OutlineMaxDistance ) / 39.37, OutlineFixWidth );
			// No outline: all of it in one point. One masked off in places stays with the surface there
			if ( !Outline ) v.Position = v.ObjectOrigin;
			else v.Position += normalize( v.Normal ) * ( InsideOut ? -width : width );
		}
	}

	[noinline] static void ApplyPaint( ToonPixel i, MaskedColor paint, float mask, inout ToonBase b )
	{
		float amount = mask * paint.Alpha;
		if ( amount <= 0.0 ) return;

		float4 texel = i.Sample( paint.Map, MapUv( i, paint.Uv, paint.St, paint.Pan ) );
		float3 color = texel.rgb * SrgbGammaToLinear( paint.Color );
		amount *= texel.a;
		b.Color = lerp( b.Color, BlendColor( b.Color, color, paint.BlendMode ), amount );
		b.Emission += color * paint.Emission * amount;
	}

	[noinline] static void ApplyDecal( ToonPixel i, DecalLayer d, inout ToonBase b )
	{
		if ( ( d.Face == 1 && !i.FrontFace ) || ( d.Face == 2 && i.FrontFace ) ) return;

		float2 placed;
		bool inside = Place( i, PickUv( i, d.Uv ), d.Position, d.Scale, d.SideOffset, d.Rotation + i.Time * d.RotationSpeed, d.Symmetry, d.Mirror, d.Tiled, placed );
		float2 uv = placed * d.St.xy + d.St.zw + i.Time * d.Pan;
		// Sampled whether or not the pixel is in it, as the neighbour's coordinates pick the mip
		float4 texel = i.Sample( d.Map, float2( uv.x, 1.0 - uv.y ) );
		float mask = i.Sample( d.Mask, b.MaskUv ).r;
		if ( !inside ) texel.a = 0.0;

		float3 color = Hue( texel.rgb * SrgbGammaToLinear( d.Color ), d.HueShift + i.Time * d.HueSpeed, d.HueMode );
		float alpha = texel.a * d.Alpha * mask;

		if ( d.OverrideAlpha == 1 ) b.Alpha = lerp( b.Alpha, alpha, d.BlendAlpha );
		else if ( d.OverrideAlpha == 2 ) b.Alpha *= lerp( 1.0, alpha, d.BlendAlpha );
		else if ( d.OverrideAlpha == 3 ) b.Alpha = saturate( b.Alpha + alpha * d.BlendAlpha );
		else if ( d.OverrideAlpha == 4 ) b.Alpha = saturate( b.Alpha - alpha * d.BlendAlpha );
		else if ( d.OverrideAlpha == 5 ) b.Alpha = min( b.Alpha, alpha );
		else if ( d.OverrideAlpha == 6 ) b.Alpha = max( b.Alpha, alpha );

		// A decal that takes the alpha over colours all of what is left (lilToon's layers do)
		float amount = saturate( alpha * d.BlendAlpha );
		b.Emission *= 1.0 - amount;
		b.Color = lerp( b.Color, BlendColor( b.Color, color, d.BlendMode ), amount );
		b.Emission += color * alpha * d.Emission;
	}

	[noinline] void ApplyDissolve( ToonPixel i, inout ToonBase b )
	{
		float amount = saturate( DissolveAmount ) * i.Sample( DissolveMask, b.MaskUv ).r;
		float noise = i.Sample( DissolveNoise, MapUv( i, 0, DissolveNoiseSt, DissolveNoisePan ) ).r;
		float detail = i.Sample( DissolveDetail, MapUv( i, 0, DissolveDetailSt, DissolveDetailPan ) ).r;

		if ( DissolveType >= 3 )
		{
			// lilToon's: a mask, or a line or a distance on the texture coordinates or in the avatar, cut at a value
			float2 at = float2( i.Uv.x, 1.0 - i.Uv.y );
			float along = noise;
			if ( DissolveType == 4 ) along = dot( at, normalize( DissolveStart.xy + 1.0e-6 ) );
			else if ( DissolveType == 5 ) along = distance( at, DissolveStart.xy );
			else if ( DissolveType == 6 ) along = dot( i.BindPosition, normalize( DissolveStart + 1.0e-6 ) ) / 39.37;
			else if ( DissolveType == 7 ) along = distance( i.BindPosition, DissolveStart ) / 39.37;
			along += ( detail - 0.5 ) * DissolveDetailStrength;
			if ( along <= DissolveAmount ) b.Alpha = 0.0;
			b.Emission += SrgbGammaToLinear( DissolveEdgeColor ) * DissolveEdgeEmission * ( 1.0 - saturate( abs( along - DissolveAmount ) / max( DissolveEdgeWidth, 1.0e-5 ) ) );
			return;
		}

		float gradient = noise;
		if ( DissolveType == 1 )
		{
			float3 line = DissolveEnd - DissolveStart;
			gradient = dot( i.BindPosition - DissolveStart, line ) / max( dot( line, line ), 1.0e-5 );
		}
		else if ( DissolveType == 2 )
		{
			gradient = distance( i.BindPosition, DissolveStart ) / max( DissolveRadius, 1.0e-3 );
		}
		gradient = saturate( gradient );
		float pixel = fwidth( gradient );
		if ( amount <= 0.0 ) return;

		float soft = DissolveSoftness * 0.5 + pixel + 1.0e-4;
		float padding = max( 2.0 * soft + DissolveEdgeWidth + 0.5 * DissolveDetailStrength, 0.01 );
		float fromEdge = gradient - lerp( -padding, 1.0 + padding, amount ) - ( detail - 0.5 ) * DissolveDetailStrength;
		float gone = 1.0 - saturate( ( fromEdge + soft ) / ( 2.0 * soft ) );

		float4 under = i.Sample( DissolveMap, b.Uv ) * float4( SrgbGammaToLinear( DissolveColor ), DissolveAlpha );
		b.Alpha = lerp( b.Alpha, under.a, gone * 0.999999 );
		b.Color = lerp( b.Color, under.rgb, gone );
		b.Emission += under.rgb * DissolveEmission * gone;

		float edge = ( 1.0 - gone ) * saturate( ( soft + DissolveEdgeWidth - fromEdge ) / max( pixel, 1.0e-4 ) );
		if ( DissolveEdgeWidth <= 0.0 ) edge = 0.0;
		float3 edgeColor = SrgbGammaToLinear( DissolveEdgeColor );
		b.Color = lerp( b.Color, edgeColor, edge );
		b.Emission += edgeColor * edge * DissolveEdgeEmission;
	}

	[noinline] float4 FlipbookCell( ToonPixel i, float2 uv, float frame, float2 dx, float2 dy )
	{
		float2 cell = float2( fmod( frame, FlipbookGrid.x ), floor( frame / FlipbookGrid.x ) );
		// Half a texel from the cell's border, so a frame doesn't show its neighbour
		float2 inside = clamp( frac( uv ), 0.004, 0.996 );
		return i.SampleGrad( FlipbookMap, ( cell + float2( inside.x, 1.0 - inside.y ) ) / FlipbookGrid, dx / FlipbookGrid, dy / FlipbookGrid );
	}

	[noinline] void ApplyFlipbook( ToonPixel i, inout ToonBase b )
	{
		float2 placed;
		bool inside = Place( i, PickUv( i, FlipbookUv ), FlipbookPosition, FlipbookScale, FlipbookSideOffset, FlipbookRotation + i.Time * FlipbookRotationSpeed, 0, 0, FlipbookTiled, placed );
		float2 dx = ddx( placed );
		float2 dy = ddy( placed );

		float count = max( FlipbookFrames, 1.0 );
		float position = FlipbookManual ? fmod( max( FlipbookFrame, 0.0 ), count ) : fmod( i.Time * FlipbookFps + FlipbookOffset, count );
		float4 texel = FlipbookCell( i, placed, floor( position ) + FlipbookFirst, dx, dy );
		if ( FlipbookCrossfade )
		{
			float4 next = FlipbookCell( i, placed, fmod( floor( position ) + 1.0, count ) + FlipbookFirst, dx, dy );
			texel = lerp( texel, next, smoothstep( FlipbookCrossfadeRange.x, FlipbookCrossfadeRange.y, frac( position ) ) );
		}

		if ( FlipbookLightIsAlpha ) texel.a = max( texel.r, max( texel.g, texel.b ) );
		if ( !inside ) texel.a = 0.0;
		float3 tint = SrgbGammaToLinear( FlipbookColor );
		texel.rgb = FlipbookColorReplaces ? tint : texel.rgb * tint;

		float mask = i.Sample( FlipbookMask, b.MaskUv ).r;
		float alpha = saturate( texel.a * FlipbookAlpha * FlipbookStrength );
		b.FlipColor = Hue( texel.rgb, FlipbookHueShift + i.Time * FlipbookHueSpeed, 0 );
		b.FlipAlpha = alpha * mask;
		if ( FlipbookOverrideAlpha == 1 ) b.Alpha = lerp( b.Alpha, alpha, mask );
		else if ( FlipbookOverrideAlpha == 2 ) b.Alpha = b.FlipAlpha;
	}

	// The base surface: colour, opacity and normal. Every pass needs it, the depth passes for the alpha test.
	[noinline] ToonBase Base( ToonPixel i, inout SurfaceOutput o )
	{
		ToonBase b = {};
		float2 uv = i.Uv * TexCoordScale + TexCoordOffset;
		if ( ColorUv != 0 )
		{
			float2 picked = PickUv( i, ColorUv );
			uv = float2( picked.x, 1.0 - picked.y ) * TexCoordScale + TexCoordOffset;
		}
		uv += float2( ColorPan.x, -ColorPan.y ) * i.Time;
		b.Uv = uv;
		b.MaskUv = MasksFollowColor ? uv : i.Uv;

		float4 texel = i.Sample( ColorMap, uv );
		float3 color = texel.rgb * SrgbGammaToLinear( Tint ) * i.VertexTint.rgb;
		float alpha = ForceOpaque ? 1.0 : texel.a;

		if ( ColorAdjust )
		{
			float3 mask = i.Sample( ColorAdjustMask, b.MaskUv ).rgb;
			float3 hued = Hue( color, HueShift + i.Time * HueSpeed, ( HueShiftHsv ? 1 : 0 ) + ( HueSelect ? 2 : 0 ) );
			color = lerp( color, hued, mask.r );
			color = pow( abs( color ), Gamma );
			color = lerp( color, dot( color, float3( 0.3, 0.59, 0.11 ) ).xxx, -Saturation * mask.b );
			color = max( color + color * Brightness * mask.g, 0.0 );
		}

		if ( NormalMap )
		{
			float3 t = Unpack( i.Sample( Bump, BumpOwnCoords ? MapUv( i, BumpUv, BumpSt, BumpPan ) : uv ).rgb, BumpScale );
			if ( Detail && DetailNormalScale != 0.0 )
			{
				float3 d = Unpack( i.Sample( DetailNormal, MapUv( i, DetailNormalUv, DetailNormalSt, DetailNormalPan ) ).rgb,
					DetailNormalScale * i.Sample( DetailMask, b.MaskUv ).g );
				t = float3( t.xy + d.xy, t.z * d.z );
			}
			t.y = -t.y;
			o.Normal = normalize( t.x * normalize( i.TangentU ) + t.y * normalize( i.TangentV ) + max( t.z, 0.001 ) * i.Normal );
		}

		if ( Detail )
		{
			// Unity doubles a detail image so that middle grey changes nothing: 4.59 in linear light
			float3 d = i.Sample( DetailMap, MapUv( i, DetailUv, DetailSt, DetailPan ) ).rgb * SrgbGammaToLinear( DetailTint ) * DetailBrightness * 4.59479380;
			color *= lerp( float3( 1, 1, 1 ), d, i.Sample( DetailMask, b.MaskUv ).r * DetailIntensity );
		}

		b.Color = color;
		b.Alpha = alpha * OpacityScale * i.VertexTint.a;

		if ( VertexColors )
		{
			float3 painted = i.VertexColor.rgb;
			if ( VertexColorLinear ) painted = SrgbGammaToLinear( painted );
			b.Color *= lerp( float3( 1, 1, 1 ), painted, VertexColorStrength );
			b.Alpha *= lerp( 1.0, i.VertexColor.a, VertexAlpha );
		}

		if ( BackFace )
		{
			float4 back = i.Sample( BackFaceMap, MapUv( i, BackFaceUv, BackFaceSt, BackFacePan ) ) * float4( SrgbGammaToLinear( BackFaceColor ), BackFaceAlpha );
			float amount = i.Sample( BackFaceMask, b.MaskUv ).r * ( BackFaceReplaceAlpha ? 1.0 : back.a );
			if ( !i.FrontFace )
			{
				b.Color = lerp( b.Color, back.rgb, amount );
				if ( BackFaceReplaceAlpha ) b.Alpha = back.a;
				b.Emission += back.rgb * BackFaceEmission * amount;
			}
		}

		if ( ColorMask )
		{
			float4 mask = ColorMaskFromVertex ? i.VertexColor : i.Sample( ColorMaskMap, b.MaskUv );
			[loop] for ( int n = 0; n < 4; n++ )
			{
				MaskedColor paint = PaintR;
				if ( n == 1 ) paint = PaintG;
				else if ( n == 2 ) paint = PaintB;
				else if ( n == 3 ) paint = PaintA;
				ApplyPaint( i, paint, n == 0 ? mask.r : n == 1 ? mask.g : n == 2 ? mask.b : mask.a, b );
			}
		}

		if ( Dissolve ) ApplyDissolve( i, b );

		// Layers of a kind go through one loop: the shader holds their maths once, and not once for each
		if ( UseDecal0 || UseDecal1 || UseDecal2 || UseDecal3 )
		{
			[loop] for ( int n = 0; n < 4; n++ )
			{
				if ( !( n == 0 ? UseDecal0 : n == 1 ? UseDecal1 : n == 2 ? UseDecal2 : UseDecal3 ) ) continue;
				DecalLayer layer = Decal0;
				if ( n == 1 ) layer = Decal1;
				else if ( n == 2 ) layer = Decal2;
				else if ( n == 3 ) layer = Decal3;
				ApplyDecal( i, layer, b );
			}
		}

		if ( Flipbook ) ApplyFlipbook( i, b );

		if ( OutlinePass )
		{
			float4 edge = i.Sample( OutlineMap, b.MaskUv );
			edge.rgb = Hue( edge.rgb, OutlineHueShift + i.Time * OutlineHueSpeed, 0 );
			b.Color = lerp( edge.rgb, edge.rgb * b.Color, OutlineBaseMix ) * SrgbGammaToLinear( OutlineColor );
			b.Alpha *= edge.a * OutlineAlpha;
			b.Emission = b.Color * OutlineEmission;
		}

		if ( DiscardTiles && DiscardUv == 1 && DiscardedTile( PickUv( i, 1 ), DiscardRow0, DiscardRow1, DiscardRow2, DiscardRow3 ) > 0.5 ) b.Alpha = 0.0;

		if ( Dither )
		{
			// Interleaved gradient noise (Jorge Jimenez): even over any few pixels, and steady from frame to frame
			float noise = frac( 52.9829189 * frac( dot( i.ScreenPosition.xy, float2( 0.06711056, 0.00583715 ) ) ) );
			b.Alpha = b.Alpha > noise * 0.998 + 0.001 ? 1.0 : 0.0;
		}

		b.Normal = o.Normal;
		o.Albedo = b.Color;
		o.Opacity = b.Alpha;
		o.AlphaTestReference = AlphaCutoff;
		o.Metalness = 0;
		o.Roughness = 1;
		return b;
	}

	/// The depth prepass and the shadows, for an alpha-tested material: only its opacity, from the mesh's first texture
	/// coordinates. These passes run for every layer of the avatar under the one in front and for every shadow view, with
	/// the alpha test in the way of the early depth test. Read this way the engine draws them on its own fast path; reading
	/// anything more of the mesh (its other coordinates, normals, vertex colours, as Base does) puts every draw of the
	/// shader on its slow one, ten times the cost of the lit pass. The opacity must match Base's to the pixel: the lit pass
	/// tests equal to this depth. What this can't match keeps its draw out of the prepass (SkipPrepass).
	public void Evaluate( SurfaceInput<ToonVaryings> i, inout SurfaceOutput o )
	{
		float2 uv = i.Uv * TexCoordScale + TexCoordOffset + float2( ColorPan.x, -ColorPan.y ) * i.Time;
		float alpha = ForceOpaque ? 1.0 : ColorMap.Sample( g_MaterialFiltering, uv ).a;
		alpha *= OpacityScale * i.VertexTint.a;

		// The back face's own opacity, from coordinates Base finds on the first set too
		if ( BackFace && BackFaceReplaceAlpha && !i.FrontFace )
		{
			float2 back = float2( i.Uv.x, 1.0 - i.Uv.y ) * BackFaceSt.xy + BackFaceSt.zw + i.Time * BackFacePan;
			alpha = BackFaceMap.Sample( g_MaterialFiltering, float2( back.x, 1.0 - back.y ) ).a * BackFaceAlpha;
		}

		if ( OutlinePass ) alpha *= OutlineMap.Sample( g_MaterialFiltering, MasksFollowColor ? uv : i.Uv ).a * OutlineAlpha;

		if ( Dither )
		{
			float noise = frac( 52.9829189 * frac( dot( i.ScreenPosition.xy, float2( 0.06711056, 0.00583715 ) ) ) );
			alpha = alpha > noise * 0.998 + 0.001 ? 1.0 : 0.0;
		}

		o.Opacity = alpha;
		o.AlphaTestReference = AlphaCutoff;
	}

	[noinline] static void ApplyMatcap( ToonPixel i, MatcapLayer m, ToonBase b, ToonLight light, inout float3 color, inout float3 added, inout float3 emission )
	{
		float3 normal = normalize( lerp( i.Normal, b.Normal, m.NormalStrength ) );
		float2 uv;
		if ( m.UvMode == 2 )
		{
			// The reflection rather than the normal, for a material seen from both sides
			uv = MatcapUv( i, reflect( -i.View, normal ), m.Border );
		}
		else if ( m.UvMode == 3 )
		{
			// A gradient from the middle to the silhouette
			float away = 1.0 - abs( dot( normal, i.View ) );
			uv = float2( away, 1.0 - away );
		}
		else if ( m.UvMode == 4 )
		{
			// What lies between the light and the eye
			float3 middle = normalize( light.Direction + i.View + 1.0e-5 );
			float3 aside = -normalize( cross( normal, float3( 0, 0, 1 ) ) + 1.0e-5 );
			uv = float2( dot( middle, aside ), dot( middle, normalize( cross( normal, aside ) ) ) ) * m.Border + 0.5;
		}
		else
		{
			uv = MatcapUv( i, normal, m.Border );
		}

		// To Unity's coordinates and back, for what turns and moves them
		float2 u = Turn( float2( uv.x - 0.5, 0.5 - uv.y ), -m.Rotation * 3.14159265 ) + 0.5 + i.Time * m.Pan;
		u = u * m.St.xy + m.St.zw;
		float4 cap = i.SampleLevel( m.Map, float2( u.x, 1.0 - u.y ), ( 1.0 - m.Smoothness ) * 8.0 );
		if ( m.Smoothness >= 1.0 ) cap = i.Sample( m.Map, float2( u.x, 1.0 - u.y ) );

		float3 capColor = cap.rgb * SrgbGammaToLinear( m.Color ) * m.Intensity;
		capColor *= lerp( float3( 1, 1, 1 ), light.Color, m.Lighting );
		capColor *= lerp( float3( 1, 1, 1 ), b.Color, m.BaseColorMix );
		capColor = Hue( capColor, m.HueShift + i.Time * m.HueSpeed, m.HueMode );
		float mask = i.Sample( m.Mask, b.MaskUv ).r * cap.a * m.Alpha;
		mask *= lerp( 1.0, light.RampedAmount, m.LightMask );

		color = lerp( color, capColor, m.Replace * mask * 0.999999 );
		color *= lerp( float3( 1, 1, 1 ), capColor, m.Multiply * mask );
		color += capColor * m.Add * mask;
		color = lerp( color, Screen( color, capColor ), m.Screen * mask );
		added += capColor * m.AddToLight * mask;
		color = lerp( color, color + color * capColor, m.Mixed * mask );
		emission += capColor * m.Emission * mask;
	}

	[noinline] static void ApplyRim( ToonPixel i, RimLayer r, ToonBase b, ToonLight light, inout float3 color, inout float3 emission )
	{
		float3 normal = normalize( lerp( i.Normal, b.Normal, r.NormalStrength ) );
		float facing = abs( dot( i.View, normal ) );
		float4 texel = i.Sample( r.Map, MapUv( i, 0, float4( 1, 1, 0, 0 ), float2( 0, 0 ) ) );
		float3 rimColor = texel.rgb * SrgbGammaToLinear( r.Color );
		rimColor *= lerp( float3( 1, 1, 1 ), b.Color, r.BaseColorMix ) * r.Brightness;
		rimColor *= lerp( float3( 1, 1, 1 ), light.Color, r.Lighting );
		rimColor = Hue( rimColor, r.HueShift + i.Time * r.HueSpeed, r.HueMode );
		float mask = saturate( i.Sample( r.Mask, b.MaskUv ).r + r.Bias ) * texel.a;

		if ( r.Style == 2 )
		{
			float rim = pow( saturate( 1.0 - facing ), r.Power );
			float towards = light.ToLight * 0.5 + 0.5;
			float lit = saturate( ( towards + r.DirRange ) / max( 1.0 + r.DirRange, 0.001 ) );
			float unlit = saturate( ( 1.0 - towards + r.IndirRange ) / max( 1.0 + r.IndirRange, 0.001 ) );
			float front = lerp( rim, rim * lit, r.DirStrength );
			float back = rim * unlit * r.DirStrength;
			front = Edge( front, r.Width, r.Blur, 0.0, fwidth( front ) );
			back = Edge( back, r.IndirBorder, r.IndirBlur, 0.0, fwidth( back ) );
			float shade = lerp( 1.0, light.RampedAmount, r.ShadowMask ) * mask;
			color = BlendRim( color, rimColor, r.BlendMode, front * shade * r.Alpha * r.BlendStrength );
			if ( r.DirStrength > 0.0 )
			{
				float3 backColor = SrgbGammaToLinear( r.IndirColor.rgb ) * texel.rgb * lerp( float3( 1, 1, 1 ), light.Color, r.Lighting );
				color = BlendRim( color, backColor, r.BlendMode, back * shade * r.IndirColor.a * r.BlendStrength );
			}
			return;
		}

		float rim;
		if ( r.Style == 1 )
		{
			// UnityChan Toon Shader's
			float area = pow( saturate( 1.0 - facing ), exp2( lerp( 3.0, 0.0, r.Width ) ) );
			rim = r.HardEdge ? step( r.Blur, area ) : saturate( ( area - r.Blur ) / max( 1.0 - r.Blur, 0.001 ) );
			float towards = light.ToLight * 0.5 + 0.5;
			if ( r.DirStrength > 0.0 ) rim = saturate( rim - ( 1.0 - towards + r.DirRange ) );
			if ( r.IndirColor.a > 0.0 )
			{
				// A second one on the side away from the light
				float far = pow( saturate( 1.0 - facing ), exp2( lerp( 3.0, 0.0, r.IndirBorder ) ) );
				far = r.IndirBlur > 0.5 ? step( r.Blur, far ) : ( far - r.Blur ) / max( 1.0 - r.Blur, 0.001 );
				color += SrgbGammaToLinear( r.IndirColor.rgb ) * lerp( float3( 1, 1, 1 ), light.Color, r.IndirRange ) * saturate( far - ( towards + r.DirRange ) ) * mask;
			}
		}
		else
		{
			if ( r.Linear ) facing = 1.0 - acos( saturate( facing ) ) * 0.63662;
			if ( r.Invert ) facing = 1.0 - facing;
			facing = pow( saturate( facing ), r.Power );
			float width = lerp( -0.05, 1.0, r.Width );
			if ( r.ShadowWidth > 0.0 ) width = lerp( width, lerp( -0.05, 1.0, r.ShadowWidth ) * width, 1.0 - light.RampedAmount );
			float low = saturate( width - r.Blur );
			rim = width <= 0.0 ? 0.0 : 1.0 - saturate( ( facing - low ) / max( width - low, 0.0001 ) );
		}

		rim *= r.Alpha * mask;
		rim = lerp( rim, rim * light.RampedAmount, r.ShadowMask );
		color = BlendRim( color, rimColor, r.BlendMode, rim * r.BlendStrength );
		emission += rimColor * rim * r.Emission;
	}

	[noinline] static void ApplyGlow( ToonPixel i, GlowLayer g, bool gammaColor, ToonBase b, ToonLight light, inout float3 color, inout float3 emission )
	{
		float2 uv = MapUv( i, g.Uv, g.St, g.Pan );
		if ( g.CenterOut ) uv = ( 0.5 + light.ToView * 0.5 ) * g.St.xy + i.Time * g.CenterOutSpeed;
		float4 texel = i.Sample( g.Map, uv );
		float3 glow = Hue( texel.rgb * lerp( float3( 1, 1, 1 ), b.Color, g.BaseColorMix ) * ( gammaColor ? SrgbGammaToLinear( max( g.Color, 0.0 ) ) : g.Color ), g.HueShift + i.Time * g.HueSpeed, g.HueMode );
		float strength = g.Strength * texel.a * i.Sample( g.Mask, b.MaskUv ).r;

		if ( g.Scroll )
		{
			float phase = saturate( frac( ( dot( i.BindPosition, g.ScrollDirection ) - ( i.Time + g.ScrollOffset ) * g.ScrollVelocity ) / max( g.ScrollInterval, 1.0e-3 ) ) );
			strength *= ( pow( phase, max( g.ScrollWidth, 0.0 ) ) + pow( 1.0 - phase, max( g.ScrollWidth, 0.0 ) * 4.0 ) ) * 0.5;
		}
		if ( g.Blink )
		{
			float wave = sin( ( i.Time + g.BlinkOffset ) * g.BlinkVelocity ) * 0.5 + 0.5;
			strength *= lerp( g.BlinkMin, g.BlinkMax, g.BlinkHard ? round( wave ) : wave );
		}
		if ( g.Dark )
		{
			float bright = saturate( ( Luminance( light.Color ) - g.DarkRange.z ) / max( g.DarkRange.w - g.DarkRange.z, 0.001 ) );
			strength *= max( lerp( g.DarkRange.x, g.DarkRange.y, bright ), 0.0 );
		}

		float3 given = max( glow * strength, 0.0 );
		// Poiyomi gives the surface the glow's colour under it. lilToon takes the surface away where it glows (2)
		// for a plain one, the light already there for a screened one (3), and only tints it for a multiplied one (4)
		if ( g.Replace > 3.5 )
		{
			color *= lerp( float3( 1, 1, 1 ), glow, saturate( strength ) );
			return;
		}
		if ( g.Replace > 2.5 ) color *= 1.0 - saturate( given );
		else if ( g.Replace > 1.5 ) color *= 1.0 - saturate( strength );
		else color = lerp( color, saturate( given * g.Replace ), saturate( max( given.r, max( given.g, given.b ) ) * g.Replace ) );
		emission += given;
	}

	/// One flake of glitter over the pixel: how bright it is.
	[noinline] float GlitterFlake( ToonPixel i, float2 seed, float away, float3 normal, ToonLight light )
	{
		if ( GlitterMode == 3 )
		{
			// Flakes that fade in and out in place, brightest at their middle
			float wave = sin( ( i.Time * 0.5 + Random( seed ) ) * GlitterSpeed ) * 0.5 + 0.5;
			return max( GlitterMinBrightness, wave * smoothstep( 0.0, 1.0, 1.0 - away * GlitterContrast * 10.0 ) );
		}
		if ( GlitterMode == 1 )
		{
			// lilToon's, whose flakes light up in turn as they face the eye
			float3 cell = float3( Random( seed ), Random( seed + 0.5 ), Random( seed.yx ) );
			float3 flake = normalize( abs( frac( cell * 14.274 + i.Time * GlitterSpeed ) * 2.0 - 1.0 ) * 2.0 - 1.0 );
			float value = abs( frac( dot( flake, i.View ) * GlitterSensitivity + GlitterSensitivity ) - 0.5 ) * 4.0 - 1.0;
			value = pow( saturate( 1.0 - ( value * GlitterContrast + GlitterContrast ) ), GlitterPostContrast );
			return max( GlitterMinBrightness, value * saturate( saturate( dot( normal, i.View ) ) * GlitterAngle + 1.0 - GlitterAngle ) );
		}

		// Poiyomi's: each flake is the surface turned at random, some of the way and back
		float3 turns = Random3( seed ) * 2.0 - 1.0;
		if ( GlitterSpeed > 0.0 ) turns = sin( ( i.Time * 0.05 + turns * 3.14159265 ) * ( 1.0 + GlitterSpeed ) );
		turns = radians( turns * GlitterAngle );
		float3 flake = normal;
		flake.yz = Turn( flake.yz, turns.x );
		flake.xz = Turn( flake.xz, turns.y );
		flake.xy = Turn( flake.xy, turns.z );

		if ( GlitterMode == 2 )
		{
			float3 half_ = normalize( i.View + light.Direction );
			return ( GlitterMinBrightness + pow( saturate( dot( half_, flake ) ), GlitterContrast ) ) * saturate( light.ToLight );
		}
		return GlitterMinBrightness + pow( saturate( dot( lerp( flake, i.View, GlitterBias ), i.View ) ), GlitterContrast );
	}

	[noinline] void ApplyGlitter( ToonPixel i, ToonBase b, ToonLight light, inout float3 color, inout float3 emission )
	{
		float2 st = ( PickUv( i, GlitterUv ) + i.Time * GlitterPan ) * GlitterFrequency;
		float2 pixel = fwidth( st );
		float3 tint = i.Sample( GlitterMap, b.MaskUv ).rgb * AsLight( GlitterColor ) * lerp( float3( 1, 1, 1 ), b.Color, GlitterBaseMix );
		float mask = i.Sample( GlitterMask, b.MaskUv ).r * GlitterAlpha * lerp( 1.0, light.RampedAmount, GlitterShadowMask );
		// Past a few cells in a pixel the flakes are only noise
		mask *= saturate( 3.0 - max( pixel.x, pixel.y ) );
		if ( mask <= 0.0 ) return;

		tint *= lerp( float3( 1, 1, 1 ), light.Color, GlitterLighting );
		float3 normal = normalize( lerp( i.Normal, b.Normal, GlitterNormal ) );
		float blur = clamp( length( pixel ), 0.0001, 1.0 );
		float2 cell = floor( st );
		float2 inCell = frac( st );

		[loop] for ( int layer = 0; layer < min( GlitterLayers, 4 ); layer++ )
		{
			float nearest = 100.0;
			float2 seed = 0.0;
			float2 away = 0.0;
			[loop] for ( int n = 0; n < 9; n++ )
			{
				float2 neighbour = float2( n % 3 - 1, n / 3 - 1 );
				float2 random = Random2( cell + layer * 0.5141 + neighbour );
				float2 d = neighbour + random * GlitterJitter - inCell;
				float square = dot( d, d );
				if ( square >= nearest ) continue;
				nearest = square;
				seed = random;
				away = d;
			}

			float size = lerp( GlitterSize.x, GlitterSize.y, Random( seed ) );
			float shape = GlitterSquare ? saturate( ( size - max( abs( away.x ), abs( away.y ) ) ) / blur )
				: GlitterMode == 1 ? saturate( ( size - nearest ) / blur ) : saturate( ( size - sqrt( nearest ) ) / blur );
			if ( shape <= 0.0 ) continue;

			float bright = GlitterFlake( i, seed, sqrt( nearest ), normal, light ) * shape;
			float4 flake = i.SampleLevel( GlitterShapeMap, float2( 0.5, 0.5 ) - float2( away.x, -away.y ) / max( 2.0 * size, 1.0e-4 ), 0 );
			float3 flakeColor = tint * flake.rgb;
			if ( GlitterRandomColors )
			{
				float2 random = Random2( ( seed.x + seed.y ) * float2( 1.0, 1.3 ) );
				flakeColor *= HsvToRgb( float3( Random( random ), lerp( GlitterColorRange.x, GlitterColorRange.y, random.x ), lerp( GlitterColorRange.z, GlitterColorRange.w, random.y ) ) );
			}
			flakeColor *= 1.0 - frac( Random3( seed ) * 278.436 ) * GlitterColorVariation;
			flakeColor = Hue( flakeColor, GlitterHueShift + i.Time * GlitterHueSpeed, 0 );

			float amount = bright * flake.a * mask;
			if ( GlitterReplace )
			{
				color = lerp( color, flakeColor * bright * GlitterBrightness, saturate( amount ) );
				emission += flakeColor * bright * max( GlitterBrightness - 1.0, 0.0 ) * flake.a * mask;
			}
			else
			{
				emission += flakeColor * GlitterBrightness * amount;
			}
		}
	}

	[noinline] void ApplyCubeMap( ToonPixel i, ToonBase b, ToonLight light, inout float3 color, inout float3 emission )
	{
		float3 normal = normalize( lerp( i.Normal, b.Normal, CubeMapNormal ) );
		float3 d = ToUnity( CubeMapMode == 0 ? -i.View : CubeMapMode == 1 ? reflect( -i.View, normal ) : normal );
		float3 turn = radians( CubeMapRotation + CubeMapRotationSpeed * i.Time );
		d.yz = Turn( d.yz, turn.x );
		d.xz = Turn( d.xz, turn.y );
		d.xy = Turn( d.xy, turn.z );

		float2 uv = Octahedron( normalize( d ) );
		float blur = ( 1.0 - CubeMapSmoothness ) * ( 1.0 - CubeMapSmoothness ) * 8.0;
		float4 cube = i.SampleLevel( CubeMapMap, float2( uv.x, 1.0 - uv.y ), blur, g_VrcToonClamp );
		cube.rgb = Hue( cube.rgb * SrgbGammaToLinear( CubeMapColor ) * CubeMapIntensity, CubeMapHueShift + i.Time * CubeMapHueSpeed, 0 );
		float mask = min( i.Sample( CubeMapMask, b.MaskUv ).r, lerp( 1.0, light.RampedAmount, CubeMapLightMask ) ) * cube.a;
		float amount = mask * CubeMapStrength;

		if ( CubeMapBlendMode == 0 ) color = lerp( color, cube.rgb, amount );
		else if ( CubeMapBlendMode == 1 ) color *= lerp( float3( 1, 1, 1 ), cube.rgb, amount );
		else color += cube.rgb * amount;
		emission += cube.rgb * CubeMapEmission * mask;
	}

	[noinline] void ApplyHighlight( ToonPixel i, ToonBase b, ToonLight light, inout float3 color, inout float3 added )
	{
		float toHalf = dot( b.Normal, normalize( light.Direction + i.View + 1.0e-5 ) );
		float area = saturate( 0.5 * toHalf + 0.5 );
		float first;
		float second;
		if ( HighlightSoft )
		{
			first = pow( area, exp2( lerp( 11.0, 1.0, HighlightSize ) ) );
			second = pow( area, exp2( lerp( 11.0, 1.0, Highlight2Size ) ) );
		}
		else
		{
			float pixel = fwidth( area );
			float at = 1.0 - pow( HighlightSize, 5.0 );
			float at2 = 1.0 - pow( Highlight2Size, 5.0 );
			first = smoothstep( saturate( at - HighlightFeather * 0.5 ) - pixel, saturate( at + HighlightFeather * 0.5 ) + pixel, area );
			second = smoothstep( saturate( at2 - Highlight2Feather * 0.5 ) - pixel, saturate( at2 + Highlight2Feather * 0.5 ) + pixel, area );
		}

		float amount = max( first * Highlight1Strength, second * Highlight2Strength ) * i.Sample( HighlightMask, b.MaskUv ).r * HighlightStrength;
		amount *= lerp( light.RampedAmount * saturate( light.ToLight * 4.0 ), 1.0, HighlightInShadow );
		float3 shine = i.Sample( HighlightMap, b.MaskUv ).rgb * SrgbGammaToLinear( HighlightColor ) * lerp( float3( 1, 1, 1 ), light.Color, HighlightLighting );

		if ( HighlightBlendMode == 0 ) color = lerp( color, shine, amount );
		else if ( HighlightBlendMode == 1 ) added += max( shine * amount, 0.0 );
		else if ( HighlightBlendMode == 2 ) color = lerp( color, Screen( color, shine ), amount );
		else color = lerp( color, color * shine, amount );
	}

	/// One band: where the thread is square to the light and the eye.
	[noinline] static float3 HairBand( HairLayer h, float3 along, float3 across, float3 normal, float3 middle, float map )
	{
		float3 thread = normalize( ( h.Across ? along : across ) + ( h.Offset + h.OffsetMap * map ) * normal );
		float toHalf = dot( thread, middle );
		float band = saturate( smoothstep( -1.0, 0.0, toHalf ) * pow( sqrt( max( 1.0 - toHalf * toHalf, 0.0 ) ), h.Power * 1000.0 ) * h.Strength );
		if ( h.Toon ) band = Edge( band, h.Edge, h.Blur, 0.0, fwidth( band ) );
		return band * SrgbGammaToLinear( h.Color );
	}

	[noinline] void ApplyHair( ToonPixel i, ToonBase b, ToonLight light, inout float3 color, inout float3 added )
	{
		float3 normal = normalize( lerp( i.Normal, b.Normal, HairNormal ) );
		float4 map = i.Sample( HairMap, b.MaskUv );
		float3 middle = normalize( light.Direction + i.View + 1.0e-5 );
		float3 along = normalize( i.TangentU - normal * dot( i.TangentU, normal ) );
		float3 across = -normalize( i.TangentV - normal * dot( i.TangentV, normal ) );
		float3 shine = HairBand( Hair0, along, across, normal, middle, map.a ) + HairBand( Hair1, along, across, normal, middle, map.a );
		shine *= lerp( 1.0, light.RampedAmount, HairShadowMask ) * lerp( 1.0, saturate( light.ToLight ), HairFade );
		float amount = saturate( length( shine * map.rgb ) );
		shine *= map.rgb * lerp( float3( 1, 1, 1 ), b.Color, HairBaseMix ) * lerp( Luminance( light.Color ).xxx, light.Color, HairLightColor );
		added += shine * HairAdd;
		color = lerp( color, shine, HairReplace * amount );
	}

	/// What the shadow multiplies the colour by, for the modes with edges: the layers laid over one another.
	[noinline] float3 LayeredShadow( ToonPixel i, ToonBase b, float lightMap, float strength, float3 ambient )
	{
		float pixel = fwidth( lightMap );
		float lit = lerp( 1.0, Edge( lightMap, ShadowBorder, ShadowBlur, 0.0, pixel ), strength );
		float3 shade = SrgbGammaToLinear( ShadowColor );
		float3 base = max( b.Color, 0.001 );
		float4 map2 = 0.0;
		float4 map3 = 0.0;
		if ( ShadeMaps )
		{
			float4 map1 = i.Sample( ShadeMap1, b.Uv );
			map2 = i.Sample( ShadeMap2, b.Uv );
			map3 = i.Sample( ShadeMap3, b.Uv );
			shade *= lerp( float3( 1, 1, 1 ), map1.rgb / base, map1.a );
		}

		if ( Shadow2Alpha > 0.0 )
		{
			float amount = Shadow2Alpha * ( 1.0 - lerp( 1.0, Edge( lightMap, Shadow2Border, Shadow2Blur, 0.0, pixel ), strength ) );
			shade = lerp( shade, SrgbGammaToLinear( Shadow2Color ) * lerp( float3( 1, 1, 1 ), map2.rgb / base, map2.a ), amount );
		}
		if ( Shadow3Alpha > 0.0 )
		{
			float amount = Shadow3Alpha * ( 1.0 - lerp( 1.0, Edge( lightMap, Shadow3Border, Shadow3Blur, 0.0, pixel ), strength ) );
			shade = lerp( shade, SrgbGammaToLinear( Shadow3Color ) * lerp( float3( 1, 1, 1 ), map3.rgb / base, map3.a ), amount );
		}

		shade = lerp( shade, shade * b.Color, ShadowMainStrength );
		shade = lerp( shade, float3( 1, 1, 1 ), saturate( ambient * ShadowAmbient ) );
		shade = min( shade, 1.0 );
		if ( ShadowEdgeRange > 0.0 )
		{
			float edge = lerp( 1.0, Edge( lightMap, ShadowBorder, ShadowBlur, ShadowEdgeRange, pixel ), strength );
			shade = lerp( shade, float3( 1, 1, 1 ), edge * SrgbGammaToLinear( ShadowEdgeColor ) );
		}
		return lerp( shade, float3( 1, 1, 1 ), lerp( 1.0, lit, ShadowAlpha ) );
	}

	public float3 ShadeLayers<L : ILayerLighting>( SurfaceInput<ToonVaryings> input, L lighting, inout SurfaceOutput o )
	{
		ToonPixel i = ToonPixel( input );
		ToonBase b = Base( i, o );

		float2 uv = b.Uv;
		float3 normal = o.Normal;
		float3 baseColor = b.Color;

		float metalness = 0;
		float roughness = 1;
		if ( Specular && !OutlinePass )
		{
			float4 maps = i.Sample( MetallicSmoothness, b.MaskUv );
			metalness = saturate( maps.r * Metallic );
			roughness = saturate( 1.0 - maps.g * Smoothness );
			o.Metalness = metalness;
			o.Roughness = roughness;
		}

		// The lights, twice: wrapped half way round (a half-Lambert term), and wrapped so far that only how much light
		// arrives is left. Their ratio is the light map: where the pixel faces the light it gets, 0 to 1.
		LightLayer wrapped = {};
		wrapped.Normal = normal;
		wrapped.DiffuseNormal = normal;
		wrapped.Roughness = float2( roughness, roughness );
		wrapped.SpecularColor = lerp( float3( 0.04, 0.04, 0.04 ), baseColor, metalness );
		wrapped.DiffuseWrap = 1.0;
		wrapped.DiffuseWrapExponent = 1.0;
		wrapped.Direct = true;
		wrapped.Indirect = true;
		LayerLight halfLight = lighting.Light( wrapped );

		// The second time also brings the ambient light, mostly as it arrives from above so it doesn't shade the form a
		// second time, and what shines on the clear coat: each question to the lights is a lot of shader
		const float fullWrap = 64.0;
		LightLayer full = wrapped;
		full.DiffuseWrap = fullWrap;
		full.Normal = normalize( lerp( float3( 0, 0, 1 ), normal, AmbientNormalInfluence ) );
		full.DiffuseNormal = full.Normal;
		float4 coat = float4( 0, 0, 0, 0 );
		if ( ClearCoat )
		{
			coat = i.Sample( ClearCoatMap, b.MaskUv );
			float coatRoughness = saturate( 1.0 - coat.g * ClearCoatSmoothness );
			full.Normal = normalize( lerp( i.Normal, normal, ClearCoatNormal ) );
			full.Roughness = float2( coatRoughness, coatRoughness );
			full.SpecularColor = float3( 0.04, 0.04, 0.04 );
		}
		LayerLight fullLight = lighting.Light( full );

		// WrapNdotL is normalized by ( n + 1 ) / ( 2 + 2w ): undo it to get the plain terms
		float3 halfDiffuse = halfLight.Diffuse * 2.0;
		float3 direct = fullLight.Diffuse * ( 1.0 + fullWrap );
		float3 ambient = fullLight.IndirectDiffuse;

		float directAmount = Luminance( direct );
		float ambientAmount = Luminance( ambient );
		float lightMap = saturate( Luminance( halfDiffuse ) / max( directAmount, 1.0e-5 ) );
		// With no light to speak of, shade as if lit from above and a little from the front
		float directShare = saturate( directAmount / max( directAmount + ambientAmount, 1.0e-5 ) );
		float3 noLight = normalize( float3( 0.0, 0.0, 1.0 ) + i.View * 0.35 );
		lightMap = lerp( dot( normal, noLight ) * 0.5 + 0.5, lightMap, directShare );

		ToonLight light = {};
		light.ToLight = lightMap * 2.0 - 1.0;
		light.ToView = saturate( dot( normal, i.View ) );
		// Where the light is from the eye. Asking the lights a third time would cost as much as all of the rest, so the sun
		// answers for its share of the light, and the rest is taken to come from above
		float sunShare = saturate( 1.5 * Luminance( input.SunColor ) / max( directAmount + ambientAmount, 1.0e-5 ) );
		light.Direction = normalize( lerp( noLight, -input.SunDirection, sunShare ) + 1.0e-5 );
		light.ViewToLight = dot( i.View, light.Direction );

		float occlusion = 1.0;
		float strength = ShadowStrength;
		if ( ShadeMasks )
		{
			occlusion = lerp( 1.0, i.Sample( OcclusionMap, b.MaskUv ).r, OcclusionStrength );
			strength *= lerp( 1.0, i.Sample( ShadowMaskMap, b.MaskUv ).r, ShadowMaskStrength );
			if ( !OcclusionInShadowOnly ) lightMap *= occlusion;
		}

		// The light the avatar is drawn in: all of it, held between the floor and the cap, the way Poiyomi keeps an avatar
		// readable in the dark and from blowing out in the sun
		float3 arriving = direct + ambient;
		float3 lightColor = lerp( arriving, Luminance( arriving ).xxx, Monochrome );
		float lightAmount = Luminance( lightColor );
		lightColor *= saturate( LightCap / max( lightAmount, 1.0e-5 ) );
		lightAmount = min( lightAmount, LightCap );
		// Poiyomi's PoiMinBrightness: scale up to the floor, keeping the light's colour unless there is next to none
		float noiseFloor = max( MinBrightness * 0.01, 0.005 );
		float3 scaled = lightColor * ( max( lightAmount, MinBrightness ) / max( lightAmount, 1.0e-4 ) );
		lightColor = lerp( max( lightColor, float3( MinBrightness, MinBrightness, MinBrightness ) ), scaled, smoothstep( noiseFloor * 0.5, noiseFloor, lightAmount ) );
		lightColor = lerp( lightColor, float3( 1, 1, 1 ), Unlit );

		float3 ramp = float3( 1, 1, 1 );
		float3 finalLighting = lightColor;
		if ( ShadingMode == 1 )
		{
			ramp = lerp( float3( 1, 1, 1 ), i.Sample( Ramp, float2( saturate( lightMap + RampOffset ), 0.5 ), g_VrcToonClamp ).rgb, strength );
			// A ramp shades through Poiyomi's shadow tint
			finalLighting = lerp( SrgbGammaToLinear( ShadowTint ) * ramp * lightColor * occlusion, lightColor, ramp );
		}
		else if ( ShadingMode == 2 )
		{
			float lit = saturate( ( lightMap - ShadowBorder ) / max( ShadowBlur, 0.001 ) + 0.5 );
			ramp = lerp( float3( 1, 1, 1 ), lerp( SrgbGammaToLinear( ShadowColor ), float3( 1, 1, 1 ), lit ), strength );
			finalLighting = ramp * lightColor;
		}
		else if ( ShadingMode == 3 )
		{
			ramp = LayeredShadow( i, b, lightMap, strength, ambient );
			finalLighting = ramp * lightColor;
		}
		else if ( ShadingMode == 4 )
		{
			// The light's own falloff, then the same floor and cap as the light itself got
			float lit = saturate( ( lightMap * 2.0 - 1.0 + LightWrap ) / ( 1.0 + LightWrap ) );
			float3 plain = direct * lit + halfLight.IndirectDiffuse * occlusion;
			ramp = lit.xxx;
			finalLighting = lerp( plain * ( Luminance( lightColor ) / max( Luminance( arriving ), 1.0e-4 ) ), lightColor, 1.0 - strength );
		}

		light.Color = lightColor;
		light.Ramped = ramp;
		light.Map = lightMap;
		light.RampedAmount = Luminance( ramp );

		if ( OutlinePass )
		{
			o.Emission = b.Emission;
			float3 lit = lerp( lightColor, finalLighting, OutlineShadow );
			return b.Color * lerp( float3( 1, 1, 1 ), lit, OutlineLit ) + b.Emission;
		}

		float3 emission = b.Emission;
		float3 added = float3( 0, 0, 0 );

		// The layers, on the colour before its light or over the lit colour
		float3 diffuseLight = finalLighting * ( 1.0 - metalness );
		float3 color = LayersOverLight ? baseColor * diffuseLight : baseColor;

		if ( Highlight ) ApplyHighlight( i, b, light, color, added );
		if ( Hair ) ApplyHair( i, b, light, color, added );
		if ( UseCap1 || UseCap2 || UseCap3 || UseCap4 )
		{
			[loop] for ( int n = 0; n < 4; n++ )
			{
				if ( !( n == 0 ? UseCap1 : n == 1 ? UseCap2 : n == 2 ? UseCap3 : UseCap4 ) ) continue;
				MatcapLayer layer = Cap1;
				if ( n == 1 ) layer = Cap2;
				else if ( n == 2 ) layer = Cap3;
				else if ( n == 3 ) layer = Cap4;
				ApplyMatcap( i, layer, b, light, color, added, emission );
			}
		}
		if ( CubeMap ) ApplyCubeMap( i, b, light, color, emission );
		if ( Flipbook )
		{
			color = lerp( color, FlipbookOverrideAlpha == 2 ? b.FlipColor : BlendColor( color, b.FlipColor, FlipbookBlendMode ), b.FlipAlpha );
			emission += b.FlipColor * FlipbookEmission * b.FlipAlpha;
		}
		if ( UseEdge1 || UseEdge2 )
		{
			[loop] for ( int n = 0; n < 2; n++ )
			{
				if ( !( n == 0 ? UseEdge1 : UseEdge2 ) ) continue;
				RimLayer layer = Edge1;
				if ( n == 1 ) layer = Edge2;
				ApplyRim( i, layer, b, light, color, emission );
			}
		}
		if ( Glitter ) ApplyGlitter( i, b, light, color, emission );
		if ( UseGlow0 || UseGlow1 || UseGlow2 || UseGlow3 )
		{
			[loop] for ( int n = 0; n < 4; n++ )
			{
				if ( !( n == 0 ? UseGlow0 : n == 1 ? UseGlow1 : n == 2 ? UseGlow2 : UseGlow3 ) ) continue;
				GlowLayer layer = Glow0;
				if ( n == 1 ) layer = Glow1;
				else if ( n == 2 ) layer = Glow2;
				else if ( n == 3 ) layer = Glow3;
				ApplyGlow( i, layer, GammaColors, b, light, color, emission );
			}
		}

		o.Albedo = saturate( color );
		if ( !LayersOverLight )
		{
			b.Color = color;
			color *= diffuseLight;
		}

		if ( EnvRim )
		{
			float rim = 1.0 - smoothstep( min( EnvRimSharpness, EnvRimWidth ), max( EnvRimWidth, 0.0001 ), light.ToView );
			float3 around = max( ( halfLight.IndirectDiffuse - EnvRimMinBrightness ) * b.Color, 0.0 );
			color += around * rim * i.Sample( EnvRimMask, b.MaskUv ).r * EnvRimIntensity;
		}

		if ( Backlight && ( i.FrontFace || !BacklightFrontOnly ) )
		{
			float4 tint = i.Sample( BacklightMap, b.MaskUv ) * float4( AsLight( BacklightColor ), BacklightAlpha );
			float behind = pow( saturate( light.ViewToLight * -0.5 + 0.5 ), BacklightDirectivity );
			float side = dot( normal, normalize( light.Direction - i.View * BacklightView + 1.0e-5 ) ) * 0.5 + 0.5;
			float amount = behind * Edge( side, BacklightBorder, BacklightBlur, 0.0, fwidth( side ) ) * tint.a;
			added += amount * lerp( tint.rgb, tint.rgb * b.Color, BacklightBaseMix ) * lightColor;
		}

		if ( Scattering )
		{
			float through = pow( saturate( -light.ViewToLight - ScatteringDistortion * light.ToView ), ScatteringSpread ) * ScatteringStrength;
			through *= saturate( 1.0 - i.Sample( ScatteringMask, b.MaskUv ).r - ScatteringThickness );
			added += through * SrgbGammaToLinear( ScatteringColor ) * lightColor * lerp( float3( 1, 1, 1 ), b.Color, ScatteringBaseMix );
		}

		// Transparent, not faded: what shines on the surface stays at full strength, as on glass
		if ( Premultiplied ) color *= o.Opacity;

		if ( Specular )
		{
			float2 masks = i.Sample( SpecularMask, b.MaskUv ).rg;
			color += halfLight.Specular * SpecularStrength * masks.g * SrgbGammaToLinear( SpecularTint ) * lerp( 1.0, light.RampedAmount, ReceiveShadows );
			color += halfLight.IndirectSpecular * ReflectionStrength * masks.r * SrgbGammaToLinear( ReflectionTint );
		}

		if ( ClearCoat ) color += ( fullLight.Specular * ClearCoatHighlight * coat.a + fullLight.IndirectSpecular * ClearCoatReflection * coat.b ) * coat.r * ClearCoatStrength;

		color += added + emission;
		o.Emission = emission;

		// This blend adds the colour as it is, so the colour carries the opacity
		if ( Additive ) color *= o.Opacity;
		return color;
	}
};
