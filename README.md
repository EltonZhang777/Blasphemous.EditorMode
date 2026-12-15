# Blasphemous Editor Mode

An in-game level editor for _Blasphemous 1_. 

You can open the Editor using default keybinding `;` and use the following editing tools: 

- place all game objects registered through the `Level Framework` system.
- modify or hide Original Objects
- move and scale all level objects
- edit the properties of placed level objects
- export the room content as a Level Export JSON file for the Level Framework. 

Edits stay in the current session (and can be reset manually or exiting the room) until you export them.

![Editor Mode opening over a loaded room, with the Content Catalog on the left and a selected object Preview following the cursor before placement.](docs/readme/hero.gif)

## Prerequisites & Getting started

This mod is available on the [Blasphemous Mod Installer](https://github.com/BrandenEK/Blasphemous.Modding.Installer/) with the following dependencies (which will be auto-installed by the mod installer).

| Mod | Minimum version |
| --- | --- |
| [Blasphemous.ModdingAPI](https://github.com/BrandenEK/Blasphemous.ModdingAPI) | 3.0.1 |
| [Blasphemous.Framework.Levels](https://github.com/BrandenEK/Blasphemous.Framework.Levels) | 0.2.0 |
| [Blasphemous.Framework.UI](https://github.com/BrandenEK/Blasphemous.Framework.UI) | 0.2.0 |

### Manual install guide

In case you need to manually install the mod, follow these steps: 

1. Download the latest `EditorMode.zip` from the repository's Releases page.
2. Install the archive with your mod installer, or extract it into the `Modding` folder inside your Blasphemous installation.
3. Check that all the dependencies of this mod are also installed.

## Using the Editor

### Entering and exiting Editor Mode

1. Load a save and wait until a room is fully loaded.
2. Press `;` to enter. Gameplay pauses, player control is blocked, the gameplay HUD hides, and the cursor appears.
3. Press `;` again, or select Exit, to leave and restore the game state captured on entry.
4. Use Freeze and Resume on the Additions page to pause or resume gameplay without leaving the editor.

Full walkthrough: [Entering and exiting Editor Mode](docs/usage.md#entering-and-exiting-editor-mode).

### Pages of the Editor

The editor has two pages: 
- `Additions` page for your Placements
- `Original Objects` page for the objects the vanilla game already contains

The page button at the top of the editor shows the active page; select it to switch pages. The default keybindings are listed at the end of this section, and the full walkthrough for every feature is in [docs/usage.md](docs/usage.md).

### Viewing and placing new objects

New level objects are registered by the `LevelFramwork` mod's API. The Editor reads all the registered objects and present them in the "Content Catalog".

To view and place them:

1. Open the `Additions` page.
2. Select a creator in the Content Catalog list.
3. Select `Preview` to show an isolated Preview that follows the pointer.
4. Select `Place`, or press `E`, to add the selected creator at the pointer as a Placement.
5. Click a Placement to select it, or press `P` to pick the object under the pointer.
6. Press `Ctrl` + `C` to copy the selected Placement and `Ctrl` + `V` to paste it at the pointer.
7. Select Lock to stop a Placement from moving, changing, or being deleted, or Delete to remove it.

If Preview or Place is disabled, the Selected Creator panel states the reason. Full walkthrough: [Catalog and placement](docs/usage.md#catalog-and-placement).

![A selected Placement with new Position, Rotation, and Scale values in the inspector, and the object moving to the new transform after Apply.](docs/readme/transform.gif)

### Preview and transform

1. Select Preview in the Content Catalog to create a Preview that follows the pointer.
2. Select Clear to discard it. A Preview is not a Placement and is not exported.
3. Select a Placement, enter its Position, Rotation, and Scale values, and select Apply.
4. On the Original Objects page, the same fields and the Apply Modify button change the selected Original Object.

Full walkthrough: [Preview and transform](docs/usage.md#preview-and-transform).

![A selected Placement with new Position, Rotation, and Scale values in the inspector, and the object moving to the new transform after Apply.](docs/readme/transform.gif)

### Editing properties

1. Select a Placement.
2. Edit the Properties field, one property per line.
3. Select Apply.

Full walkthrough: [Properties and opaque properties](docs/usage.md#properties-and-opaque-properties).

![Typing one property per line into the Properties field of a selected Placement and selecting Apply, with the stored properties reported in the status line.](docs/readme/properties.gif)

### Original Objects

1. Select the page button to open the `Original Objects` page.
2. Click an Original Object in the room, or select a row in the Overlapping Original Objects list.
3. Enter a new Position, Rotation, and Scale, then select Apply Modify to create a pending modification.
4. Select Delete to hide the object and create a pending deletion, or Remove Edit to drop the pending edit. The object returns to the imported operation when one still applies, otherwise to the authored pre-mod baseline.
5. If a row shows `[CONFLICT]`, select Keep on the operation you want to keep. The identity stays read-only until you do.

Full walkthrough: [Original Objects](docs/usage.md#original-objects).

![The Original Objects page with a room object selected, a modification applied to its transform, then a deletion preview and Remove Edit restoring the authored baseline.](docs/readme/original-objects.gif)

### Preserved Additions

A Preserved Addition (objects from other mods, buggy registrations, etc.) is kept as its original JSON value and is not a Placement, so you cannot select or edit it. When exporting, they're written back unchanged.

Full walkthrough: [Preserved Additions](docs/usage.md#preserved-additions).

### History, undo, redo, and reset

1. Select Undo or Redo to move through the active page's edit history.
2. Select the History button to open the step list and its current-position marker.
3. Select a step row to move the history cursor to that step.
4. Select Reset to return the session to the imported snapshot and clear the history.

Full walkthrough: [History, undo, redo, and reset](docs/usage.md#history-undo-redo-and-reset).

![The History panel listing the applied steps with a current-position marker, then the cursor jumping to an earlier step and the room showing that earlier state.](docs/readme/history.gif)

### Import, export, and persistence

1. Select Export to write the room's Level Export file and reload the Level Framework snapshot.
2. Find the file at `Modding/levels/Editor Mode/<room export key>.json`.
3. Select Import to rebuild the current session from that file on disk.
4. Export before you leave the room or close the game. Nothing is written to the Original Save.

Full walkthrough: [Import, export, and persistence](docs/usage.md#import-export-and-persistence).

![The editor after selecting Export, with the status line naming the written Level Export file and the session state reported as clean.](docs/readme/import-export.gif)

### Localization

1. The editor uses the game's selected language.
2. Currently, only English and Simplified Chinese localization are available. (Localization contributions are welcome)
3. Change the language in the game options while the editor is open; the editor text refreshes.

Full walkthrough: [Localization](docs/usage.md#localization).

![The editor interface rendered in Simplified Chinese, with the page caption, catalog headers, and status line translated.](docs/readme/localization.gif)

### Diagnostics and verbose mode

1. Read the status line at the top of the editor for the room, session state, selection, dependencies, Preview, clipboard, and the last operation.
2. Read the last-operation report for the cause when a command does not apply.
3. Set `VerboseDiagnostics` to `true` in `Modding/config/Editor Mode.cfg` and restart to add `[DIAG]` pointer lines to the BepInEx log.

Full walkthrough: [Diagnostics and verbose mode](docs/usage.md#diagnostics-and-verbose-mode).

![The editor status paragraph over a room, with a report entry below it naming the failed operation and the reason the command was not applied.](docs/readme/diagnostics.png)

### Default keybindings

| Action | Default key | What it does |
| --- | --- | --- |
| OpenEditor | `;` | Open or close Editor Mode |
| PickPlacement | `P` | Select the object under the pointer |
| PlacePreview | `E` | Place the selected creator at the pointer |
| SelectPlacement | Left mouse | Select a Placement or Original Object under the pointer |
| CopyPlacement | `Ctrl` + `C` | Copy the selected Placement |
| PastePlacement | `Ctrl` + `V` | Paste the copied Placement at the pointer |

Keybindings can all be rebound in `Modding/keybindings/Editor Mode.txt`. 

## Getting the code

`dev` branch is the development integration branch where changes are integrated. Release validation requires the tagged commit to be contained in `main`.

```powershell
git clone https://github.com/EltonZhang777/Blasphemous.EditorMode.git
cd Blasphemous.EditorMode
git switch dev
```

## Build, test, and deploy

The repository builds and tests with the .NET SDK 10 on Windows.

```powershell
dotnet restore Blasphemous.EditorMode.sln
dotnet build Blasphemous.EditorMode.sln -c Release -p:DeployToGame=false
dotnet test Blasphemous.EditorMode.Tests/Blasphemous.EditorMode.Tests.csproj -c Release --no-build
```

The build writes the package folder and the canonical ZIP to `publish/`. Deployment is opt-in and copies into an existing Modding directory:

```powershell
dotnet build Blasphemous.EditorMode.sln -c Release -p:DeployToGame=true -p:DevFolder="<existing Modding directory>"
```

`DeployToGame` defaults to `false`, so a normal build never writes to a game directory. The full developer reference, including package contents, formatting, CI checks, and the verified-with table, is in [docs/development.md](docs/development.md).

## Contributing

Use [GitHub Issues](https://github.com/EltonZhang777/Blasphemous.EditorMode/issues) for bugs and feature requests. Start a large change with an issue so the approach can be agreed before implementation. Pull requests target the `dev` branch. PR Validation runs two jobs on every pull request: `xUnit and package` builds the solution and checks the xUnit results, the NuGet package, and the canonical ZIP; `Formatting` checks whitespace and style.

Keep documentation changes verified with `powershell -ExecutionPolicy Bypass -File tools/verify-docs.ps1`. Contributions fall under the [MIT license](LICENSE).

## License

This project is released under the [MIT License](LICENSE).

## Documentation

- [GLOSSARY.md](GLOSSARY.md) defines the project terms, including Editor Mode, Placement, Preview, Original Object, and Preserved Addition.
- [docs/usage.md](docs/usage.md) is the full user walkthrough and troubleshooting reference.
- [docs/development.md](docs/development.md) is the developer reference for building, testing, packaging, deployment, and CI.
- [docs/adr/](docs/adr/) records the architecture decisions.
- [docs/blasphemous-room-lifecycle.md](docs/blasphemous-room-lifecycle.md) maps room load and unload callbacks to the Room Overlay lifecycle.
- [docs/blasphemous-editor-state-guard.md](docs/blasphemous-editor-state-guard.md) describes the runtime state captured on entry and restored on exit.
- [docs/blasphemous-framework-contract.md](docs/blasphemous-framework-contract.md) records the Level Framework contract and the creator inventory.
- [docs/blasphemous-target-profile.md](docs/blasphemous-target-profile.md) lists the target versions and the dependency policy.
- [docs/architect-blasphemous-technical-overview.md](docs/architect-blasphemous-technical-overview.md) records the architecture and implementation plan for the port.
- [docs/agents/](docs/agents/) documents the agent workflow used to run issues, which is not human onboarding, along with the issue tracker and triage labels.
