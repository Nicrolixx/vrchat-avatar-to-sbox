# VRChat avatar to S&box

Wear your VRChat avatar in [s&box](https://sbox.game), in Facepunch's own **Sandbox**, and let the other players see it,
without knowing anything of s&box. A Unity window exports the avatar in one click, and the **[BoxchatVR](https://steamcommunity.com/sharedfiles/filedetails/?id=3857956365)** addon
puts it on you, on any server whose host enabled it.

**[Wear your avatar in Sandbox](Documentation~/sandbox-addon.md)** ([French version](Documentation~/sandbox-addon.fr.md)) ·
**[Download](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases/latest)**

## How it goes

| | |
| --- | --- |
| **1. Install** | Import the `.unitypackage` from the [latest release](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases/latest) into your avatar's Unity project (Unity 2022.3 with the VRChat Avatars SDK, as for an upload) |
| **2. Export** | In Unity, **Tools > VRChat to s&box > Export Avatar**. Choose **Sandbox (VRChat Avatars addon)**, press **Export** |
| **3. Wear** | In Sandbox, on a server with the addon, open the inspect menu, then **VRChat Avatar**, and pick yours |

**That file is not encrypted**: the players of the server receive your avatar, made lighter. Only use an avatar you may
share that way. The licence of an avatar or clothes you bought often says where they can go.

## The old BoxchatVR game

Until 20 December 2026, BoxchatVR was a game of its own, with full-body VR, face tracking, and avatars encrypted on the
Workshop. **It is no longer online**: its Workshop page is now the addon. What follows, up to "Your avatar stays yours",
describes that game, for those who still have it and for developers.

**[Step-by-step guide](Documentation~/guide.md)** · **[French version](Documentation~/guide.fr.md)** ·
**[How your avatar is protected](Documentation~/security.md)** ([French version](Documentation~/security.fr.md)) ·
**[Play without a headset](Documentation~/play-without-a-headset.md)** ([French version](Documentation~/play-without-a-headset.fr.md)) ·
**[Eye and face tracking](Documentation~/face-tracking.md)** ([French version](Documentation~/face-tracking.fr.md)) ·
[Releases](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases)

![An avatar exported with this package, worn in BoxchatVR](Documentation~/images/hero.png)

### How it went

| | |
| --- | --- |
| **1. Install** | Import the `.unitypackage` from the [Releases](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases) into your avatar's Unity project (Unity 2022.3 with the VRChat Avatars SDK, as for an upload) |
| **2. Export** | Start BoxchatVR once, then in Unity **Tools > VRChat to s&box > Export Avatar**. Pick the texture quality and the outfits to keep, press **Export** |
| **3. Try** | Press **Open BoxchatVR**: its Avatars menu opens on your avatar. **Try it**: only you see it. **H** opens your avatar's own menu |
| **4. Publish** | **Publish on the Workshop**. The game encrypts the avatar, then s&box's publish window opens: leave it **Unlisted** and press the button |
| **5. Wear** | **Wear**. The players around you see your avatar: their game gets the key from yours |

<img src="Documentation~/images/unity-window.png" width="420" alt="The export window with the example avatar"> <img src="Documentation~/images/game-expressions.png" width="420" alt="The avatar's menu in the game">

Nothing leaves your computer until you press Publish in the game, and nothing is published without that click. Only
publish what you may share: the licence of an avatar or clothes you bought often says where they can go.

### Eye and face tracking

With eye or face tracking, your avatar looks where you look, blinks when you blink and, when it is set up for face
tracking in VRChat, makes the faces you make, and the other players see it. Run the **BoxchatVR Face Bridge**
(`BoxchatFaceBridge.exe`, in the Releases) next to the game: it hands the tracking to the game, which can't receive it
directly. It takes it from [VRCFaceTracking](https://github.com/benaclejames/VRCFaceTracking) (any headset or tracker it
has a module for: Quest Pro, HTC Vive, Pico, Varjo...) or, without VRCFaceTracking, from Steam Link on a Quest Pro and
from programs that send VRChat's own eye and face tracking OSC. Steps in
[Eye and face tracking](Documentation~/face-tracking.md), source in [FaceBridge~](FaceBridge~/README.md).

### Your avatar stays yours

- The file on the Steam Workshop is encrypted (ChaCha20 with HMAC-SHA256). Its key is **never** in the item.
- Your game gives the key only to the players in your game, sealed for each one (X25519), while you wear the avatar.
- Only the owner of the item can wear it: anyone else wearing it is shown in the default body.
- No name from your Unity project goes into the file, and nothing readable is written on the other players' disks.

What this does not stop, as in any game: a player with a modified game who meets you can keep what their computer draws.
All of it, honestly, in [How your avatar is protected](Documentation~/security.md).

## What comes along

| | Converted | Not converted |
| --- | --- | --- |
| **Body** | Meshes, skeleton, blend shapes, also what is hidden and a toggle can show | Objects tagged EditorOnly |
| **Materials** | Poiyomi Toon, lilToon, Unity's Standard. The report says, material by material, what is only close | Other shaders keep their colour, opacity and relief. AudioLink, effects that read the screen |
| **Menu** | Toggles, radials, puppets, gestures and faces: the FX layers and their parameters, synced to the other players | VRChat's locomotion layers, poses and emotes: the game animates the body |
| **Movement** | PhysBones with grabbing and posing, constraints, contacts, eye look, blinking, lip sync | Audio, particles, lights, Udon, face tracking hardware |
| **Build tools** | What VRCFury, NDMF and others build at upload | Avatar optimizers are left out unless you ask for them |

Adult systems and what is named as such are always left out: there is no option to bring them in.

The details, property by property: [Conversion reference](Documentation~/conversion-reference.md) and
[Toggles, gestures and expressions](Documentation~/expressions.md).

## Install

You need the Unity project of your avatar and s&box. Pick **one** of these:

- **`.unitypackage`.** Download it from the [Releases](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases)
  page, then in Unity: Assets > Import Package > Custom Package.
- **VRChat Creator Companion.** Once the listing is online, add
  `https://nicrolixx.github.io/vrchat-avatar-to-sbox/index.json` under Settings > Packages > Add Repository,
  then add "VRChat avatar to S&box" to your project. A copy installed from the `.unitypackage` is taken away.
- **Unity's Package Manager.** Window > Package Manager > + > Add package from disk, with the `package.json` of a
  download of this repository.

The window speaks English and French. Unity looks once a day for a newer version and offers to install it.

## Good to know

- **Size matters to the others**: every player who sees you downloads the avatar, and BoxchatVR takes 300 MB at most.
  The example avatar, with its whole wardrobe (72 meshes), is 297 MB with standard textures, 117 MB with light ones, and
  71 MB with four menus unticked. Start with light textures.
- It costs little to draw: about 1 ms of GPU for the example avatar seen close up on a desktop RTX 4090 (896×621 view).
  A headset draws many more pixels.
- The build tools may save some assets of your project again (menus, parameters, controllers) with the content they
  already had. Work on a copy if that matters to you.
- Tested on Windows with one real avatar (VRCFury, Poiyomi Toon, 543,000 triangles with all its outfits) and a small
  made-up one, Unity 2022.3.22f1, VRChat SDK 3.10.5, s&box 26.12.17. Not yet tested in a headset with a second player
  over Steam. Expect rough edges and say so in an [issue](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/issues),
  with the full report the window gives.

## For game developers

Any s&box game can take avatars from this window: it writes one small file, see [The game folder](Documentation~/game-folder.md).
The package also ships the run-time code that puts an avatar on a player (rig, PhysBones, constraints, contacts, face,
expressions) and the toon shader: they compile on their own in any s&box project. Under **Advanced**, the window
exports into an s&box project as compiled assets, or uploads to an avatar server a group hosts. Everything also runs
from the [command line](Documentation~/command-line.md).

```csharp
var definition = ResourceLibrary.Get<VrcAvatarDefinition>( "avatars/myavatar/myavatar.vrcav" );
var rig = new VrcAvatarRig( VrcAvatarBody.From( definition ), bodyRenderer );   // the player's SkinnedModelRenderer
```

[The s&box runtime](Documentation~/sbox-runtime.md) has the API and a complete system.

## Documentation

| Page | What you find there |
| --- | --- |
| [Step-by-step guide](Documentation~/guide.md) · [French version](Documentation~/guide.fr.md) | From Unity to the Workshop, with pictures |
| [Wear your avatar without a headset](Documentation~/play-without-a-headset.md) · [French version](Documentation~/play-without-a-headset.fr.md) | BoxchatVR on a screen: the keys, the menus, playing with others |
| [Wear your avatar in the normal Sandbox](Documentation~/sandbox-addon.md) · [French version](Documentation~/sandbox-addon.fr.md) | The BoxchatVR addon: for players and for hosts |
| [How your avatar is protected](Documentation~/security.md) · [French version](Documentation~/security.fr.md) | Encryption, keys, checks, and the limits |
| [Getting started](Documentation~/getting-started.md) | The window, part by part, and the way into an s&box project |
| [Troubleshooting](Documentation~/troubleshooting.md) | Symptoms, causes and fixes |
| [Conversion reference](Documentation~/conversion-reference.md) | What each material and PhysBone property becomes |
| [Toggles, gestures and expressions](Documentation~/expressions.md) | What is converted of the FX controller and the menu |
| [Command line](Documentation~/command-line.md) | Batch exports |
| [The game folder](Documentation~/game-folder.md) | Making your game take avatars |
| [The s&box runtime](Documentation~/sbox-runtime.md) | The rig's API, a complete avatar system, performance |
| [File formats](Documentation~/file-formats.md) and [the avatar bundle](Documentation~/bundle-format.md) | The exported files, field by field and byte by byte |
| [Avatar servers](Documentation~/avatar-server.md) | Uploading to a server a group hosts |
| [Eye and face tracking](Documentation~/face-tracking.md) · [French version](Documentation~/face-tracking.fr.md) | VRCFaceTracking, Steam Link and VRChat's tracking OSC in the game, with the Face Bridge; Quest Pro and HTC headsets |
| [Development](Documentation~/development.md) | Repository layout, tests, building and releasing |
| [Changelog](CHANGELOG.md) | What changed in each version |

## Licence and credits

[MIT](LICENSE.md), Copyright (c) 2026 Nicrolixx. The example avatar in the pictures belongs to its owner and is not
part of this repository: only the pictures are.

- The VRC Toon shader follows the maths of the [Poiyomi Toon Shader](https://github.com/poiyomi/PoiyomiToonShader)
  (MIT, Copyright (c) 2026 Poiyomi Labs) and of [lilToon](https://github.com/lilxyzw/lilToon) (MIT, Copyright (c)
  2020-2026 lilxyzw). Their licences are reproduced in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
- VRCFury, NDMF and the VRChat SDK are not included and none of their code is copied: the exporter calls them, when
  they are installed, through the VRChat SDK's public build entry point.
- The Face Bridge talks to [VRCFaceTracking](https://github.com/benaclejames/VRCFaceTracking) in OSC and matches its
  parameter names by the same rules. To work without it, it rewrites VRCFaceTracking's parameter formulas (Apache 2.0)
  and the Steam Link mapping of [LinkFT](https://github.com/ykeara/LinkFT) (MIT, Copyright (c) 2023 ykeara); their
  licences are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). None of their code is included.
- BoxchatVR is a VR fork of Facepunch's Sandbox game mode (MIT), after chesiren's Sandbox VR.

This project is not affiliated with VRChat, Facepunch, Poiyomi, lilxyzw or VRCFury.

*This repository was formerly `vrchat-to-sbox-avatar-exporter`.*
