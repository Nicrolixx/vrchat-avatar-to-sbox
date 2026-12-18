# Eye and face tracking

With eye or face tracking (a headset that tracks the eyes, a face tracker, a webcam module...), your avatar in
**BoxchatVR** looks where you look, blinks when you blink and, on an avatar made for it, makes the faces you make. The
other players see it too. It works with [VRCFaceTracking](https://github.com/benaclejames/VRCFaceTracking), the
program you may already use for VRChat, and a small program that hands its values to the game: the **BoxchatVR Face
Bridge**.

*[French version](face-tracking.fr.md)*

## What you need

- **VRCFaceTracking** with the module of your hardware, working as it does for VRChat.
- **BoxchatFaceBridge.exe**, from the [Releases](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases) page (the
  "BoxchatVR Face Bridge" release). One file, nothing to install. Windows may warn that it does not know the program:
  **More info > Run anyway**. Its source is in [FaceBridge~](../FaceBridge~/README.md).
- **Any avatar.** The eyes follow yours on every avatar. The mouth, cheeks, brows and the rest follow on an avatar set
  up for face tracking in VRChat (parameters such as `FT/v2/JawOpen`), exported with its menu.

## Steps

1. **Close VRChat**: it uses the same port as the bridge.
2. Start **VRCFaceTracking**. Leave its OSC ports as they are (9000 out, 9001 in).
3. Start **BoxchatFaceBridge.exe** and leave its window open. Within a few seconds it says
   `VRCFaceTracking: receiving, ... values.`
4. Start **BoxchatVR** and wear your avatar. The bridge says `Game: connected.`

Face tracking is on by default. In VR, it is **Face Tracking** in the VR settings of the menu.

## The bridge says

| Message | What to do |
| --- | --- |
| `VRCFaceTracking: nothing received yet` | Start VRCFaceTracking, check that its OSC ports are 9000 (out) and 9001 (in) |
| `VRCFaceTracking: silent` | It stopped, or its module stopped sending |
| `Game: not connected` | Start BoxchatVR; check that Face Tracking is on in its VR settings |
| `Port 9000 is taken` | VRChat or another OSC program runs. Close it, or tell the bridge VRCFaceTracking's port: `BoxchatFaceBridge.exe --osc-port <port>` |
| `Ports 8443 and 8080 are all taken` | Another program holds both. Close one: the game can only reach those two |

## What the others see

- **The eyes**: where you look and how open they are, on any avatar.
- **The face**: the face tracking parameters your avatar shares in VRChat, shared the same way. Parameters the avatar
  keeps local in VRChat stay local here too.

## Your privacy

The bridge only listens on your computer and refuses web pages. Nothing of your face leaves your computer but what the
game sends the players around you, as it does for your movements.
