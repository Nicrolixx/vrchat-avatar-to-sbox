# From VRChat to s&box, step by step

> **The separate BoxchatVR game is no longer online.** Since 20 December 2026, BoxchatVR is an addon for Facepunch's
> Sandbox: see [Wear your avatar in the normal Sandbox](sandbox-addon.md). This page describes the old game, for
> those who still have it.

Everything a player does to take their VRChat avatar into **BoxchatVR**, the s&box game where you wear it, and to share
it with the other players through the Steam Workshop. No s&box knowledge is needed. Allow about fifteen minutes the
first time, and two to three minutes for the export itself.

*[French version](guide.fr.md)*

![The example avatar in BoxchatVR](images/hero.png)

## What you need

- **Your avatar's Unity project**, in the state you upload it to VRChat from: Unity 2022.3 with the VRChat Avatars SDK,
  and what the avatar uses (VRCFury, Poiyomi Toon, lilToon...). Nothing else to install in it.
- **s&box** from Steam, and the game **BoxchatVR** (search for it in s&box's game list). A VR headset is optional: the
  game plays on a screen too: [Wear your avatar without a headset](play-without-a-headset.md).
- **The right to share the avatar.** An avatar you made is yours. An avatar or clothes you bought come with a licence:
  many forbid uploading them anywhere else, encrypted or not. Read it before you publish.
- About three times the avatar's size free on the disk while it is exported. The window checks it.

## 1. Install the exporter in Unity

Pick **one** way:

| Way | How |
| --- | --- |
| `.unitypackage` (easiest) | Download `VRChatAvatarToSbox-<version>.unitypackage` from the [Releases](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases) page. In Unity: **Assets > Import Package > Custom Package**, pick the file, **Import**. |
| VRChat Creator Companion | Once the listing is online: **Settings > Packages > Add Repository** with `https://nicrolixx.github.io/vrchat-avatar-to-sbox/index.json`, then add "VRChat avatar to S&box" to your project |
| Unity Package Manager | **Window > Package Manager > + > Add package from disk**, then the `package.json` of a download of this repository |

Check: a **Tools > VRChat to s&box** menu appears in Unity.

**Updates.** Unity looks once a day whether a newer version is out, and offers to install it: press **Update now**. Nothing
is installed without you. To look yourself, or to stop looking every day: **Tools > VRChat to s&box**. If you took the
package from the disk with the Package Manager, download the newer one the same way. Version 0.2.0 cannot update itself:
import the newer `.unitypackage` over it once.

## 2. Start BoxchatVR once

Start s&box, then BoxchatVR. The game makes the folder where Unity leaves avatars, and tells Unity its name. You can
leave it open or close it.

## 3. Export

1. Open your avatar's scene in Unity.
2. **Tools > VRChat to s&box > Export Avatar**, or right-click the avatar in the hierarchy > **Export avatar to
   s&box**. The window finds the avatar, its picture and the game. Nothing in your scene changes.
   When the scene holds several avatars (variants of the same one, for example), check that the list under the
   avatar's name shows the one you want.
3. Read what the window noticed. Red must be fixed first (the button next to it shows or fixes it). Yellow and blue are
   for you to know: the export works anyway.
4. **Texture quality**: *Light* is the one to start with. Every player who sees you downloads your avatar, and the game
   accepts 300 MB at most. The size to expect is written under each choice.
5. **Outfits and toggles** lists your avatar's menu. Untick what you do not need: it is then neither in the file nor in
   the menu in the game, and the file gets smaller.
6. Under **Where it goes**, **BoxchatVR** is selected.
7. Press **Export**. The bar shows the step; **Cancel** stops cleanly and leaves your project as it was.

![The export window with the example avatar](images/unity-window.png)

When it is done, the window shows the size, what the avatar is made of and, under **Not quite as in VRChat**, each
material that is only close and what it lost. Press **Open BoxchatVR**; when s&box is already open, the window
says so instead and the game's avatar menu has already opened on your avatar.

![The result page](images/unity-result.png)

The export runs on a copy of your avatar, built like an upload: what VRCFury, NDMF and the other build tools add is
there. Nothing has left your computer yet.

## 4. Try it in the game

1. In BoxchatVR, the **Avatars** menu opens on your avatar by itself. Otherwise, open the spawn menu (hold **Q** on a
   keyboard, **A** on the off hand in VR) and pick the **Avatars** tab, then **My avatars**.
2. Your avatar's card says **Ready to publish**. Press **Try it (only you see it)**.
3. Switch to third person to look at yourself, or open the expressions menu, which shows you from the front.

![The Avatars menu with the avatar ready to publish](images/game-avatars-menu.png)

### Outfits, faces and colours

Press **H** (VR: the **Expressions** tab of the hand menu) to open your avatar's own menu: the same pages, toggles,
sliders and buttons as in VRChat. Search finds an entry anywhere, the star pins it to your favourites, and what you
choose is remembered when the avatar's maker made it saved. The other players see each change.

![The expressions menu](images/game-expressions.png)

| Before | After two toggles |
| --- | --- |
| ![Before](images/outfit-before.png) | ![After](images/outfit-after.png) |

Hand gestures change your face as in VRChat: with your fingers on VR controllers, or with **left Shift + F1 to F8**
(left hand) and **right Shift + F1 to F8** (right hand) on a keyboard.

## 5. Publish it, so the others see it

Do this on the screen, not in the headset: s&box's publish window is not shown in VR.

1. On the avatar's card, press **Publish on the Workshop**, then **I may share it: publish**.
2. The game encrypts the avatar (a few seconds) and opens s&box's publish window.
3. Leave **Unlisted** selected: the item is in no list on Steam, but the players who meet you in the game can download
   it. With "Friends only" or "Private", other players may not see your avatar.
4. Press **Publish To Workshop** and wait for the upload.

Once it is published, the readable file Unity left in the game's folder is deleted: what is on Steam is encrypted. How
that protects your avatar is explained in [Security](security.md).

## 6. Wear it

Pick the card under **My avatars** and press **Wear**. The choice is saved for your next games. The players around
you need nothing but the game: theirs asks yours for the key, downloads the file from Steam and shows your avatar.
Until then, and if anything fails, they see the default body.

## Change it later

- **Update**: change the avatar in Unity, export again **under the same name**, then on its card press
  **I may share it: publish the update**. Every version gets a new key.
- **Lighter**: export again with fewer outfits or lighter textures, and publish the update.
- **Delete**: **Delete** on the card removes the key and the local files from your computer. The item on Steam is
  deleted from its Steam Workshop page.
- **Another computer**: the key lives in one file, `avatars/workshop/mine.json` in the game's data folder. Keep a copy
  of it somewhere safe, and never share it. Without it, export the avatar again and publish it as a new one.

## When something is wrong

| It says, or you see | What to do |
| --- | --- |
| The window does not find BoxchatVR | Start the game once, then **Look again**. Or choose the game's `avatars/import` folder by hand |
| The avatar is too large | Lighter textures, fewer outfits: the window shows the size to expect |
| A part looks different from VRChat | Read **Not quite as in VRChat** on the result page. AudioLink, effects that read the screen and some rare Poiyomi features are not converted |
| `its key is not on this machine` | The avatar was published from another computer, or `mine.json` was lost. Publish it again |
| `the game of the player who wears it did not give its key` | They left, changed avatar, or did not answer for 30 seconds. It is tried again by itself |
| `is not there: its owner deleted it, or keeps it private` | Set the item's visibility on Steam to **Unlisted** |
| Others see the default body | They may still be downloading it: a large avatar takes a while. Lighter textures help |

More in [Troubleshooting](troubleshooting.md). If you are stuck, open an
[issue](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/issues) with the report the window gives (**Full report**,
on the result page).

## What is not converted

- **Adult content** (penetration systems such as SPS, TPS and DPS, and what is named for it) is always left out, with
  no option to bring it in. Steam's rules apply to the Workshop.
- Poses, emotes and dances: the game animates the body.
- AudioLink, audio sources, particles, lights, Udon, face tracking hardware.
- Avatar optimizers are skipped unless you ask for them under **Advanced**: they rewrite materials in a way that hides
  them from the conversion.

The full list, property by property, is in the [Conversion reference](conversion-reference.md) and
[Toggles, gestures and expressions](expressions.md).
