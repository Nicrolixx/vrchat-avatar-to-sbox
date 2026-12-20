# Command line

The exporter can run without Unity's window, for a build script or to export several avatars in a row. It does what
the window does and writes the same report, in English.

```
Unity.exe -batchmode -projectPath <unity project> -executeMethod VRChatToSbox.BatchExport.Run
    -avatarScene "Assets/Scene.unity" -avatarObject "Avatar name" -avatarOut "<s&box project folder>"
    [-avatarName name] [-avatarReport report.txt] [-avatarNoBuild] [-avatarNoToggles] [-avatarOptimizers]
    [-avatarQuality light|standard|high] [-avatarMaxTexture 2048] [-avatarExclude "Menu/Entry;Other menu"] [-avatarNoMenu]
    [-avatarUpdateProjectFiles] [-avatarNoPicture] [-avatarPictureAngle degrees] [-avatarPictureBust]
    [-avatarPictureFile image.png] [-avatarShowInGame] [-avatarCheck] [-logFile export.log]
```

In place of `-avatarOut`, `-avatarGame <folder>` leaves the avatar for a [game of this machine](game-folder.md),
`-avatarBundle <file>` writes the avatar as one [bundle](bundle-format.md), and
`-avatarServer <address>` uploads it to an [avatar server](avatar-server.md).

Unity exits with code 0 when the export succeeded and with code 1 when it failed. `-quit` is not needed: the method
closes Unity itself once the export is over.

## Arguments

| Argument | Required | Meaning |
| --- | --- | --- |
| `-avatarScene <path>` | in practice | The scene that holds the avatar, relative to the Unity project (`Assets/...`). Without it, the avatar is looked for in the scene Unity opens with |
| `-avatarObject <name>` | yes | The name of the avatar's object in that scene: the one with the VRC Avatar Descriptor. When no object has that name, the error lists the avatars found |
| `-avatarOut <folder>` | one of the four | The s&box project (the folder of its `.sbproj` file), or its `Assets` folder |
| `-avatarGame <folder\|auto\|sandbox>` | one of the four | Leaves the bundle and its picture for an s&box game of this machine: its data folder or its `avatars/import` folder, or `auto` when only one game takes avatars. `sandbox` makes the lighter file of [the VRChat Avatars addon](sandbox-addon.md), for Facepunch's Sandbox. See [The game folder](game-folder.md) |
| `-avatarBundle <file>` | one of the four | Writes one bundle file and nothing into an s&box project. The file is the whole avatar, readable: do not leave it around |
| `-avatarServer <address>` | one of the four | Exports a bundle and uploads it to that avatar server, with the link made in the window or the token in the `VRCHAT_TO_SBOX_SERVER_TOKEN` environment variable |
| `-avatarServerAvatar <number>` | no | With `-avatarServer`: the avatar to replace. Default: the one this avatar name was last uploaded as from this machine, else a new one. `new` forces a new avatar |
| `-avatarVisibility <private\|public>` | no | With `-avatarServer`: who may wear the avatar. Default: private for a new avatar, unchanged for an existing one |
| `-avatarServerName <name>` | no | With `-avatarServer`: the name players see. Default: the object's name |
| `-avatarName <name>` | no | Name in s&box: folder and file names. Default: the object's name |
| `-avatarReport <file>` | no | Writes the report to a text file: `SUCCESS` or `FAILED`, the output folder, then one line per message, prefixed `ERROR`, `WARN` or `INFO` |
| `-avatarNoBuild` | no | Does not run the VRChat build hooks (the window's "Build the avatar like an upload", off) |
| `-avatarNoToggles` | no | Does not play the FX controller: the avatar starts as the scene shows it (the window's "Start in the default outfit", off) |
| `-avatarNoMenu` | no | Leaves out the menu, the gestures and the faces: the avatar stays in the outfit it starts in (the window's "Export the menu, gestures and faces", off) |
| `-avatarExclude <entries>` | no | Menu entries to leave out, with what only they show, separated by `;`. An entry is written with the menus it is in: `Clothes/Jacket`. A menu takes its entries along. `-avatarCheck` lists them. One that the built avatar does not have is a warning |
| `-avatarOptimizers` | no | Lets avatar optimizers run on the copy |
| `-avatarQuality <light\|standard\|high>` | no | Textures of 1024, 2048 or 4096 pixels at most. Default `standard` |
| `-avatarMaxTexture <size>` | no | Largest texture size, in pixels, in place of `-avatarQuality` |
| `-avatarUpdateProjectFiles` | no | Replaces the toon shader and the avatar code in the s&box project when they differ from the package's |
| `-avatarNoPicture` | no | Takes no picture of the avatar (the window's "Take a picture of the avatar", off) |
| `-avatarPictureAngle <degrees>` | no | How far the avatar is turned in its picture. 0 is from the front |
| `-avatarPictureBust` | no | The picture shows the head and the shoulders |
| `-avatarPictureFile <image>` | no | Uses this PNG or JPEG as the picture |
| `-avatarShowInGame` | no | With `-avatarGame`: the game opens its avatar menu on this avatar, now if it runs or when it starts next. It does not publish it |
| `-avatarCheck` | no | Exports nothing. The report holds what the window says before an export, the size to expect for each texture quality, and the entries of the menu |

Unity's own arguments that matter here:

| Argument | Note |
| --- | --- |
| `-batchmode` | No window |
| `-projectPath <folder>` | The Unity project of the avatar |
| `-logFile <file>` | Unity's log; the exporter's lines start with `[Avatar export]` |
| `-nographics` | **Do not use it.** Textures are read back through the graphics device, and the export fails without one |

## Example

```bash
"C:/Program Files/Unity/Hub/Editor/2022.3.22f1/Editor/Unity.exe" -batchmode \
  -projectPath "D:/VRChat/MyAvatar" \
  -executeMethod VRChatToSbox.BatchExport.Run \
  -avatarScene "Assets/MyAvatar/Scene.unity" -avatarObject "MyAvatar" -avatarName "myavatar" \
  -avatarOut "D:/sbox/mygame" \
  -avatarReport "export-report.txt" -logFile "export.log"
```

The test avatar, with all its outfits (72 meshes, 415,000 vertices, 131 materials), takes two to three minutes this way,
Unity's start included.

## Reading the result

- The report starts with `SUCCESS` or `FAILED`. Its last `INFO` line counts what was exported; an `ERROR` line says
  why an export failed.
- The first run after installing or updating the exporter compiles it; Unity may log compile messages before the
  export starts.
- Close the Unity editor on that project first: two Unity instances cannot open the same project.
