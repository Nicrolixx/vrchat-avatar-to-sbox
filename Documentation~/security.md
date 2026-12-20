# How your avatar is protected

> **The separate BoxchatVR game is no longer online.** Since 20 December 2026, BoxchatVR is an addon for Facepunch's
> Sandbox: see [Wear your avatar in the normal Sandbox](sandbox-addon.md). This page describes the old game, for
> those who still have it.

What happens to your avatar from Unity to the other players' screens, what stops someone from taking it, and, honestly,
what nothing can stop. This describes BoxchatVR with the exporter's version 0.2.0. The code is open: the exporter here,
the game's cryptography in its `VrcCrypto.cs`.

*[French version](security.fr.md)*

## The short version

- The export stays on your computer. Nothing is sent anywhere until you press Publish in the game.
- What goes on the Steam Workshop is **encrypted**. The key is never in the Workshop item: it stays in your game.
- Your game gives the key only to the players who are in the same game as you, while you wear the avatar, each sealed
  for that one player.
- Only you can wear your avatar: another player who wears your item is not shown to anyone.
- Like in VRChat, an avatar that a computer draws is in that computer's memory. A determined cheater who meets you can
  keep a copy. Encryption stops the casual theft and the bulk download, not that.

## Step by step

### 1. In Unity: a copy, stripped

The exporter works on a copy of your avatar and writes one file, a *bundle*. In it, bones are `b0`, `b1`..., blend
shapes `m0`, `m1`..., materials and meshes are numbers: no name from your Unity project, no path, no user name. The only
name kept is the avatar's display name. Adult systems are never exported.

That file is left in BoxchatVR's folder on your own disk (`avatars/import/`). It is **readable**: anyone who has your
computer could copy it. It does not leave your computer.

### 2. Publishing: encrypted before it leaves

When you press **Publish on the Workshop**, the game:

1. checks the bundle the way every other player's game will;
2. makes a **random 256-bit key** for this version of the avatar;
3. encrypts the bundle with **ChaCha20**, in pieces of 1 MiB, each piece followed by an **HMAC-SHA256** tag (a changed or
   damaged file is refused, piece by piece);
4. saves the key in `avatars/workshop/mine.json` on your computer, and nowhere else;
5. hands the encrypted file to s&box's publish window. You press the button.

Once Steam has it, the readable bundle is deleted from the import folder. Steam, and everyone who downloads the item,
only ever has the encrypted file. Every update gets a new key.

The Steam Workshop publishes every file of an item, its description included. That is why the key is **never** put in
the item.

### 3. Wearing: the key goes to the players around you, one by one

When you wear the avatar, your game tells the others which item and which version you wear. No key is in that message.

Each player who wants to see you then asks **your** game for the key:

1. Every game makes a fresh **X25519** key pair each session. The player who asks sends their public key to you.
2. Your game checks that it is asked about what you wear right now, and answers that one player only.
3. The avatar's key travels **sealed** for them: encrypted with a key derived (**HKDF-SHA256**) from your two key pairs,
   and bound to the item, the version and both players' SteamIDs. A copy of the message is useless to anyone else.
4. Your game answers each player at most once a second. Keys received are kept in memory only, and asked again next
   session.

The messages go through the game's host, who can read neither.

### 4. Their game: checks before it shows anything

Before it downloads anything, the other player's game checks the Workshop item:

- it must be an avatar item, not taken down by Steam, not larger than their size limit (300 MB by default);
- it must be **owned by the SteamID of the player who wears it**. Someone who wears an item that is not theirs is shown
  in the default body, to everyone;
- its encrypted file must carry the version announced.

The file is then decrypted and read on a worker thread, checked again (every count, size and number in it is
validated, and a damaged file is refused instead of breaking the game), and built in memory. **Nothing readable is written to their disk**:
what Steam keeps there is the encrypted file.

## What this protects, and what it does not

| Threat | Protected? |
| --- | --- |
| Someone downloads the Workshop item, or finds it on disk | **Yes**: encrypted, and the key is not in it |
| Someone downloads every avatar of the Workshop in bulk | **Yes**: each key must be asked of its wearer, in a game, one by one |
| Someone wears your avatar as theirs | **Yes**: the item must belong to the wearer. A modified game can only show it to itself |
| Someone copies the key message on the network | **Yes**: sealed for one player |
| A changed or corrupted file | **Yes**: every piece is authenticated, and the content is validated |
| A player with a modified game, who meets you | **No**: their game must decrypt your avatar to draw it, so it can keep the key or the avatar. The same is true in VRChat and in every game |
| Taking back the right to see it | **Partly**: publishing a new version changes the key. Whoever already had the old key and file keeps them |
| A host running a modified game | **Partly**: it could put itself between two players, since they have no other way to know each other's key. It gains little: as a player, it sees you anyway |
| Tracing a leaked copy back to a player | **No** on the Workshop (everyone gets the same file). The optional avatar server marks each copy |

**The normal Sandbox is another matter.** The file the exporter prepares for [the BoxchatVR addon](sandbox-addon.md) is
not encrypted, and goes to the players of the server. It is only made when you ask for it.

## What you can do

- **Publish only what you may share.** The licence of what you bought decides, not the encryption.
- Keep `avatars/workshop/mine.json` safe and private. Anyone with it can open your published versions.
- Leave the item **Unlisted**: it appears in no list.
- Players choose whose avatars they see (in the settings: everyone, friends, nobody) and can hide a
  player's avatar from the Avatars menu. Steam's own report button works on the item.
- Delete the readable export from `avatars/import/` if you change your mind before publishing: the game deletes it
  itself once the avatar is published.

## For groups: the avatar server

As an option, a group can host an avatar server instead of using the Workshop. Uploads are stored encrypted, every
player gets their own encrypted copy carrying an invisible mark that identifies them, avatars can be private, reported,
taken down and their access revoked at the next start. See [Avatar servers](avatar-server.md).
