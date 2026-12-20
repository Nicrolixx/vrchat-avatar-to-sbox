# BoxchatVR Face Bridge

> **The separate BoxchatVR game is no longer online.** Since 20 December 2026, BoxchatVR is an addon for Facepunch's
> Sandbox: see [Wear your avatar in the normal Sandbox](../Documentation~/sandbox-addon.md). This page describes the old game, for
> those who still have it.

Eye and face tracking for BoxchatVR, the s&box game, from
[VRCFaceTracking](https://github.com/benaclejames/VRCFaceTracking), from Steam Link (Meta Quest Pro) or from any program
that sends VRChat's own eye and face tracking OSC. They all send OSC over UDP, as to VRChat, and an s&box game can't open
a UDP socket: this small program takes it and hands it to the game over a WebSocket on this machine
(`ws://localhost:8443/face`, or 8080 when 8443 is taken: s&box lets a game reach this machine on those ports only).

How to use it: **[Eye and face tracking](../Documentation~/face-tracking.md)** ([French version](../Documentation~/face-tracking.fr.md)).

```
BoxchatFaceBridge [--osc-port 9000] [--vrcft-port 9001] [--steamlink-port 9015] [--game-port 8443]
```

## How it works

- With no VRChat running, VRCFaceTracking reads no avatar and sends nothing. The bridge sends it
  `/vrcft/settings/forceRelevant` (true) every two seconds, on its "OSC in" port, so that it sends every parameter
  under its default name (`v2/JawOpen`, `v2/EyeX`, `EyeTrackingActive`...).
- VRCFaceTracking then sends most names twice at the same address, as a bool and as a float: the bridge keeps the
  float. The game works out an avatar's binary parameters (`FT/v2/JawOpen1`, `2`, `4`...) itself, with
  VRCFaceTracking's own arithmetic.
- Without VRCFaceTracking, the bridge reads what other programs send VRChat, and turns it into the parameters
  VRCFaceTracking would send, by its formulas (`UnifiedFace.cs`), so the game sees no difference:
  - **Steam Link** (Quest Pro), on its "Custom" port 9015 or its VRChat port 9000: `/sl/eyeTrackedGazePoint` and Meta's
    face expressions `/sl/xrfb/facew/...`, mapped and corrected as [LinkFT](https://github.com/ykeara/LinkFT),
    VRCFaceTracking's Steam Link module, does.
  - **VRChat's eye tracking OSC**, `/tracking/eye/...` (all its forms: angles, vectors, one or both eyes, how closed).
  - **VRChat's face tracking OSC**, `/tracking/face/v1`: a 102-byte blob, the eyes then the 88 Unified Expressions.
- VRCFaceTracking wins: while its `/avatar/parameters/...` come, and for two seconds after, the other sources are left
  alone (VRCFaceTracking sends `/tracking/eye/...` itself). A source that says nothing for a second stops tracking: its
  switch (`EyeTrackingActive`, `ExpressionTrackingActive`) goes off and the face goes back to rest.
- The bridge listens on this machine only (IPv4 and IPv6 loopback). A web page could open a WebSocket to `localhost`:
  browsers always send an `Origin` header and s&box does not, so any request with one is refused.

Messages to the game, text, one kind per message:

| Message | Meaning |
| --- | --- |
| `h TAB boxchatvr-face TAB 1` | Hello and protocol version, first |
| `v` then lines `name TAB value` (`TAB b` after a bool) | What changed, about every 11 ms; everything on connect |
| `s TAB <ms since a tracking program last sent, -1 never> TAB <names>` | Status, every 500 ms |

| File | What it does |
| --- | --- |
| `src/BoxchatFaceBridge/Osc.cs` | Reads OSC messages and bundles: floats, ints, a bool or a blob; anything else is skipped |
| `src/BoxchatFaceBridge/NativeSources.cs` | Steam Link and VRChat's tracking OSC, turned into Unified Expressions and eyes |
| `src/BoxchatFaceBridge/UnifiedFace.cs` | The Unified Expressions and the parameters VRCFaceTracking makes of them |
| `src/BoxchatFaceBridge/FaceValues.cs` | The latest value of each name, each change numbered, so each game gets what changed since its last message |
| `src/BoxchatFaceBridge/GameLink.cs` | A WebSocket server on a `TcpListener`: no HTTP.sys, no administrator rights |
| `src/BoxchatFaceBridge/Program.cs` | Starts it all, asks VRCFaceTracking for everything, picks the source, prints a line when the state changes |

## Build

.NET 10 SDK, no other dependency.

```bash
dotnet test tests/BoxchatFaceBridge.Tests
powershell -File publish.ps1     # dist/BoxchatFaceBridge.exe: one file, the runtime inside, trimmed (about 13 MB)
```
