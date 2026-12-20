# Changelog

All notable changes to the VRChat to s&box Avatar Exporter. Versions follow [semantic versioning](https://semver.org).

## 0.3.0 - 2026-12-20

- **The normal Sandbox.** "Sandbox (VRChat Avatars addon)" is in the list of games: the avatar is made lighter and left
  where the addon finds it, without BoxchatVR. `-avatarGame sandbox` does it from the command line. That file is **not**
  encrypted and goes to the players of the server: see `Documentation~/sandbox-addon.md`.
- **Updates by itself.** Unity looks once a day for a newer version, and one button installs it, in `Assets` as in `Packages`
  (Creator Companion). The download is checked against the published hash, and the installed version comes back if
  anything goes wrong. `Tools > VRChat to s&box > Look for updates` looks now; the entry below it stops the daily look.

## 0.2.0 - 2026-12-17

For people who make avatars and know nothing of s&box: the avatar goes straight into the game, with its menu.

Checked with one real avatar (VRCFury, Poiyomi Toon, 543,000 triangles with its outfits) from the command line, and with
a made-up one through the window, on Unity 2022.3.22f1 with VRChat SDK 3.10.5.

The repository is now [VRChat avatar to S&box](https://github.com/Nicrolixx/vrchat-avatar-to-sbox) and the package id
`com.nicrolixx.vrchat-avatar-to-sbox`. If you added 0.1.0 through the Package Manager, remove it before adding this
version; a `.unitypackage` install is updated in place.

### The window

- **Made anew.** The avatar of the open scene with its picture, what is exported, where it goes, and one button. In
  English and French, for both of Unity's skins. Also in the hierarchy's menu: right-click > Export avatar to s&box.
- **Checks before the export**, each with why it matters and a button that shows or fixes it: rig, view point, missing
  scripts, meshes and materials, approximated shaders, triangles, bones, size, disk, the game. Only what makes an export
  impossible stops it.
- **Outfits and toggles**: the avatar's menu as a list. What is unticked is not exported, nor what only it shows.
- **Texture quality** in three steps, with the size to expect from each.
- **Cancel** works at each step. A cancelled or failed export leaves nothing in the scene, the project or the Temp folder,
  and keeps the avatar exported before. So does a load of the editor's code in the middle.
- **After the export**: size and counts, what is not quite as in VRChat in plain words, material by material, and a
  button that starts the game. The game's avatar menu opens on the avatar.
- **The picture** can be turned, taken closer, taken again after the export, or replaced by an image.
- Choices are remembered for each avatar. Exporting into an s&box project and to an avatar server are under "Advanced".

### The export

- **Toggles, gestures and faces**: the FX layers, the expression parameters and the menu are exported and play in the
  game. See `Documentation~/expressions.md`. Adult systems are left out, without an option to bring them in.
- **Export to a game of this machine** (`-avatarGame <folder|auto>`): the bundle and its picture are left in the data
  folder of an s&box game that takes avatars, found in the Steam libraries. See `Documentation~/game-folder.md`.
- **Avatar bundle** (`-avatarBundle <file>`): the avatar as one binary file that a game builds in memory. Names from the
  Unity project are replaced by numbers. See `Documentation~/bundle-format.md`.
- **Upload to an avatar server** (`-avatarServer <address>`). Unity is linked to a player's account with a code typed in
  the game. See `Documentation~/avatar-server.md`.
- **Materials**: much more of Poiyomi Toon, lilToon and Standard is converted.
- **Constraints, contacts and the rest of PhysBones**: VRChat's and Unity's constraints, contact senders and receivers with
  the shapes every avatar has, PhysBone stretch, squish, limit rotation curves, permissions and parameters, eye look and
  eyelid rotations, jaw lip sync and VRCHeadChop.
- New on the command line: `-avatarCheck`, `-avatarQuality`, `-avatarExclude`, `-avatarNoMenu`, `-avatarShowInGame`,
  `-avatarPictureAngle`, `-avatarPictureBust`, `-avatarPictureFile`.
- Tangents are made perpendicular to their normals.
- Fixed: a texture slot without a texture was written as a colour in the `.vmat`, which s&box compiles to a nearly
  black, nearly transparent pixel. Cutout parts without a main texture vanished and masks read as zero (no specular,
  rim light or matcap). Export again to get the fix.

### The package

- Can be installed by the VRChat Creator Companion once its listing is online (`Tools~/build_vpm.py`).
- `Tests~/`: tests that drive the window.

### s&box runtime

- **Breaking:** `VrcAvatarRig.Update` takes a `VrcAvatarFrame` instead of three booleans.
- PhysBones are simulated anew, compared with the VRChat SDK in Unity's play mode; hinge and polar limits are no longer
  held as a cone; hands push, hold and pose them. Constraints and contacts work. The eyes look around.
- **Toggles, gestures and faces at run time**: `VrcExpressions` plays the exported menu and FX controller for one
  player. Your game gives it the player through `IVrcWearer` (is it ours, where is its body, two synced values). See
  `Documentation~/sbox-runtime.md`. The runtime files no longer depend on any particular game: built alone against s&box
  26.12.15b's assemblies, with only the usual global usings, they compile.
- Feet stand where the body's feet do, whatever the length of the avatar's legs.
- **Breaking:** `VrcAvatarRig` now takes a `VrcAvatarBody` instead of a `VrcAvatarDefinition`: use
  `new VrcAvatarRig( VrcAvatarBody.From( definition ), body )`. `SceneModel` became `SceneModels`. Turn on "Update
  the toon shader and avatar code in the project" for one export to get the new files, then adapt your call.
- New `VrcAvatarBody` and `VrcAvatarInfo`: an avatar as the rig wears it, compiled or built in memory.
- New `VrcAvatarBundle` (reads and checks a bundle) and `VrcAvatarBuilder` (makes its textures, materials and
  models in memory, as several models of at most 256 bones that share one skeleton).

## 0.1.0 - 2026-12-09

First public release. Checked with one avatar (VRCFury, Poiyomi Toon, 101 PhysBones) on Unity 2022.3.22f1 and s&box
26.12.08a, on a flat screen. Not tested in a VR headset or with a second player.

### Exporter (Unity)

- Export window (Tools > VRChat to s&box > Export Avatar) and batch entry point (`VRChatToSbox.BatchExport.Run`).
- The avatar is copied and built like a VRChat upload (VRCFury, NDMF and the other build hooks, through the VRChat
  SDK's entry point); the avatar in the scene is not modified.
- The FX controller is played to its resting state with the expression parameters at their defaults, so the exported
  outfit is the avatar's default one.
- Model written as Valve DMX with sparse blend shapes, and a `.vmdl` that points at it.
- Poiyomi Toon 10.x (9.x as a fallback), locked or not, converted to the VRC Toon shader: rendering mode, colour,
  alpha mask, colour adjust and hue shift, normal map, ramp or two-tone shading, light floor and cap, emission, rim
  lighting, two matcaps, reflections and specular. lilToon and other shaders get a basic conversion.
- PhysBones and their colliders, visemes and the blink blend shape written to the `.vrcav` avatar description.
- Installs from a `.unitypackage` (into `Assets/`) or through the Package Manager (into `Packages/`).

### s&box runtime

- `vrc_toon.shader`: a Slang surface shader for the Borealis renderer that follows Poiyomi Toon 10.0.32's maths.
- `VrcAvatarDefinition`, `VrcAvatarRig` (retargeting, arm IK, eye anchoring, head hiding, blinking, lip sync) and
  `VrcPhysBoneChain` (PhysBone simulation).
