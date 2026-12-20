# Wear your VRChat avatar without a VR headset

> **The separate BoxchatVR game is no longer online.** Since 20 December 2026, BoxchatVR is an addon for Facepunch's
> Sandbox: see [Wear your avatar in the normal Sandbox](sandbox-addon.md). This page describes the old game, for
> those who still have it.

**BoxchatVR** is s&box's Sandbox with VRChat avatars. Despite its name, it does not need a headset: started normally, it
plays on your screen with a keyboard and a mouse. You keep your avatar with its outfits, its menu and its PhysBones,
and you share the same games as the players in VR.

*[French version](play-without-a-headset.fr.md)*

![An avatar worn on a screen, with its menu open](images/game-expressions.png)

## Quick start

| | |
| --- | --- |
| **1** | Start **s&box** from Steam, search for **BoxchatVR** in its game list and play it |
| **2** | In Unity, [export your avatar](guide.md#3-export) (about fifteen minutes the first time) |
| **3** | In the game, hold **Q**, open the **Avatars** tab (the hanger icon), then **My avatars** |
| **4** | Pick your avatar and press **Try it (only you see it)** |
| **5** | Press **B** to see yourself, **H** for your outfits and expressions |
| **6** | To show it to the others: **Publish on the Workshop**, then **Wear** |

## 1. Start the game on your screen

Start s&box as usual and pick BoxchatVR. There is nothing to set.

If you also play in VR, take `-vr` out of s&box's launch options first (Steam: right-click s&box > **Properties** >
**Launch Options**). With `-vr` and a headset connected, the game opens in the headset.

Start the game once **before** you export: this makes the folder Unity puts your avatar in.

## 2. Bring your avatar

This part is the same with or without a headset. Follow the [step-by-step guide](guide.md), from **1. Install the
exporter in Unity** to **3. Export**. You need your avatar's Unity project. An avatar you can only wear in VRChat,
without its project, cannot be exported.

When the export is done, press **Open BoxchatVR**. The Avatars menu opens on your avatar.

## 3. Try it, then publish it

![The Avatars menu](images/game-avatars-menu.png)

- **Try it (only you see it)** puts the avatar on you at once. Nothing is sent anywhere.
- **Publish on the Workshop** lets the others see it. The file is encrypted first. In s&box's window, leave
  **Unlisted** selected and press **Publish To Workshop**.
- **Wear**, on the published avatar's card, puts it on. The choice is kept for your next games.

Only publish an avatar you have the right to share. [How your avatar is protected](security.md)

## 4. The keys to know

| Key | What it does |
| --- | --- |
| **B** | Third person, to see your avatar. Press again to go back |
| **H** | Your avatar's menu: outfits, colours, expressions. A picture at the top shows you from the front |
| **Left Shift + F1 to F8** | Gestures of the left hand, which change your face as in VRChat |
| **Right Shift + F1 to F8** | The same for the right hand |
| **Q** (hold) | Spawn menu: props, tools, and the Avatars tab |
| **X** (hold) | Talk. Your avatar's lips follow your voice |
| **Enter** | Chat |
| **V** | Fly |
| **Escape** | Main menu |

F1 to F8 are, in order: neutral, fist, open hand, point, victory, rock, gun, thumbs up. A gesture stays until you choose
another: F1 goes back to neutral.

Every key can be changed in **Escape > Settings > Keys and buttons**.

## 5. Play with others

- **Invite friends**: **Escape > Social > Invite friends**.
- **Join a game**: **Escape > Worlds**, under **Other BoxchatVR games**.

Players in VR and on a screen can be in the same game. The others install nothing but BoxchatVR to see your avatar. It
shows once their game has downloaded it, which can take a while for a large one.

## What is different without a headset

- Your arms and body move with the game's animations, not with your own movements.
- In first person you see the arms of the s&box character. Your avatar shows in third person, and to the others.
- The weapons made to be handled in VR are greyed out in the spawn menu. The usual Sandbox weapons are there.

## Questions

**Can I use my avatar in the regular Sandbox, or in another s&box game?**
In the regular Sandbox, yes, in a lighter version and on servers that have the **BoxchatVR** addon:
[Wear your avatar in the normal Sandbox](sandbox-addon.md). Another game can take these avatars if its developer adds
support: [the s&box runtime](sbox-runtime.md).

**Nobody sees my avatar.**
Check that it is published and that you pressed **Wear**, not only **Try it**. On Steam, the item must be **Unlisted** or
public.

**The game opens in my headset.**
Take `-vr` out of s&box's launch options, see [above](#1-start-the-game-on-your-screen).

**The game does not start: `Couldn't install Workshop item`.**
Steam did not download it. Restart Steam, then try again. If it still fails, use **Clear Download Cache** in Steam's
**Settings > Downloads**; Steam restarts and may ask you to sign in.

**Something else is wrong.**
See [When something is wrong](guide.md#when-something-is-wrong) and [Troubleshooting](troubleshooting.md).
