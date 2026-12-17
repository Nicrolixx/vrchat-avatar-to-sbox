# Conversion reference

What the exporter does with each part of a VRChat avatar, down to the property: how the avatar is prepared, how the
model is written, what each Poiyomi, lilToon and standard material property becomes in the VRC Toon material, and
what a PhysBone keeps. The mapping is the one of `Editor/MaterialConverter.cs` and `Editor/AvatarData.cs` in version
0.1.0; the export report tells you, per material, what was left out for your avatar.

## 1. Preparing the avatar

Everything happens on a copy of the avatar, which is deleted at the end.

| Step | What happens | Option |
| --- | --- | --- |
| Copy | The avatar object is instantiated | |
| Optimizers | Components of d4rk Avatar Optimizer, AAO and TexTransTool are removed from the copy: they merge meshes and rewrite shaders, which hides the material properties from the conversion | "Let avatar optimizers run" keeps them |
| Build | `VRCBuildPipelineCallbacks.OnPreprocessAvatar` is called on the copy, by reflection: the call the VRChat SDK makes before an upload. VRCFury, NDMF plugins and every other build hook run. Without VRCFury, NDMF's `AvatarProcessor.ProcessAvatar` is called when NDMF is installed | "Build the avatar like an upload" |
| Default toggles | The FX controller (from the avatar descriptor's playable layers) is assigned to the copy's Animator and played for six seconds, with every parameter at its default: the expression parameters' default values, and VRChat's built-in parameters at the values of a standing, idle, local player (`Upright` 1, `Grounded` 1, `TrackingType` 3, `VRMode` 1, `ScaleFactor` 1, ...). The humanoid bones are then put back where they were | "Apply the avatar's default toggles" |

Why the FX controller is played: a VRCFury avatar's scene shows every outfit and accessory at once, and the look the
avatar loads with only exists once its animator has run. On the test avatar this step brought the export from 1,074
bones and 239 PhysBones down to 499 and 101.

No third-party code is included in the package. VRCFury's licence forbids bundling it, and the build tools are only
reached through the VRChat SDK's public entry point.

## 2. The model

| Unity | s&box |
| --- | --- |
| Skinned and static meshes of enabled renderers | One mesh each, in the pose and with the blend shape weights the copy has after the steps above. Objects tagged `EditorOnly` are left out |
| Bones | The bones that carry weights, the humanoid bones, the bones of PhysBone chains, colliders, constraints, contacts and the face, those an animation moves, and all their parents. Written at unit scale, parents first |
| Bone weights | Up to four per vertex |
| Normals, first UV channel | Kept |
| Vertex colours, second UV channel | Not exported |
| Blend shapes | Morphs: the last frame of each blend shape, stored sparsely (only the vertices it moves) |
| Sub-meshes and material slots | One material per Unity material |
| Metres, Y up, facing +Z | Inches (× 39.37), Z up, facing +X once compiled |

Two choices to know about:

- **DMX, not FBX.** Unity's FBX exporter merges vertices that share a position, which breaks the blend shapes of
  closed lips and eyelids, and it writes every blend shape at full size. The exporter writes Valve's DMX text format
  directly.
- **Morph names are letters and digits only.** In a DMX file an underscore in a morph's name means a combination of
  two morphs, so `vrc.v_aa` becomes `vrcVAa`. The `.vrcav` file holds the names to use.

## 3. Poiyomi Toon

For Poiyomi Toon 9.x and 10.x. Locked materials (`Hidden/Locked/...`) are read through their `OriginalShader` tag, and
their animated properties through the suffix locking gives them, so locking does not change the result. A property that
an animation changes keeps its feature on in the export even when it is off or zero at rest, and is never baked into a
texture; the game sets it at run time (`MaterialConverter.MapAnimated`).

The maths follows Poiyomi's own shader (MIT): a material is compared with Unity by rendering the same material in both
(see [Development](development.md)). What is close but not the same, or left out, is listed per material in the export
report, in the words of the tables below.

### Rendering

| Poiyomi | VRC Toon |
| --- | --- |
| `_Mode` 0 opaque, 1 cutout | Opaque; `Cutout` with `AlphaCutoff` from `_Cutoff` |
| `_Mode` 2 fade, 3 transparent | `Transparent`, `Premultiplied` |
| `_Mode` 4 additive, 5 soft additive, 6 multiply, 7 multiply ×2 | `Additive`, `Multiplicative`, `MultiplicativeTwice` (soft additive is reported as additive) |
| `_Mode` 9 (cutout and blended) | Blended, writing depth, with the cutoff on as well |
| `_ZWrite` on a blended material | `WriteDepth` (always written for blended materials) |
| `_Cutoff` on a blended material | `Cutout` as well, when above 0.005 |
| `_AlphaForceOpaque` | Opaque |
| `_Cull` 0 off, 1 front | Back faces drawn; the triangles turned (`InsideOut`, bundles only) |
| Stencil | Left out and reported: the engine has no stencil for these materials, and what a stencil shows can't be known from one material |
| Render queue | The engine sorts blended materials by distance; the queue is not kept |

### Colour

| Poiyomi | VRC Toon |
| --- | --- |
| `_MainTex` with its tiling, offset, panning and UV set | Colour texture, `TexCoordScale`, `TexCoordOffset`, `ColorPan`, `ColorUv` (V is flipped: Unity counts rows from the bottom) |
| `_Color`, `_AlphaMod` | `Tint`, `OpacityScale` |
| `_AlphaMask` with its mode, invert, strength and offset | Baked into the colour texture's alpha (only when not animated) |
| `_MainColorAdjustToggle` | `ColorAdjust`: hue (OKLab or HSV, shift or select, speed), saturation, brightness, gamma, with its mask |
| `_BumpMap`, `_BumpScale`, with its own tiling and UV set | `NormalMap`, `BumpScale`, `BumpOwnCoords`, `BumpSt`, `BumpUv` |
| `_DetailEnabled`: detail texture, tint, brightness, detail normal | `Detail` |
| `_MainVertexColoringEnabled` (linear or not), vertex alpha | `VertexColors`; vertex colours tint only when the material uses them |
| `_BackFaceEnabled` | `BackFace`: colour, texture, alpha, emission |
| `_RGBMaskEnabled` (RGBA masks, from a texture or the vertex colours) | `ColorMask`; what never changes is baked into one texture |
| `_DecalEnabled` to `_DecalEnabled3` | Four decal layers: position, scale, rotation, tiling, symmetry and mirror, blend modes, emission, alpha override, hue |
| `_EnableDissolve` (noise, point to point, spherical) | `Dissolve`, with its edge, the texture under it, detail noise |
| `_EnableFlipbook` | `Flipbook` (the second flipbook is left out) |
| UDIM discard by the first or second UV set | `DiscardTiles` (vertex discard; the third and fourth sets are read as the first) |

### Shading

| Poiyomi `_LightingMode` | VRC Toon `ShadingMode` |
| --- | --- |
| 0 texture ramp | 1, with `_ToonRamp`, `_ShadowOffset`, `_LightingShadowColor`, `_ShadowStrength` |
| 1 multilayer math | 3: three shadow layers with their colours, borders, blurs, border colour and range, AO map |
| 4 shade map | `ShadeMaps`: the two shade colours and their images |
| 5 flat, or shading off | 0 |
| 6 realistic | 4 (lit) |
| 2 wrapped | 4 with `LightWrap` |
| 3 skin, 7 cloth, 8 SDF | 4 with `LightWrap` 0.5, a soft edge (reported) |

`_LightingMinLightBrightness`, the light cap, monochromatic lighting, the AO maps (`_LightingAOMaps`, in the shadow
only) and the shadow masks are kept.

### Layers on the surface

| Poiyomi | VRC Toon |
| --- | --- |
| `_MatcapEnable` to `_Matcap4Enable` | Four matcap layers: every blend amount (replace, multiply, add, screen, mixed, add to light, emission), mask, border, rotation, UV mode (UTS, top pinch, double sided, gradient, light), blur, lighting, base colour |
| `_EnableRimLighting`, `_EnableRim2Lighting` | Two rim layers in all three styles: Poiyomi, UTS2 (with the light direction mask and the rim away from the light) and lilToon |
| `_EnableEnvironmentalRim` | `EnvRim` |
| `_BacklightEnabled` | `Backlight` |
| `_SubsurfaceScattering` | `Scattering` |
| `_StylizedSpecular` | `Highlight` (one highlight instead of two, reported) |
| `_EnableAniso` | `Hair`: two anisotropic bands, toon mode, offset map |
| `_MochieBRDF` | `Specular`: metallic and smoothness maps, highlights and reflections from the engine's light and the map's cube maps |
| `_ClearCoatBRDF` | `ClearCoat` (without its tints) |
| `_CubeMapEnabled` | `CubeMap` |
| `_GlitterEnable` | `Glitter`: angle, linear, light reflection and 9.x blink modes, circle or square, random colours and sizes, shape texture |
| `_EnableEmission` to `_EnableEmission3` | Four emission layers: scrolling, blinking, glow in the dark, centre out, hue, base colour, replace |
| `_EnableOutlines` | `Outline` (bundles only, below) |

### Outlines

An outline is the part drawn a second time with its far side showing, pushed out along the normals by the shader.
It follows bones, blend shapes, the material's body groups and swaps, as the part does. Kept: width and its mask,
colour, texture tint, base colour mix, lit or not, fixed width on screen up to a distance, vertex colour width, hue.
The width is in metres of the mesh: an avatar that the game makes larger or smaller keeps the same outline width, as a
skinned mesh does in Unity. Outlines are drawn only for avatars worn from a bundle, not for the compiled `.vmat` path.

### Not converted

Reported per material when enabled: AudioLink, pathing, mirror options, touch glow, depth rim, depth bulge, truchet and
voronoi patterns, distortion, parallax and internal parallax, video effects, text, black light masks, colour grading
after the light, opacity by angle or distance, the second flipbook, UDIM face discard, vertices moved by the material,
stencils.

## 4. lilToon

For lilToon 1.x and 2.x (checked with 2.4.1), every shader of the family (opaque, cutout, transparent, outline, the
multi shader); Lite is read as the full shader, fur and gems are reported.

| lilToon | VRC Toon |
| --- | --- |
| Render queue and the shader's variant | Opaque, `Cutout`, `Transparent`; `_UseDither` as `Dither` |
| `_Cull` | Back faces drawn or turned |
| `_MainTex`, `_Color`, `_MainTexHSVG` | Colour, `ColorAdjust` |
| `_UseMain2ndTex`, `_UseMain3rdTex` | Decal layers: tiled or as a decal, angle, blend modes, mask |
| `_UseBumpMap`, `_UseBump2ndMap` | `NormalMap`, the detail normal |
| `_UseShadow` | `ShadingMode` 3: three shadows with colours and colour textures, borders, blurs, border colour, strength mask, AO map, contrast with the main colour |
| `_UseRim`, `_UseRimShade` | Rim layers in the lilToon style (light direction, the second colour away from the light); the darkening rim as the second layer |
| `_UseBacklight` | `Backlight` |
| `_UseMatCap`, `_UseMatCap2nd` | Matcap layers: blend modes, blur, mask, lighting, shadow mask |
| `_UseEmission`, `_UseEmission2nd` | Emission layers with the normal, add, screen and multiply blend modes, blinking |
| `_UseGlitter` | `Glitter` in lilToon's mode |
| `_UseReflection` | `Specular` and the toon highlight |
| `_DissolveParams` | `Dissolve` by mask, by texture coordinates (line or distance) or by place (line or distance), with its noise and edge colour |
| Outline shaders | `Outline`: width, mask, colour, texture, lighting |

Reported as left out: anisotropic highlights, fur, gems and refraction, the gradation map, the face's flat shadow mask,
outline directions kept in the vertex colours, fading up close.

## 5. Other shaders

Unity's Standard shader (and Standard Lite, VRChat Mobile), the URP and HDRP Lit shaders, Unlit, Particles, and anything
unknown (reported):

| Unity | VRC Toon |
| --- | --- |
| Rendering mode, render queue | Opaque, `Cutout`, `Transparent` |
| `_MainTex` or `_BaseMap` or `_BaseColorMap`; `_Color` or `_BaseColor` | Colour texture, `Tint`, `OpacityScale` |
| `_BumpMap`, `_BumpScale` | `NormalMap` |
| `_EMISSION` with `_EmissionColor`, `_EmissionMap` | An emission layer |
| `_Metallic`, `_Glossiness` or `_Smoothness`, `_MetallicGlossMap` | `Specular` |
| Lighting | `ShadingMode` 4: lit by the light's own falloff; Unlit and Particles shaders are `Unlit` |

## 6. Textures

- A texture is **copied** as it is when nothing has to change and its file is a PNG, JPEG or TGA.
- It is **baked** to a new PNG when an alpha mask or colour masks have to be merged in, when a mask's channel has to be
  picked or inverted, when it is larger than "Largest texture", or when its file format cannot be copied.
- A texture used by several materials in the same way is written once.
- Every texture repeats in the game: Unity's clamp mode is not kept. A decal that is not tiled is clipped by the shader.

Baking reads the texture back through the graphics device, which is why the exporter cannot run with `-nographics`.

## 7. PhysBones

Every PhysBone of the avatar is exported with the object that switches it and whether it is enabled, so an animation can
turn it on and off. One whose object never shows is left out.

| VRChat | Exported |
| --- | --- |
| Root transform, ignore transforms, endpoint position | Yes |
| Multi-child type | Yes: ignore, first or average, for every bone that has several children |
| Version 1.0 and 1.1 | Yes: gravity is a force in 1.0 and a direction in 1.1 |
| Integration type: simplified or advanced | Yes. With "advanced", spring is the momentum and stiffness applies |
| Pull, spring / momentum, stiffness, gravity, gravity falloff, immobile (all motion or world) | Yes, with their curves |
| Radius | Yes, with its curve, in engine units |
| Limits: angle, hinge, polar | Yes, each as the shape it is, with the rotation of the limit and its curves |
| Stretch, squish, stretch motion | Yes, with their curves |
| Colliders: sphere, capsule, plane, inside bounds, bones as spheres | Yes |
| Allow collision (self, others) | Yes: the hands and fingers of the wearer and of players nearby push the bones |
| Allow grabbing and posing (self, others), snap to hand, grab movement | Yes. Taking hold of a bone is the game's part, see [The s&box runtime](sbox-runtime.md) |
| Is animated, reset when disabled | Yes |
| Parameter | `_IsGrabbed`, `_IsPosed`, `_Angle`, `_Stretch`, `_Squish` |

A bone that follows the player's body is never moved by a PhysBone. Its children still swing.

**How close the motion is.** 47 chains were played in Unity with the VRChat SDK and in the game with the same movement
(a metre sideways in a quarter of a second, then a quarter turn), and the bones' places compared at every frame, at 30,
60, 90, 120 and 144 frames a second. At 60, without colliders, a bone is off by under 0.03 of a bone's length on average
in nearly every chain. The largest gaps last a few frames, in the middle of the fastest movement: a pull and a spring
both at 0.8 (0.09 on average, 0.7 at most), stretch motion at one half (0.07, 0.9) and gravity falloff (0.05, 0.3).
Against colliders the bones come to rest in the same places, but may slide off one earlier or later than in VRChat.
What `_Angle`, `_Stretch` and `_Squish` give follows VRChat's documentation and was not compared.

## 8. Face

| VRChat | Exported |
| --- | --- |
| Lip sync by viseme blend shapes | The 15 morph names, in VRChat's order |
| Lip sync by a jaw bone or one blend shape | The bone with its two rotations, or the morph |
| Lip sync by parameter only | Nothing moves by itself; the animations get `Viseme` and `Voice` |
| Eyelids by blend shapes | The blink morph, and those for looking up and down. When the descriptor does not name a blink, a blend shape called `blink`, `blinking`, `vrc.blink`, `eyes_closed` or similar is used |
| Eyelids by bones | Their rotations: open, closed, looking up, looking down |
| Eye look | The eye bones with their rotations straight ahead, up, down, left and right, and the two sliders. An avatar without those settings gets small movements of its eye bones |
| VRCHeadChop | The bones, their scale and when it applies |

## 9. Constraints

VRChat's constraints and Unity's own become the same kind of entry: position, rotation, scale, parent, aim and look at.

| Setting | Exported |
| --- | --- |
| Weights, of the constraint and of each source | Yes, and an animation can change them |
| Values at rest, offsets, affected axes | Yes |
| Aim and up axes, world up type, up object, roll | Yes |
| Solve in local space, freeze to world, rebake when unfrozen | Yes (VRChat's only) |
| A source that is not on the avatar | Kept as a place in the world that does not move |
| Target transform | Yes |

The game works each bone out after the sources that hold it, so a chain of constraints settles in one frame. Where
constraints go round in a circle, the source that closes it is read as it was the frame before.

66 constraints, 38 of VRChat's and 28 of Unity's, were compared with the game the same way as the PhysBones: they agree
to a tenth of a millimetre and a twentieth of a degree. When the weights of an aim add up to less than 1, Unity aims at a
point drawn towards the middle of the world; the game aims at the sources.

## 10. Contacts

| VRChat | Exported |
| --- | --- |
| Senders and receivers: sphere, capsule, box | Yes |
| Collision tags | Yes, 16 at most |
| Receiver type: constant, on enter (with its least speed), proximity (with face proximity) | Yes |
| Allow self, allow others, local only | Yes |
| The shapes every avatar has on its head, torso, hands, fingers and feet | Yes, with VRChat's tags (`Head`, `HandL`, `FingerIndexR`, ...). Those the descriptor left empty are worked out from the bones |

Contacts and PhysBones of adult systems are left out, with what they drive. Nine receivers were compared with the SDK:
they start and stop touching at the same frame, with the same value inside.
