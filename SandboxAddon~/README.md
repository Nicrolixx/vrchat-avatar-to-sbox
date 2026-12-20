# BoxchatVR, the addon for the normal Sandbox

Lets players wear their VRChat avatar in Facepunch's own **Sandbox**, on any server that has this addon. The host
enables it ([BoxchatVR on the Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3857956365)); the players who join get it by themselves. How to use it, as a player or as a host:
[Wear your avatar in the normal Sandbox](../Documentation~/sandbox-addon.md).

## Layout

| Path | What it is |
| --- | --- |
| `vrchat_avatars.sbproj` | The addon's project: `Type` is `addon`, its parent is `facepunch.sandbox` |
| `Assets/vrc_avatars/VrcAvatars.csx` | Our avatar, the other players', the messages between them, the menu |
| `Assets/vrc_avatars/VrcAvatarModel.csx` | Reads a `.vrcsandbox` file into a model, a little every frame |
| `Assets/vrc_avatars/VrcAvatarView.csx` | Puts it on a player's body: toggles, mouth, eyelids, what swings |
| `Assets/vrc_avatars/VrcVr.csx` | VR: the headset's view, the controllers, and the bodies of the players in VR |
| `Assets/shaders/vrc_avatar/vrc_toon_sandbox.shader` | The exporter's `vrc_toon.shader`, with shapes read from a texture |
| `tools/make_shader.py` | Makes that shader from the exporter's: `make_shader.py <vrc_toon.shader> <vrc_toon_sandbox.shader>` |

Addons cannot contain compiled C#, only `.csx` scripts. A method is only compiled the first time it runs: after a
change, go through the menu, a toggle and a second player, and read the console.

## Try a change

Open the project in the s&box editor (the shader takes a few minutes to compile the first time), put a `.vrcsandbox`
file in `data/facepunch/sandbox/avatars` of the s&box folder, press play and load `scenes/sandbox.scene`.
`sbox.exe -joinlocal` joins as a second player. That player does not get the shader of an addon that is not published,
and so sees no avatar.

VR can be tried without a headset: set `Pretend` on the `VrcVr` system's `Devices` from a test, and fill in its places and
buttons. Nothing in the addon sets it.
