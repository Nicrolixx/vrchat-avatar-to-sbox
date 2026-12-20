# Development

How the repository is laid out, how to test a change, and how a version is built and released. For people who change the exporter or the runtime.

## Layout

The repository root is the Unity package itself, so the Package Manager can install it from the git URL.

| Path | What it is |
| --- | --- |
| `package.json` | The package manifest (`com.nicrolixx.vrchat-avatar-to-sbox`) |
| `Editor/` | The exporter. One assembly, `VRChatToSbox.Editor`, editor only, no reference |
| `Sbox/` | The files installed in the s&box project, each with a `.txt` suffix: `Assets/shaders/avatar/vrc_toon.shader.txt` and `Code/Avatar/*.cs.txt` |
| `Documentation~/` | These pages. Unity ignores folders whose name ends with `~` |
| `Tools~/build_unitypackage.py` | Builds the `.unitypackage` |
| `Tools~/build_vpm.py` | Builds the `.zip` and the listing for the VRChat Creator Companion |
| `Tests~/` | Tests of the window and the export, to copy into a throwaway project |
| `FaceBridge~/` | The BoxchatVR Face Bridge, a .NET 10 program apart from the Unity package: see [its README](../FaceBridge~/README.md). Released on its own (`face-bridge-v<version>` tags, `BoxchatFaceBridge.exe` built by its `publish.ps1`), never in the `.unitypackage` or the VPM `.zip` |
| `SandboxBaker~/` | The library Unity prepares avatars for that addon with (`Editor/SandboxBaker.dll.bytes`): the games' own code, from `Sbox/` and `Shared/`, with the few engine types it uses stood in for by `Engine/`. `sh SandboxBaker~/build.sh` builds it and puts it in place: **do it after any change to the files it is made of**. `human.txt` lists the bones of s&box's human body as the engine gives them |
| `SandboxAddon~/` | The VRChat Avatars addon for Facepunch's Sandbox, apart from the Unity package: see [its README](../SandboxAddon~/README.md). Published on the s&box Workshop, never in the `.unitypackage` or the VPM `.zip` |
| `*.meta` | Unity's asset ids. They are committed: a package installed from git is read-only, and Unity cannot create them there |

The exporter, file by file:

| File | Role |
| --- | --- |
| `ExportWindow.cs`, `.Main.cs`, `.Advanced.cs`, `.Result.cs` | The window (UI Toolkit): its life, its first page, the advanced part, what follows an export |
| `Ui.cs`, `UI/ExportWindow.uss` | What the window is made of, and its looks in Unity's dark and light skins |
| `Texts.cs`, `MaterialTexts.cs` | Every word of the window in English and French; the French of what a material lost |
| `AvatarFacts.cs`, `AvatarChecks.cs` | What can be said of an avatar without building it, with the size to expect; the checks made of it |
| `AvatarChoices.cs` | What was chosen for each avatar, in the editor preferences |
| `AvatarStudio.cs`, `AvatarPicture.cs` | A still copy of the avatar in a scene of its own, and the pictures taken of it |
| `ExportProgress.cs` | The steps, the progress bar with Cancel, and `ExportWorkspace`: what an export needs only while it runs |
| `ReportText.cs` | The report in plain words |
| `UpdateCheck.cs` | Looks once a day, when Unity starts or the window opens, whether a newer version is in the listing, and asks once for each version |
| `Updater.cs` | Downloads that version's `.zip` and puts it in the place of this one: see [Updates](#updates) |
| `BatchExport.cs` | The command line entry point |
| `ExportSettings.cs` | The options, `MenuControl` and `ExportReport` |
| `AvatarExporter.cs` | The export itself: runs the steps in order, installs the s&box files |
| `GameFolder.cs`, `AvatarServer.cs` | Where a bundle goes: a game of this machine, an avatar server |
| `AvatarPreprocessor.cs` | Copies the avatar, removes optimizers, calls the VRChat build hooks |
| `AnimatorDefaults.cs` | Plays the FX controller to its resting state |
| `Animator*.cs`, `MenuReader.cs`, `AvatarUse.cs` | The FX layers, the menu and the parameters, and what of the avatar they can show. See [Toggles, gestures and expressions](expressions.md) |
| `ContentFilter.cs` | Recognises adult systems: they are never exported |
| `AvatarData.cs`, `FaceData.cs`, `ConstraintData.cs`, `ContactData.cs`, `BoneSpace.cs` | The description: humanoid bone map, view point, PhysBones, face, constraints, contacts |
| `ModelBuilder.cs` | Rebakes the meshes, builds the skeleton and the sparse blend shapes |
| `BundleWriter.cs` | Writes a [bundle](bundle-format.md) |
| `SandboxFile.cs` | Makes of a bundle the file of the VRChat Avatars addon, with the library of `SandboxBaker~/` |
| `DmxWriter.cs`, `VmdlWriter.cs`, `Vmat.cs` | Write the `.dmx`, the `.vmdl` and the `.vmat` |
| `MaterialProps.cs` | Reads a material's properties, locked Poiyomi materials included |
| `MaterialConverter.cs`, `MaterialConversion*.cs` | Poiyomi, lilToon and generic materials to VRC Toon |
| `TextureExporter.cs` | Copies or bakes textures |
| `Util.cs` | Coordinates, names, reflection helpers |

Third-party tools are only reached by reflection (`Util.cs`), so the package compiles without the VRChat SDK,
VRCFury or NDMF. Keep it that way: no assembly reference, no copied code. VRCFury's licence forbids bundling it.

## Why the s&box files end with .txt

Unity would try to compile `VrcAvatarRig.cs` as a Unity script and `vrc_toon.shader` as a Unity shader. A folder
named `Sbox~` would hide them from Unity, but a `.unitypackage` cannot carry such a folder. With a `.txt` suffix they
are plain text assets in both kinds of install; `AvatarExporter.InstallProjectFiles` drops the suffix when it copies
them into the s&box project.

When you change the runtime, edit the `.txt` files here (or edit them in an s&box project and copy them back), and
export with "Update the toon shader and avatar code in the project" to push them to the project.

## Words

The window has no text of its own: add a key with its English and its French to `Texts.cs`. A check needs three
(`check.<id>`, `check.<id>.why`, `check.<id>.fix`). What `MaterialConversion` adds to its lists of approximated and
missing features gets its French in `MaterialTexts.cs`; a phrase without one is shown in English. Reports, logs and the
command line stay in English.

## Testing a change

### The window and the export

`Tests~/` drives the window on a small robot it makes by itself, without any asset: it looks at an avatar, unticks a toggle, exports
into a made-up game and a made-up project, then cancels and throws at each of the seven steps. Each time it checks that
the scene is the same and not marked as changed, that no object or temporary file stays, and that the avatar
exported before is untouched. It also takes a picture of each page.

1. Make an empty Unity 2022.3 project, with the VRChat SDK in it or without, and the package by its `file:` path.
2. Copy the content of `Tests~/` into its `Assets/Editor/Tests/`.
3. Run Unity **with** its window (no `-batchmode`), and leave it alone for a minute:

   ```bash
   Unity.exe -projectPath <that project> -executeMethod VRChatToSbox.Tests.WindowTests.Run -logFile tests.log
   ```

It exits with code 0 when all is well. `TestResults/` has `tests.txt` and the pictures: look at them, in both of Unity's
skins (Preferences > General > Editor Theme, then run it again). `WindowTests.Reload` checks that a copy left by a load
of the editor's code is taken away. A run that is killed in the middle leaves the window's preferences pointing at the made-up game.

### With an avatar

The robot says nothing about shaders, VRCFury or size. For those, export a real avatar:

1. Reference the package from a VRChat project's `Packages/manifest.json` with a `file:` path, so Unity uses your
   working copy:

   ```json
   "com.nicrolixx.vrchat-avatar-to-sbox": "file:D:/path/to/vrchat-avatar-to-sbox"
   ```

2. Export from the command line into an empty s&box project (a folder with a `.sbproj` file is enough to receive
   the files) and read the report:

   ```bash
   Unity.exe -batchmode -projectPath <unity project> -executeMethod VRChatToSbox.BatchExport.Run \
     -avatarScene "Assets/Scene.unity" -avatarObject "Avatar" -avatarOut <s&box project> \
     -avatarReport report.txt -logFile export.log
   ```

3. Compare with an export made before the change. The `.vrcav` and the `.vmat` files are text and can be diffed; the
   `.dmx` contains fresh element ids on every export, so compare the report's counts instead.
4. `-avatarCheck` in place of an export prints the size to expect. When the way a bundle is packed changes, compare it
   with the real size and correct the constants at the top of `AvatarFacts.cs`.
5. Open the s&box project in the editor, check that the model and the materials compile, and wear the avatar in play
   mode.

Things that are easy to break:

- **Coordinates.** The `.dmx` is written Z up, facing −Y: `(−x, −z, y) × 39.37`. Points in the `.vrcav` are in the
  compiled model's space, `(z, −x, y) × 39.37`.
- **Morph names.** No underscore: the DMX format reads it as a combination of two morphs.
- **Bone order.** Parents first; the runtime poses the skeleton in one pass.

## Building the .unitypackage

```bash
python Tools~/build_unitypackage.py            # writes Release~/VRChatAvatarToSbox-<version>.unitypackage
```

The script packs every file Unity would import (not `Documentation~`, `Tools~` or dot files) under
`Assets/VRChatToSboxAvatarExporter/`, with the ids from the committed `.meta` files, so an asset has the same id in
every kind of install. A file without a `.meta` stops the build: open the package once in Unity (through a `file:`
reference) to have Unity write it.

Unity only imports an archive laid out like its own, and imports nothing, without an error, from one that is not.
What the script takes care of, found by comparing with a package exported by Unity 2022.3:

- GNU tar headers (`ustar  `), not POSIX ones;
- a directory entry for each asset's folder before its files;
- a gzip header written as Unity writes it: a name (`archtemp.tar`) and a real timestamp. A header with the output
  file's name and a zero timestamp was not imported; which of the two mattered was not separated.

Check a build by importing it into a new, empty Unity project: the import must bring the files in, the project must
compile, and the Tools menu must appear.

## Building for the Creator Companion

```bash
curl -o listing.json https://nicrolixx.github.io/vrchat-avatar-to-sbox/index.json     # not for the first release
python Tools~/build_vpm.py --listing listing.json
```

It writes two files into `Release~/`:

- `com.nicrolixx.vrchat-avatar-to-sbox-<version>.zip`, the package with its documentation. The same files
  always make the same `.zip`.
- `index.json`, the listing: every version of `listing.json` and this one, with its address on GitHub's releases and its
  `zipSHA256`. The script refuses to change a version that is already in the listing.

What the Companion reads is in `package.json`: `vpmDependencies`, and `legacyFolders`, with which it takes away a copy
installed from the `.unitypackage`. Its documentation also asks for the author's e-mail address, which becomes
public: give it with `--author-email` if the Companion does not take the listing without it.

Not tried yet: the listing in the Companion itself. The `.zip` was unpacked into `Packages/` of a project with the
VRChat SDK, and the tests above passed there.

## Updates

The exporter looks for the newest version by itself (`UpdateCheck.cs`) and replaces itself when the person presses the
button (`Updater.cs`):

1. It reads the listing from GitHub Pages or, when nothing answers there, the `index.json` of the repository's newest
   release.
2. It takes the highest version's `url`, which must be a `.zip` of this repository's releases, and its `zipSHA256`.
   Without both there is no update.
3. It downloads the `.zip`, compares its SHA-256, and unpacks it in memory. A path that would leave the folder, or a
   package that is not this one in that version, is refused.
4. It copies the installed files to `Library/VRChatToSbox.Update`, replaces them, and puts them back if anything fails.
   `Packages/vpm-manifest.json` gets the new version.

| Installed | What is replaced |
| --- | --- |
| In `Assets` (`.unitypackage`), wherever the folder was moved | `Editor`, `Sbox` and the files at the root. Someone's own files next to them stay, and the folders whose name ends with `~` are not brought in |
| In `Packages` (Creator Companion) | The whole folder |
| By a `file:` path, a git address, or with a `.git` folder | Nothing: the button opens the releases page |

The hash protects against a damaged or swapped `.zip`, not against someone who can write to this repository: they could
change the listing too.

Tried on 2026-12-20 on Unity 2022.3.22f1 from a listing and a `.zip` on the disk, in both kinds of install, with .NET
Framework and .NET Standard projects: the update itself, then a wrong hash, a cut `.zip`, paths out of the folder, a wrong
version and a file held by another program, each of which left the old version as it was. Not tried: the download from
GitHub, as no release has the listing yet.

## Releasing

1. Update `version` in `package.json`, `AvatarExporter.Version` in `Editor/AvatarExporter.cs` and `CHANGELOG.md`.
2. Run the tests, a full export, and the `.unitypackage` import check above in two projects: one with the VRChat SDK, one
   without.
3. Commit, tag `v<version>`, push.
4. Build the `.unitypackage`, and the `.zip` with the listing that is online.
5. Make a GitHub release of that tag, marked as the latest, and attach the `.unitypackage`, the `.zip` and the new
   `index.json`. Their names must not change: the listing points at them, and the exporter reads the `index.json` of the
   latest release when GitHub Pages does not answer. So a release of something else (the face bridge) must not be marked
   as the latest.
6. Put the new `index.json` online, last, so that it never points at a file that is not there yet. The exporter also
   reads it, once a day, to offer the newer version.

The listing is one file on GitHub Pages. The first time: make an empty branch named `gh-pages`, put `index.json` in it,
and choose that branch in the repository's Settings > Pages. Afterwards, replace the file in that branch.
