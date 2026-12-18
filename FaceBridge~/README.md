# BoxchatVR Face Bridge

Eye and face tracking from [VRCFaceTracking](https://github.com/benaclejames/VRCFaceTracking) for BoxchatVR, the s&box
game. VRCFaceTracking sends its values in OSC over UDP, as to VRChat, and an s&box game can't open a UDP socket: this
small program takes them and hands them to the game over a WebSocket on this machine (`ws://localhost:8443/face`, or
8080 when 8443 is taken: s&box lets a game reach this machine on those ports only).

How to use it: **[Eye and face tracking](../Documentation~/face-tracking.md)** ([French version](../Documentation~/face-tracking.fr.md)).

```
BoxchatFaceBridge [--osc-port 9000] [--vrcft-port 9001] [--game-port 8443]
```

## How it works

- With no VRChat running, VRCFaceTracking reads no avatar and sends nothing. The bridge sends it
  `/vrcft/settings/forceRelevant` (true) every two seconds, on its "OSC in" port, so that it sends every parameter
  under its default name (`v2/JawOpen`, `v2/EyeX`, `EyeTrackingActive`...).
- VRCFaceTracking then sends most names twice at the same address, as a bool and as a float: the bridge keeps the
  float. The game works out an avatar's binary parameters (`FT/v2/JawOpen1`, `2`, `4`...) itself, with
  VRCFaceTracking's own arithmetic.
- The bridge listens on this machine only (IPv4 and IPv6 loopback). A web page could open a WebSocket to `localhost`:
  browsers always send an `Origin` header and s&box does not, so any request with one is refused.

Messages to the game, text, one kind per message:

| Message | Meaning |
| --- | --- |
| `h TAB boxchatvr-face TAB 1` | Hello and protocol version, first |
| `v` then lines `name TAB value` (`TAB b` after a bool) | What changed, about every 11 ms; everything on connect |
| `s TAB <ms since VRCFaceTracking last sent, -1 never> TAB <names>` | Status, every 500 ms |

| File | What it does |
| --- | --- |
| `src/BoxchatFaceBridge/Osc.cs` | Reads OSC messages and bundles, one float, int or bool per message; anything else is skipped |
| `src/BoxchatFaceBridge/FaceValues.cs` | The latest value of each name, each change numbered, so each game gets what changed since its last message |
| `src/BoxchatFaceBridge/GameLink.cs` | A WebSocket server on a `TcpListener`: no HTTP.sys, no administrator rights |
| `src/BoxchatFaceBridge/Program.cs` | Starts it all, asks VRCFaceTracking for everything, prints a line when the state changes |

## Build

.NET 10 SDK, no other dependency.

```bash
dotnet test tests/BoxchatFaceBridge.Tests
powershell -File publish.ps1     # dist/BoxchatFaceBridge.exe: one file, the runtime inside, trimmed (about 13 MB)
```
