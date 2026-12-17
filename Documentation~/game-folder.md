# The game folder

The exporter can leave an avatar in the data folder of an s&box game installed on the same machine. The game then shows
it in its own menu, where the player tries it, publishes it, or does whatever the game offers. Nothing is sent over the
network by the exporter. This is what the window does unless "Advanced" says otherwise. For creators,
[Getting started](getting-started.md) is enough; this page is for developers who want their game to appear in the window.

## For players

1. Start the game once, so that it makes its folder.
2. In Unity: Tools > VRChat to s&box > Export Avatar. The game's name is under "Where it goes". If it is missing, press
   "Look again", or choose its `avatars/import` folder by hand.
3. Export, then open the game: its avatar menu shows the avatar.

The file is the whole avatar, readable: a game should delete it once it no longer needs it. Delete it yourself if you
change your mind.

From the command line: `-avatarGame auto` for the only game of the machine that takes avatars, or
`-avatarGame <folder>` with the game's data folder or its import folder. See [Command line](command-line.md).

## For game developers

s&box gives each game a folder it can read and write (`FileSystem.Data`), on disk
`<Steam library>/steamapps/common/sbox/data/<organisation>/<game>/`. A game takes avatars when this file is in it:

```
avatars/import/game.json      { "title": "The name shown in Unity", "ident": "myorg.mygame", "format": 2, "maxMegabytes": 300 }
```

| Field | Needed | What the exporter does with it |
| --- | --- | --- |
| `title` | yes | Shows it |
| `ident` | no | Starts s&box on this package when the person presses "Open the game" (`steam://run/590830//-rungame%20<ident>/`). Without it, s&box alone |
| `format` | no | The newest [bundle version](bundle-format.md) the game reads. The export is refused, with the advice to update the game, when the exporter writes a newer one |
| `maxMegabytes` | no | Warns when the avatar is likely to be larger |

```csharp
// At each start: an update of the game may read newer bundles
FileSystem.Data.CreateDirectory( "avatars/import" );
FileSystem.Data.WriteAllText( "avatars/import/game.json",
	"{ \"title\": \"My game\", \"ident\": \"myorg.mygame\", \"format\": 2, \"maxMegabytes\": 300 }" );
```

The exporter looks for that mark in every Steam library of the machine, then writes next to it:

| File | What it is |
| --- | --- |
| `<name>.vrcbundle` | The avatar, as one [bundle](bundle-format.md). `<name>` is the export's name: exporting again under the same name replaces it |
| `<name>.jpg` | Its 512×512 picture, when one was taken |
| `publish.json` | `{ "file": "<name>.vrcbundle" }`: the avatar that was just exported, for the game to show. Written last |

The picture is written first, and the bundle is copied as `<name>.vrcbundle.part` and renamed once it is whole. A game
that looks at the folder while it runs can therefore read any `*.vrcbundle` it finds.

`publish.json` asks for one thing: that the game opens its avatar menu on that avatar, now or when it starts next. Look
for it every second or so and delete it once read. Compare the name with the files that are in the folder rather than use
it as a path, and never publish or wear an avatar because of it: that is the player's choice.

Read a bundle with `VrcAvatarBundle.Read` on a worker thread and treat it like any file from outside: it validates
what it reads and throws on a damaged one. See [The avatar bundle](bundle-format.md).
