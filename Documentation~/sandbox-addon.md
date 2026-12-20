# Wear your avatar in the normal Sandbox

How to wear your VRChat avatar in Facepunch's own Sandbox, on servers that have the **[VRChat Avatars](https://steamcommunity.com/sharedfiles/filedetails/?id=3859809368)** addon.
The Unity window prepares the avatar; no other game is needed. [Version française](sandbox-addon.fr.md).

## For players

1. Import the exporter into your avatar's Unity project, as in step 1 of [the step-by-step guide](guide.md): you do not
   need BoxchatVR.
2. In **Tools > VRChat to s&box > Export Avatar**, choose **Sandbox (VRChat Avatars addon)** as the game, and press
   **Export**. The avatar goes in the outfit it starts in. If something you want was left out, the result page says so:
   untick other outfits in **Outfits and toggles** and export again.
3. In Sandbox, on a server with the addon, open the inspect menu. **VRChat Avatar** is in the bar at the top: pick your
   avatar. Its toggles are in the same menu. Sandbox remembers your choice.

If your avatar is already in **BoxchatVR**, its Avatars menu can prepare it too, dressed as you wear it there: press
**Prepare for the normal Sandbox**, then copy the `.vrcsandbox` file it made to the folder
`data/facepunch/sandbox/avatars` of the s&box folder (make the `avatars` folder if it is not there).

The others see it once they received it: our test avatar, 20 MB, took 7 seconds between two games on one computer. Over
the internet it depends on your connection.

## For hosts

Enable the **VRChat Avatars** addon when you start your game or server. There is nothing to configure, and the players
who join get the addon by themselves. Avatars go from player to player through the game's connection, up to 40 MB each
and 3 MB a second for each player who sends theirs.

## In VR

**Not tried on a headset yet**: it was made and tested with made-up movements. Start Sandbox in VR (`sbox.exe -vr +game
facepunch.sandbox`) and join a server with the addon. You see through the headset, your hands are the controllers, and
the others see your head and hands move, with or without an avatar.

| Control | What it does |
| --- | --- |
| Left stick | Walk where you look; click it to run. In a vehicle, drive |
| Right stick | Left and right: turn by 45 degrees. Up: jump. Down: crouch |
| Right trigger, B | Fire, second action. The line shows where you aim |
| Right A, right grip | Reload, use |
| Left A, left B | Next weapon, talk |
| Left trigger | Undo |
| Both sticks clicked | Fly (noclip) |
| Left stick clicked in a seat | Put your head back in its place |

Crouching for real works too. The menus, the score and the chat stay on the monitor: choose your avatar there, with the
mouse and the keyboard. There are no fingers, no left-handed mode and no settings; BoxchatVR has the full VR.

## Your file is not encrypted

In BoxchatVR your avatar is encrypted on the Workshop. **Here it is not**: the file is your avatar, made lighter, and
the players of the server receive it. It is not published and the addon does not write it on their disk, but someone who
wants to keep it can. Only prepare an avatar you may share that way, and never post the file.

## What is different from BoxchatVR

- The body has the proportions of s&box's human: arms, legs and height are its own.
- Only some of the hair, tail and ears swing (48 bones at most), and nobody can grab them.
- What the avatar wears when you prepare it comes first. Other outfits come along while there is room: the result page in
  Unity, or the game's console, lists what was left out.
- The mouth follows your voice and the eyes blink. No gestures, sliders or face tracking.
- Toggles that only change a colour or a material stay as they were when you prepared it.
- In first person you see the hands of Sandbox's character. A dead player's body is Sandbox's too.
- Large textures are made smaller.

## When something is wrong

| You see | What to do |
| --- | --- |
| No **VRChat Avatar** in the bar | The server does not have the addon |
| "No avatar yet" | The file is not in `data/facepunch/sandbox/avatars`, or does not end with `.vrcsandbox` |
| "prepared for another version" | Export the avatar again with an up-to-date exporter (or BoxchatVR) |
| Someone shows as the normal character | Their avatar is still on its way: the menu shows how far it is |
| In VR, the others see your arms hang along your body | Another addon poses the arms: "Gibs" does. Turn it off on the server |
| You do not want to see avatars | Untick **Show other players' avatars** |
