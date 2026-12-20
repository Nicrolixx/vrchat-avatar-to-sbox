# Getting started

The window, part by part: from your avatar's scene to the avatar in the game. The second half of the page is for
developers who export into an s&box project.

Written from version 0.2.0, on Unity 2022.3.22f1 with VRChat SDK 3.10.5.

## Before you start

- The Unity project of your avatar, in the state you would upload it from: Unity 2022.3, the VRChat Avatars SDK and what
  the avatar uses (VRCFury, Poiyomi Toon...).
- s&box, with a game that takes avatars. **Start that game once**: it makes the folder where Unity leaves the avatar.
- The right to use the avatar this way. Read the licence of what you bought before you publish it.
- Some room on the disk: up to three times the avatar's size while it is exported. The window checks.

## 1. Install the exporter

Download `VRChatAvatarToSbox-<version>.unitypackage` from the
[Releases](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases) page. In Unity: Assets > Import Package >
Custom Package, pick the file, Import. The other ways are in the [README](../README.md#install); use only one.

Check: a `Tools > VRChat to s&box` menu appears. If not, see
[Troubleshooting](troubleshooting.md#the-tools--vrchat-to-sbox-menu-does-not-appear).

## 2. The window

Open the avatar's scene, then Tools > VRChat to s&box > Export Avatar. A right-click on the avatar in the hierarchy >
Export avatar to s&box does the same. Looking changes nothing in your scene.

**Your avatar.** The window takes the avatar of the open scene. With several, pick one in the list, drag it in, or select
it and press "Use the selected object". Drag on the picture to turn the avatar; "Full" and "Bust" choose how much of it
shows; "Use an image..." takes a picture of your own. That picture is the avatar's card in the game.

**What to know first.** Under the avatar, the window lists what it noticed, with why it matters and a button that shows or
fixes it. Red must be solved first. Yellow and blue are for you to know: the export works.

| It says | What to do |
| --- | --- |
| The avatar has no humanoid rig | Set the rig of its model to Humanoid. The button selects the model |
| The view point is not set | Set View Position in the avatar's descriptor: the game puts your eyes there |
| Objects with a missing script | A tool the avatar was made with is not in the project. Install it |
| Objects without their mesh, without a material | Those are left out |
| Simplified materials | Their shader is neither Poiyomi, lilToon nor Standard: colour, opacity and relief are kept |
| A heavy avatar, a large download, too large for the game | Untick outfits, choose lighter textures |
| The game was not found | Start it once, or choose its `avatars/import` folder |
| A newer version of the exporter | The button installs it. Unity looks for one once a day |

**What is exported.** Three texture qualities, with the size to expect from each: light (1024 pixels at most), standard
(2048), high (4096). The estimate was within 6 % on the test avatar; after a first export it is corrected by the real
size. "Outfits and toggles" lists the avatar's menu. What you untick is not in the avatar's menu in the game, and what
only it shows is not exported. Entries recognised as adult are always left out.

**Where it goes.** The game's name. With several games, pick one.

**Advanced.** The file's name, the exact texture size, and the options below. "Back to the usual options" undoes it all.

| Option | Usual | Effect |
| --- | --- | --- |
| Export the menu, gestures and faces | on | Off, the avatar is exported in its default outfit, without its menu: much smaller |
| Build the avatar like an upload | on | Runs VRCFury, NDMF plugins and the other VRChat build tools on the copy |
| Let avatar optimizers run | off | d4rk Avatar Optimizer, AAO and TexTransTool rewrite the materials, which hides them from the conversion |
| Start in the default outfit | on | The avatar starts as it loads in VRChat. Off, as it stands in the scene |
| Export blend shapes | on | Faces, visemes, blinking |
| Take a picture of the avatar | on | The card's picture |

Your choices are remembered for each avatar.

## 3. Export

Press **Export**. The bar says which of the seven steps runs. **Cancel** stops between two steps and leaves nothing behind:
no object in the scene, no temporary file, and the avatar you exported before is still there. The build tools of VRChat
cannot be interrupted, so that step may take a moment to stop. The test avatar, a very large one, takes two to three
minutes.

The result page shows the size and the counts. "Not quite as in VRChat" lists each material that is only close, and what
it lost. You can still turn the avatar and take the picture again.

Press **Open the game**. If s&box is already running, nothing is started: go to the game, its avatar menu has opened on
your avatar. Trying it on and publishing it are buttons there.

Exporting again under the same name replaces the one that waits. After a change of outfit or texture, that is all there is
to do.

## For developers: into an s&box project

Under **Advanced**, "Export to" > **s&box project**, then pick the folder that holds the `.sbproj` file. The menu and its
toggles are not part of this export: it writes the outfit the avatar starts in.

```
Assets/avatars/<name>/<name>.vrcav        the avatar description
Assets/avatars/<name>/<name>.vmdl, .dmx   the model
Assets/avatars/<name>/materials/*.vmat    the materials
Assets/avatars/<name>/textures/*          their textures
Assets/avatars/<name>/thumbnail.png       its picture
Assets/shaders/avatar/vrc_toon.shader     the toon shader          (when it is not there)
Code/Avatar/                              the avatar runtime       (when it is not there)
```

**Close the s&box editor while you export**: materials it asks for before they are compiled stay red until it is
restarted. The files are written aside first: a cancelled or failed export leaves the project as it was.

Then open the project in the s&box editor, which compiles the model and the materials; a large avatar takes a minute or
two. Check:

- The code compiles. It has no dependency on your game.
- In the asset browser, `avatars/<name>/<name>.vmdl` shows the avatar with its materials, in its rest pose.
- No material is a red and black checker. If all are, see
  [Troubleshooting](troubleshooting.md#the-sbox-editor-cannot-compile-any-material).

The package brings the rig, not the game logic: your game decides who wears what.
[The s&box runtime](sbox-runtime.md) has the API and a complete system: one rig per player, the choice synced to the
others, the head hidden for a VR player.

Check in play mode, in third person: the avatar stands where the body stood and the body is no longer drawn; a held tool
sits in the avatar's hand; hair and clothes swing; the eyes blink and the mouth moves with the voice.

After updating the exporter, tick "Update the toon shader and the avatar code in the project" for one export.
