# Eye and face tracking

> **The separate BoxchatVR game is no longer online.** Since 20 December 2026, BoxchatVR is an addon for Facepunch's
> Sandbox: see [Wear your avatar in the normal Sandbox](sandbox-addon.md). This page describes the old game, for
> those who still have it.

With eye or face tracking (a headset that tracks the eyes, a face tracker, a webcam module...), your avatar in
**BoxchatVR** looks where you look, blinks when you blink and, on an avatar made for it, makes the faces you make. The
other players see it too. A small program hands the tracking to the game: the **BoxchatVR Face Bridge**. It takes it
from [VRCFaceTracking](https://github.com/benaclejames/VRCFaceTracking), the program you may already use for VRChat,
or, without it, from Steam Link on a Meta Quest Pro and from programs that send VRChat's own eye tracking OSC.

*[French version](face-tracking.fr.md)*

## What you need

- **BoxchatFaceBridge.exe**, from the [Releases](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases) page (the
  "BoxchatVR Face Bridge" release). One file, nothing to install. Windows may warn that it does not know the program:
  **More info > Run anyway**. Its source is in [FaceBridge~](../FaceBridge~/README.md).
- **Your tracking**, as for VRChat: see [your headset](#your-headset) below. VRCFaceTracking 5.1 or later works with
  every headset it has a module for.
- **Any avatar.** The eyes follow yours on every avatar. The mouth, cheeks, brows and the rest follow on an avatar set
  up for face tracking in VRChat (parameters such as `FT/v2/JawOpen`), exported with its menu.

## Steps

1. **Close VRChat**: it uses the same port as the bridge.
2. Start your tracking: **VRCFaceTracking**, with its OSC ports as they are (9000 out, 9001 in), or Steam Link's OSC
   (see [Meta Quest Pro](#meta-quest-pro)).
3. Start **BoxchatFaceBridge.exe** and leave its window open. Within a few seconds it says
   `Tracking: receiving from VRCFaceTracking, ... values.` (or `from Steam Link`...).
4. Start **BoxchatVR** and wear your avatar. The bridge says `Game: connected.`

Face tracking is on by default. In VR, it is **Face Tracking** in the VR settings of the menu.

## Your headset

### Meta Quest Pro

Two ways, pick one:

- **Steam Link, without VRCFaceTracking** (eyes and face). In Steam Link, show the **Advanced Settings**, then turn on
  **Enable OSC**, **Share eye tracking data** and **Share face tracking data**, and leave the **OSC Output Port** on
  **9015 (Custom)**, or on 9000 (VRChat). The bridge listens on both and says `receiving from Steam Link`.
- **VRCFaceTracking**, with the module for the way your Quest Pro connects, from its Module Registry: Quest Link or Air
  Link, Virtual Desktop, ALVR, or Steam Link (the LinkFT module). With LinkFT, VRCFaceTracking listens on port 9015
  itself: the bridge says `Port 9015 is taken` and reads VRCFaceTracking, which is fine.

With **ALVR** and no VRCFaceTracking, set its face tracking to **VRChat Eye OSC**: the eyes follow, the face does not
(that output carries only the eyes).

### HTC Vive (Vive Pro Eye, Vive Facial Tracker, Focus 3, XR Elite, Focus Vision)

Through **VRCFaceTracking**: install the module for your headset from its Module Registry (SRanipal for the Vive Pro Eye
and the Vive Facial Tracker, with VIVE's SRanipal runtime running; for a Focus 3, XR Elite or Focus Vision streamed to the
PC, the module VIVE's streaming software tells you to use for VRChat). When eyes and face move in VRCFaceTracking, they
move in the game.

### Other headsets

Any headset or tracker with a VRCFaceTracking module (Pico, Varjo, Bigscreen Beyond, webcams...) works the same way. A
program that sends VRChat's eye tracking OSC (`/tracking/eye/...`) or face tracking OSC (`/tracking/face/v1`) to port
9000 works without VRCFaceTracking.

Without VRCFaceTracking, the bridge sends the parameters VRCFaceTracking would, by the same formulas: an avatar made for
VRCFaceTracking's current parameters (`v2/...`) works. An older avatar made for its first parameters (`LeftEyeLid`,
`JawOpenApe`...) needs VRCFaceTracking.

## The bridge says

| Message | What to do |
| --- | --- |
| `Tracking: nothing received yet` | Start VRCFaceTracking (OSC ports 9000 out, 9001 in), or turn on Steam Link's OSC |
| `Tracking: silent` | It stopped, or its module stopped sending |
| `Tracking: receiving, but no eyes or face in it` | Something sends, but no tracking: check the module, or Steam Link's "Share" settings |
| `Game: not connected` | Start BoxchatVR; check that Face Tracking is on in its VR settings |
| `Port 9000 is taken` | VRChat or another OSC program runs. Close it, or tell the bridge where VRCFaceTracking sends: `BoxchatFaceBridge.exe --osc-port <port>` |
| `Port 9015 is taken` | VRCFaceTracking's Steam Link module has it: Steam Link goes through VRCFaceTracking, nothing to do |
| `Ports 8443 and 8080 are all taken` | Another program holds both. Close one: the game can only reach those two |

When VRCFaceTracking and Steam Link both send, VRCFaceTracking wins.

## What the others see

- **The eyes**: where you look and how open they are, on any avatar.
- **The face**: the face tracking parameters your avatar shares in VRChat, shared the same way. Parameters the avatar
  keeps local in VRChat stay local here too.

## Your privacy

The bridge only listens on your computer and refuses web pages. Nothing of your face leaves your computer but what the
game sends the players around you, as it does for your movements.
