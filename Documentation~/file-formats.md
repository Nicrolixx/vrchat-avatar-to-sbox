# File formats

What the avatar exporter writes into an s&box project and what each file contains: the `.vrcav` avatar description field by field, the model files, and the parameters of the VRC Toon material. Read this to check an export by hand, to edit a value after exporting, or to write another tool that produces the same files. The fields are those of `VrcAvatarDefinition.cs` and `vrc_toon.shader` in version 0.1.0.

## Folder layout

```
<s&box project>/Assets/
├── avatars/<name>/
│   ├── <name>.vrcav          the avatar description (JSON game resource)
│   ├── <name>.vmdl           the model description, points at the .dmx
│   ├── <name>.dmx            meshes, skeleton, weights and blend shapes (Valve DMX, text)
│   ├── materials/*.vmat      one material per Unity material
│   ├── textures/*            the textures the materials use
│   └── thumbnail.png         a 512×512 picture of the avatar for a game's menus (unless turned off)
└── shaders/avatar/vrc_toon.shader   installed by the first export
```

The s&box editor compiles each file into a `_c` file beside it (`<name>.vmdl_c`, `*.vmat_c`, ...). The test avatar's 69 MB `.dmx` compiles to a 7 MB `.vmdl_c`.

## Units and axes

- Lengths and points are in engine units (inches): Unity metres × 39.37.
- Points and directions in the `.vrcav` are in the **compiled model's space**, avatar at rest: X forward, Y left, Z up. A Unity point `(x, y, z)` becomes `(z, −x, y) × 39.37`.
- The `.dmx` itself is written Z up with the character facing −Y, `(−x, −z, y) × 39.37`; ModelDoc turns the model to face +X when it compiles.
- Vectors are written as text, `"x,y,z"`.

## The `.vrcav` file

A JSON game resource (asset type "VRChat Avatar", class `VrcAvatarDefinition`).

| Field | Type | Meaning |
| --- | --- | --- |
| `Model` | path | The `.vmdl`, relative to `Assets` |
| `DisplayName` | text | The avatar object's name in Unity, to show in a menu |
| `ExporterVersion` | text | Version of the exporter that wrote the file |
| `ViewPosition` | vector | VRChat's view point: where the eyes are. Its height sets the avatar's size against the player's |
| `Bones` | map | Unity humanoid bone name (`Hips`, `LeftUpperArm`, `RightIndexProximal`, ...) to the avatar's bone name |
| `RestPositions` | map | Where a few bones should be in the compiled model, to detect a model that came out turned or scaled |
| `LeftEye`, `RightEye` | text | The eye bones |
| `Visemes` | list of 15 | The morph of each lip sync viseme, in VRChat's order (`sil`, `PP`, `FF`, `TH`, `DD`, `kk`, `CH`, `SS`, `nn`, `RR`, `aa`, `E`, `ih`, `oh`, `ou`); an empty string where the avatar has none |
| `BlinkMorph` | text | The morph that closes the eyelids. From the avatar descriptor's eyelid settings, or guessed from the names (`blink`, `blinking`, `vrc.blink`, `eyes_closed`, ...) |
| `LookUpMorph`, `LookDownMorph` | text | Eyelid morphs for looking up and down |
| `JawMorph`, `Jaw` | text, object | A mouth that only opens and closes: its morph, or its `Bone` with the rotations `Closed` and `Open` |
| `EyeTurns` | list | For each eye `Bone`, its rotations `Straight`, `Up`, `Down`, `Left`, `Right` |
| `Eyelids` | list | For each eyelid `Bone`, its rotations `Open`, `Closed`, `Up`, `Down` |
| `EyeConfidence`, `EyeExcitement` | number | VRChat's two eye look sliders, 0 to 1 |
| `HeadChop` | list | `Bone`, `Scale` (0 hides it from the player who wears the avatar), `When` (`AlwaysApply`, `VrOnly`, `NonVrOnly`) |
| `Morphs` | list | Every morph of the model |
| `PhysBones` | list | See below |
| `Colliders` | list | See below |
| `Constraints` | list | See below |
| `Contacts`, `Body` | list | See below. `Body` has the shapes every avatar has on its head, torso, hands, fingers and feet |

Morph names contain letters and digits only: `vrc.v_aa` is stored as `vrcVAa`, because the model format reads an underscore as a combination of two morphs.

### A PhysBone

The values are VRChat's own. A `...Curve` field is `null` or a list of samples that scale its value along the chain, from the root (first sample) to the tips (last).

| Field | Meaning |
| --- | --- |
| `Name` | The PhysBone object's name |
| `Root` | The bone the chain starts at. Everything under it belongs to the chain |
| `Ignore` | Bones under the root that are left out, with what is under them |
| `Version` | `0` for PhysBone 1.0, `1` for 1.1 |
| `Advanced` | The advanced integration: `Spring` is then the momentum, and `Stiffness` applies |
| `MultiChild` | What a root with several children does: `Ignore`, `First` or `Average` |
| `Endpoints` | For each last bone of the chain, where its tip is from the bone, when the PhysBone has an endpoint position |
| `Pull`, `Spring`, `Stiffness`, `Gravity`, `GravityFalloff`, `Immobile` (+ `...Curve`) | As in VRChat's inspector |
| `ImmobileWorld` | Immobile type "World" instead of "All Motion" |
| `Radius` (+ `RadiusCurve`) | Collision radius, in engine units |
| `LimitType` | `None`, `Angle`, `Hinge` or `Polar` |
| `MaxAngleX`, `MaxAngleZ` (+ `...Curve`) | Limit angles, in degrees |
| `LimitRotation` (+ `LimitRotationXCurve`, Y, Z) | VRChat's limit rotation, in degrees, as set in Unity |
| `Colliders` | Indices into the avatar's `Colliders` list |
| `MaxStretch`, `MaxSquish`, `StretchMotion` (+ `...Curve`) | As in VRChat's inspector |
| `CollideSelf`, `CollideOthers`, `GrabSelf`, `GrabOthers`, `PoseSelf`, `PoseOthers` | Whose hands may push, hold and pose it |
| `SnapToHand`, `GrabMovement` | How it follows the hand that holds it |
| `Animated`, `ResetWhenDisabled` | It rests where an animation puts its bones; it goes back to rest when it is switched off |
| `Parameter` | The start of the names of the parameters it sets |
| `Object`, `Enabled` | The switchable object it is on (-1 for none), and whether it is on when the avatar loads |
| `Meshes` | The meshes its bones move: it is not simulated while none of them shows. `null` when that is not known |

### A collider

| Field | Meaning |
| --- | --- |
| `Name` | The collider object's name |
| `Bone` | The bone it follows |
| `Shape` | `Sphere`, `Capsule` or `Plane` |
| `Radius` | Sphere or capsule radius |
| `Height` | A capsule's whole length, caps included |
| `Position` | Its centre |
| `Axis` | The capsule's direction, or the plane's normal |
| `InsideBounds` | Keeps bones inside the shape instead of outside |
| `BonesAsSpheres` | Collides the bones as spheres rather than capsules |

### A constraint

Angles are in degrees, offsets and axes in Unity's axes, lengths in engine units.

| Field | Meaning |
| --- | --- |
| `Type` | `Position`, `Rotation`, `Scale`, `Parent`, `Aim` or `LookAt` |
| `Object`, `Enabled` | As for a PhysBone |
| `Bone` | The bone it holds |
| `Weight`, `Local`, `Freeze`, `Rebake` | Its weight, "solve in local space", "freeze to world", "rebake offsets when unfrozen" |
| `PositionAtRest`, `PositionOffset`, `PositionAxes` | `PositionAxes` is the axes it holds, such as `xz`. The same three for `Rotation` and `Scale` |
| `ScaleExported`, `ParentScale` | The scales that were baked into the skeleton |
| `AimAxis`, `UpAxis`, `Up`, `UpVector`, `UpBone`, `Roll`, `UseUpBone` | For `Aim` and `LookAt` |
| `Sources` | For each: `Bone` (empty for a place that never moves), `Avatar` (it is the avatar itself), `Weight`, `Position` and `Rotation` (a parent constraint's offsets), `Scale`, `ParentScale` |

### A contact

| Field | Meaning |
| --- | --- |
| `Receiver` | A receiver, or a sender |
| `Part` | For the shapes of `Body`: `Head`, `Torso`, `HandL`, `FootR`, `FingerIndexL`, ... |
| `Object`, `Enabled`, `LocalOnly` | When it works |
| `Shape`, `Bone`, `Radius`, `Height`, `Size`, `Position`, `Axis`, `Front` | `Sphere`, `Capsule` or `Box`; `Axis` is the way a capsule lies and a box's Y, `Front` a box's Z |
| `Tags` | What a sender is, or what a receiver feels |
| `AllowSelf`, `AllowOthers`, `Type`, `FaceProximity`, `Parameter`, `MinVelocity` | For a receiver. `Type` is `Constant`, `OnEnter` or `Proximity` |

## The model

- `<name>.dmx` is Valve DMX in text form (`keyvalues2`, model format 22), modelled on the engine's `citizen_head.dmx`. It holds every mesh, the skeleton (unit scale, parents first), up to four bone weights per vertex, normals, the first UV channel, and the blend shapes as sparse delta states (only the vertices a shape moves).
- `<name>.vmdl` points at the `.dmx`, lists the materials, and declares the engine's `viseme_*` morph frames. On s&box 26.12.08a the engine does not pick those frames up (`Model.Morphs.GetVisemeMorph` returns 0), so the runtime sets the viseme morphs itself from the `.vrcav`.
- FBX is not used: Unity's FBX exporter merges vertices that share a position, which breaks the blend shapes of closed lips and eyelids, and writes every blend shape at full size.

## The materials

Each `.vmat` is a text file with one `Layer0` block that names the shader `shaders/avatar/vrc_toon.shader` and sets its switches, numbers and textures. A bundle carries the same entries per material. A shader parameter `Name` appears as `F_NAME` for a feature switch, `g_flName` for a number, `g_vName` for a colour or vector, `g_nName` for a choice, `g_bName` for a yes/no, and `TextureName` for a texture, which is either a path or a constant colour such as `"[1 1 1 1]"`. A field `UseDecal0` becomes `F_USE_DECAL0`. For example:

```
Layer0
{
	shader "shaders/avatar/vrc_toon.shader"
	F_MORPH_SUPPORTED 1
	F_CUTOUT 1
	g_flAlphaCutoff "0.5"
	TextureColor "avatars/<name>/textures/body.png"
	g_nShadingMode "1"
	TextureRamp "avatars/<name>/textures/ramp.png"
	F_USE_EDGE1 1
	g_flWidthEdge1 "0.8"
}
```

Every feature is off by default. A feature is a switch the shader reads as it draws: when it is off, that work is skipped.

The shader's parameters, by group:

| Group | Parameters |
| --- | --- |
| Rendering | Features `Cutout`, `Transparent`, `Premultiplied`, `Additive`, `Multiplicative`, `MultiplicativeTwice`, `WriteDepth` (on by default; blended materials write it), `InsideOut`; `AlphaCutoff` 0.5, `OpacityScale`, `ForceOpaque`, `Dither`, `MasksFollowColor`. `F_MORPH_SUPPORTED` and the engine's `F_RENDER_BACKFACES` come from the exporter. `SkipPrepass` is set by the game, never by the exporter: the depth and shadow passes of an alpha-tested material read only the colour map's alpha on the first texture coordinates (with the back face's, the outline's and dither), which keeps them on the engine's fast path, and a material whose opacity needs more (dissolve, a decal or flipbook that sets it, the vertex colour's alpha, other coordinates) stays out of the depth prepass |
| Color | Colour texture, `Tint`, `TexCoordScale`, `TexCoordOffset`, `ColorUv`, `ColorPan` |
| Color Adjust (`ColorAdjust`) | Mask, `HueShift`, `HueSpeed`, `HueShiftHsv`, `HueSelect`, `Saturation`, `Brightness`, `Gamma` |
| Normal (`NormalMap`) | Normal texture, `BumpScale`, `BumpOwnCoords` with `BumpSt`, `BumpPan`, `BumpUv` |
| Shading | `ShadingMode` 0 flat, 1 ramp texture, 2 two tone, 3 layered (three shadows), 4 lit. `RampOffset`, `ShadowColor`, `ShadowBorder`, `ShadowBlur`, `ShadowStrength`, `ShadowTint`, `ShadowAlpha`, `LightWrap`, `Shadow2*`, `Shadow3*`, `ShadowEdgeColor`, `ShadowEdgeRange`, `ShadowMainStrength`, `ShadowAmbient`; features `ShadeMaps` (shade colour images) and `ShadeMasks` (strength mask, occlusion map, `OcclusionInShadowOnly`) |
| Lighting | `MinBrightness`, `LightCap`, `AmbientNormalInfluence`, `ReceiveShadows`, `Monochrome`, `Unlit`, `LayersOverLight`, `GammaColors` (lilToon's colours) |
| Specular (`Specular`) | Metallic and smoothness texture, `Metallic`, `Smoothness`, `SpecularStrength`, `ReflectionStrength`, `SpecularTint`, `ReflectionTint` |
| Outline (`Outline`) | `OutlinePass` (set by the game on the outline's copy), `OutlineColor`, `OutlineAlpha`, `OutlineWidth`, mask and colour textures, `OutlineFixWidth`, `OutlineMaxDistance`, `OutlineBaseMix`, `OutlineLit`, `OutlineShadow`, `OutlineEmission`, `OutlineVertexColor`, `OutlineHueShift`, `OutlineHueSpeed` |
| Discarded Tiles (`DiscardTiles`) | `DiscardUv`, `DiscardRow0` to `DiscardRow3` (one switch per UDIM tile) |
| Vertex Color (`VertexColors`) | `VertexColorStrength`, `VertexColorLinear`, `VertexAlpha` |
| Detail (`Detail`) | Detail texture, mask and normal, `DetailTint`, `DetailIntensity`, `DetailBrightness`, `DetailNormalScale`, their tiling, panning and UV set |
| Back Face (`BackFace`) | `BackFaceColor`, `BackFaceAlpha`, `BackFaceReplaceAlpha`, `BackFaceEmission`, its texture's tiling, panning and UV set |
| Color Mask (`ColorMask`) | The baked mask colours, `ColorMaskFromVertex` |
| Decal 0 to 3 (`UseDecal0` to `UseDecal3`) | Per layer `Decal<n>`: map, mask, `Color`, `Alpha`, `BlendAlpha`, `BlendMode`, `Emission`, `OverrideAlpha`, `Position`, `Scale`, `Rotation`, `RotationSpeed`, `SideOffset`, `Symmetry`, `Mirror`, `Tiled`, `Uv`, `St`, `Pan`, `Face`, hue |
| Dissolve (`Dissolve`) | `DissolveType` (0 noise, 1 point to point, 2 spherical, 3 to 7 lilToon's mask, UV line, UV distance, line, distance), `DissolveAmount`, `DissolveSoftness`, `DissolveEdgeWidth`, `DissolveDetailStrength`, `DissolveColor`, `DissolveAlpha`, `DissolveEmission`, `DissolveEdgeColor`, `DissolveEdgeEmission`, noise, detail, mask and under textures with tiling and panning, `DissolveStart`, `DissolveEnd`, `DissolveRadius` (units, in the mesh as bound) |
| Flipbook (`Flipbook`) | Frames texture array, `FlipbookGrid`, `FlipbookFrames`, `FlipbookFps`, frame control, crossfade, colour, blend, placement as a decal, hue |
| Backlight (`Backlight`) | `BacklightColor`, `BacklightAlpha`, texture, `BacklightBaseMix`, `BacklightBorder`, `BacklightBlur`, `BacklightDirectivity`, `BacklightView`, `BacklightFrontOnly` |
| Scattering (`Scattering`) | `ScatteringColor`, thickness map, `ScatteringThickness`, `ScatteringStrength`, `ScatteringSpread`, `ScatteringDistortion`, `ScatteringBaseMix` |
| Hair (`Hair`) | Colour and offset map, `HairAdd`, `HairReplace`, `HairShadowMask`, `HairFade`, `HairLightColor`, `HairBaseMix`, `HairNormal`; two bands `Hair0`, `Hair1`: `Color`, `Power`, `Strength`, `Offset`, `OffsetMap`, `Across`, `Toon`, `Edge`, `Blur` |
| Highlight (`Highlight`) | The toon highlight: colour, strength, size, feather, the second highlight's, soft, blend mode, lighting, in shadow |
| Matcap Layer 1 to 4 (`UseCap1` to `UseCap4`) | Per layer `Cap<n>`: map, mask, `Color`, `Alpha`, `Border`, `Intensity`, `Replace`, `Multiply`, `Add`, `Screen`, `Mixed`, `Emission`, `LightMask`, `AddToLight`, `BaseColorMix`, `Lighting`, `NormalStrength`, `Smoothness` (blur), `Rotation`, `UvMode` (0 and 1 the normal, 2 the reflection, 3 a gradient to the silhouette, 4 between the light and the eye), `St`, `Pan`, hue |
| Cube Map (`CubeMap`) | Cube texture and mask, `CubeMapMode`, `CubeMapColor`, `CubeMapIntensity`, `CubeMapStrength`, `CubeMapBlendMode`, `CubeMapEmission`, `CubeMapSmoothness`, `CubeMapNormal`, `CubeMapLightMask`, rotation, hue |
| Rim Layer 1, 2 (`UseEdge1`, `UseEdge2`) | Per layer `Edge<n>`: `Style` (0 Poiyomi, 1 UTS2, 2 lilToon), map, mask, `Color`, `Alpha`, `Width`, `Blur`, `Power`, `Linear`, `Invert`, `HardEdge`, `BlendMode`, `BlendStrength`, `BaseColorMix`, `Brightness`, `Emission`, `ShadowMask`, `ShadowWidth`, `Lighting`, `NormalStrength`, `Bias`, `DirStrength`, `DirRange`, `IndirRange`, `IndirColor`, `IndirBorder`, `IndirBlur` (for UTS2: the light direction mask, and the rim away from the light whose colour's alpha switches it on), hue |
| Environment Rim (`EnvRim`) | Mask, `EnvRimWidth`, `EnvRimSharpness`, `EnvRimMinBrightness`, `EnvRimIntensity` |
| Glitter (`Glitter`) | `GlitterMode` (0 angle, 1 lilToon's, 2 light reflections, 3 blink), `GlitterSquare`, `GlitterColor`, `GlitterAlpha`, colour, shape and mask textures, `GlitterUv`, `GlitterLayers`, `GlitterFrequency`, `GlitterPan`, `GlitterSize`, `GlitterJitter`, `GlitterBrightness`, `GlitterMinBrightness`, `GlitterSpeed`, `GlitterAngle`, `GlitterBias`, `GlitterContrast`, `GlitterSensitivity`, `GlitterPostContrast`, `GlitterBaseMix`, `GlitterRandomColors`, `GlitterColorRange`, `GlitterColorVariation`, `GlitterShadowMask`, `GlitterLighting`, `GlitterNormal`, `GlitterReplace`, hue |
| Clear Coat (`ClearCoat`) | Mask, `ClearCoatStrength`, `ClearCoatSmoothness`, `ClearCoatReflection`, `ClearCoatHighlight`, `ClearCoatNormal` |
| Emission Layer 0 to 3 (`UseGlow0` to `UseGlow3`) | Per layer `Glow<n>`: map, mask, `Color`, `Strength`, `BaseColorMix`, `Replace` (0 added, 0 to 1 Poiyomi's replace, 2 lilToon's normal, 3 screen, 4 multiply), `St`, `Pan`, `Uv`, `CenterOut`, `CenterOutSpeed`, `Scroll` with its direction, width, velocity, interval and offset, `Blink` with its minimum, maximum, velocity, offset and `BlinkHard`, `Dark` with `DarkRange`, hue |

A layer's parameter is named with the layer after it: `g_flReplaceCap1`, `g_vColorEdge2`, `TextureMapGlow0`.

Bundles made by an older exporter used `F_EMISSION`, `F_RIM`, `F_MATCAP` and `F_MATCAP2` with their own parameters: the
game renames them to the first layers when it builds the avatar. A `.vmat` compiled from such an export loses its
emission, rim and matcaps until the avatar is exported again.

What Poiyomi or lilToon property feeds each parameter, and which features have no equivalent, is in the [Conversion reference](conversion-reference.md) and, per material, in the export report.

Textures are copied as they are when nothing has to change. They are baked to a new file when an alpha mask or a second texture has to be merged in, when channels have to be picked, packed or inverted, or when the texture is larger than the size limit.

