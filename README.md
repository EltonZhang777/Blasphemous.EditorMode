# Blasphemous Editor Mode

Blasphemous Editor Mode is an in-game level editor for the PC version of Blasphemous 1 on Windows. While a room is loaded you can open Editor Mode, place supported game objects from the Content Catalog, move and scale them, edit their properties, modify or hide Original Objects, and export the room content as a Level Export JSON file for the Level Framework. Edits stay in the current session until you export them, and the editor interface is available in English and Simplified Chinese. It requires a modded game with BepInEx and the mods listed under [Prerequisites](#prerequisites).

<!-- media: hero | docs/readme/hero.gif | embed: docs/readme/hero.gif | Shows opening Editor Mode in a loaded room, selecting a creator in the Content Catalog, placing a Preview, and adjusting the new Placement in the inspector (10 s). | Editor Mode opening over a loaded room, with the Content Catalog on the left and a selected object Preview following the cursor before placement. -->

## Getting the code

Clone the repository and switch to the `dev` branch, which is where changes are integrated. Release validation requires the tagged commit to descend from `main`.

```powershell
git clone https://github.com/EltonZhang777/Blasphemous.EditorMode.git
cd Blasphemous.EditorMode
git switch dev
```

## Prerequisites

You need a modded PC copy of Blasphemous 1 on Windows, with BepInEx and the three mods below. These are the minimum versions; install each mod with its own instructions.

| Mod | Minimum version | Where to get it |
| --- | --- | --- |
| Blasphemous.ModdingAPI | 3.0.1 | [NuGet](https://www.nuget.org/packages/Blasphemous.ModdingAPI/3.0.1) |
| Blasphemous.Framework.Levels | 0.2.0 | [NuGet](https://www.nuget.org/packages/Blasphemous.Framework.Levels/0.2.0) |
| Blasphemous.Framework.UI | 0.2.0 | [NuGet](https://www.nuget.org/packages/Blasphemous.Framework.UI/0.2.0) |

Custom level support comes from Blasphemous.Framework.Levels. If the Level Framework is missing or older than 0.2.0, Editor Mode writes the dependency failure to the BepInEx log and does not start.

`Blasphemous.GameLibs` and `UnityEngine.Modules` are compile-time references for building the mod. They are not player prerequisites.

## Getting started

1. Download the latest `EditorMode.zip` from the repository's Releases page.
2. Close Blasphemous.
3. Install the archive with your mod installer, or extract it into the `Modding` folder inside your Blasphemous installation.
4. Check that the release added exactly these files:

   ```text
   Modding/
   ├── plugins/
   │   └── EditorMode.dll
   ├── data/
   │   └── Editor Mode/
   │       └── cursor.png
   └── localization/
       └── Editor Mode.txt
   ```

5. Start the game, load a save, and enter a room.
6. Press `;` to open Editor Mode.

## Using Editor Mode

The editor has two pages: Additions for your Placements, and Original Objects for the objects the room already contains. The page button at the top of the editor shows the active page; select it to switch pages. The default keybindings are listed at the end of this section, and the full walkthrough for every feature is in [docs/usage.md](docs/usage.md).

### Catalog and placement

1. Open the Additions page.
2. Select a creator in the Content Catalog list.
3. Select Preview to show an isolated Preview that follows the pointer.
4. Select Place, or press `E`, to add the selected creator at the pointer as a Placement.
5. Click a Placement to select it, or press `P` to pick the object under the pointer.
6. Press `Ctrl` + `C` to copy the selected Placement and `Ctrl` + `V` to paste it at the pointer.
7. Select Lock to stop a Placement from moving, changing, or being deleted, or Delete to remove it.

If Preview or Place is disabled, the Selected Creator panel states the reason. Full walkthrough: [Catalog and placement](docs/usage.md#catalog-and-placement).

### Preview and transform

1. Select Preview in the Content Catalog to create a Preview that follows the pointer.
2. Select Clear Preview to discard it. A Preview is not a Placement and is not exported.
3. Select a Placement, enter its Position, Rotation, and Scale values, and select Apply.
4. On the Original Objects page, the same fields and the Apply Modify button change the selected Original Object.

Full walkthrough: [Preview and transform](docs/usage.md#preview-and-transform).

### Properties and opaque properties

1. Select a Placement.
2. Edit the Properties field, one property per line.
3. Select Apply.
4. Read the result in the status line. The editor stores each line as an Opaque Property: order and duplicates are kept, and the text is not interpreted.

Full walkthrough: [Properties and opaque properties](docs/usage.md#properties-and-opaque-properties).

### Original Objects

1. Select the page button to open the Original Objects page.
2. Click an Original Object in the room, or select a row in the Overlapping Original Objects list.
3. Enter a new Position, Rotation, and Scale, then select Apply Modify to create a pending modification.
4. Select Delete to hide the object and create a pending deletion, or Remove Edit to drop the pending edit and restore the authored pre-mod baseline.
5. If a row shows `[CONFLICT]`, select Keep on the operation you want to keep. The identity stays read-only until you do.

Full walkthrough: [Original Objects](docs/usage.md#original-objects).

### Preserved Additions

1. Import the room file, or enter the room, and read the report.
2. A Preserved Addition is kept as its original JSON value and is not a Placement, so you cannot select or edit it.
3. Select Export to write it back unchanged.

Full walkthrough: [Preserved Additions](docs/usage.md#preserved-additions).

### History, undo, redo, and reset

1. Select Undo or Redo to move through the active page's edit history.
2. Select the History button to open the step list and its current-position marker.
3. Select a step row to move the history cursor to that step.
4. Select Reset to return the session to the imported snapshot and clear the history.

Full walkthrough: [History, undo, redo, and reset](docs/usage.md#history-undo-redo-and-reset).

### Import, export, and persistence

1. Select Export to write the room's Level Export file and reload the Level Framework snapshot.
2. Find the file at `Modding/levels/Editor Mode/<room export key>.json`.
3. Select Import to rebuild the current session from that file on disk.
4. Export before you leave the room or close the game. Nothing is written to the Original Save.

Full walkthrough: [Import, export, and persistence](docs/usage.md#import-export-and-persistence).

### Localization

1. The editor uses the game's selected language.
2. English and Simplified Chinese ship with the mod. Other game languages use the English editor text.
3. Change the language in the game options while the editor is open; the editor text refreshes.

Full walkthrough: [Localization](docs/usage.md#localization).

### Diagnostics and verbose mode

1. Read the status line at the top of the editor for the room, session state, selection, dependencies, Preview, clipboard, and the last operation.
2. Read the last-operation report for the cause when a command does not apply.
3. Set `VerboseDiagnostics` to `true` in `Modding/config/Editor Mode.cfg` and restart to add `[DIAG]` pointer lines to the BepInEx log.

Full walkthrough: [Diagnostics and verbose mode](docs/usage.md#diagnostics-and-verbose-mode).

### Entering and exiting Editor Mode

1. Load a save and wait until a room is fully loaded.
2. Press `;` to enter. Gameplay pauses, player control is blocked, the gameplay HUD hides, and the cursor appears.
3. Press `;` again, or select Exit, to leave and restore the game state captured on entry.
4. Use Freeze and Resume on the Additions page to pause or resume gameplay without leaving the editor.

Full walkthrough: [Entering and exiting Editor Mode](docs/usage.md#entering-and-exiting-editor-mode).

### Default keybindings

These are ModdingAPI defaults and can all be rebound in `Modding/keybindings/Editor Mode.txt`. The game writes that file on the first launch, with one `Action: KeyCode` line per binding.

| Action | Default key | What it does |
| --- | --- | --- |
| OpenEditor | `;` | Open or close Editor Mode |
| PickPlacement | `P` | Select the object under the pointer |
| PlacePreview | `E` | Place the selected creator at the pointer |
| SelectPlacement | Left mouse | Select a Placement or Original Object under the pointer |
| CopyPlacement | `Ctrl` + `C` | Copy the selected Placement |
| PastePlacement | `Ctrl` + `V` | Paste the copied Placement at the pointer |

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
