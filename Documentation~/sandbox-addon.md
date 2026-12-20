# Wear your avatar in the normal Sandbox

How to wear your VRChat avatar in Facepunch's own Sandbox, on servers that have the **VRChat Avatars** addon.
BoxchatVR prepares the avatar once; after that you do not need it running. [Version française](sandbox-addon.fr.md).

## For players

1. Get your avatar into **BoxchatVR** first: [the step-by-step guide](guide.md), up to **Try it**. It works on a screen,
   without a headset.
2. Dress it the way you want it in Sandbox, with its own menu (**H**).
3. In BoxchatVR's Avatars menu, on your avatar: **Prepare for the normal Sandbox**. Read the notice, and confirm.
4. The game shows where the file is, and copies that folder. Copy the `.vrcsandbox` file to the folder
   `data/facepunch/sandbox/avatars`, in the s&box folder (make the `avatars` folder if it is not there).
5. In Sandbox, on a server with the addon, open the inspect menu. **VRChat Avatar** is in the bar at the top: pick your
   avatar. Its toggles are in the same menu. Sandbox remembers your choice.

The others see it once they received it: our test avatar, 20 MB, took 7 seconds between two games on one computer. Over
the internet it depends on your connection.

## For hosts

Enable the **VRChat Avatars** addon when you start your game or server. There is nothing to configure, and the players
who join get the addon by themselves. Avatars go from player to player through the game's connection, up to 40 MB each
and 3 MB a second for each player who sends theirs.

## Your file is not encrypted

In BoxchatVR your avatar is encrypted on the Workshop. **Here it is not**: the file is your avatar, made lighter, and
the players of the server receive it. It is not published and the addon does not write it on their disk, but someone who
wants to keep it can. Only prepare an avatar you may share that way, and never post the file.

## What is different from BoxchatVR

- The body has the proportions of s&box's human: arms, legs and height are its own.
- Only some of the hair, tail and ears swing (48 bones at most), and nobody can grab them.
- What you wear when you prepare it comes first. Other outfits come along while there is room; the game's console lists
  what was left out.
- The mouth follows your voice and the eyes blink. No gestures, sliders or face tracking.
- Toggles that only change a colour or a material stay as they were when you prepared it.
- In first person you see the hands of Sandbox's character. A dead player's body is Sandbox's too.
- Large textures are made smaller.

## When something is wrong

| You see | What to do |
| --- | --- |
| No **VRChat Avatar** in the bar | The server does not have the addon |
| "No avatar yet" | The file is not in `data/facepunch/sandbox/avatars`, or does not end with `.vrcsandbox` |
| "prepared for another version" | Prepare the avatar again in an up-to-date BoxchatVR |
| Someone shows as the normal character | Their avatar is still on its way: the menu shows how far it is |
| You do not want to see avatars | Untick **Show other players' avatars** |
