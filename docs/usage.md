# Using Editor Mode

This page is the full walkthrough for Editor Mode. Start with the [README](../README.md) for installation and prerequisites. All keybindings here are ModdingAPI defaults and can be rebound in `Modding/keybindings/Editor Mode.txt`.

The editor has two pages. Additions holds your Placements; Original Objects holds the room's own objects. The page button at the top of the editor shows the active page; select it to switch. Undo, Redo, and History act on the active page.

## Catalog and placement

The Content Catalog lists the Placeable Object creators that the current game and mod runtime expose. Selecting a creator shows its details, including the action state for Preview and Place.

1. Open the Additions page.
2. Select a creator in the Content Catalog list.
3. Select Preview to create an isolated Preview. It follows the pointer until you clear it or select another creator.
4. Select Place, or press `E`, to add the selected creator at the pointer. The new Placement is part of the Layout and becomes the selection.
5. Click a Placement with the left mouse button to select it. Press `P` to pick the Placement under the pointer instead of selecting from the catalog.
6. If several Placements overlap, select a row in the Overlapping Additions list.
7. Press `Ctrl` + `C` to copy the selected Placement and `Ctrl` + `V` to paste it at the pointer.
8. Select Lock to stop the Placement from moving, changing, or being deleted. Select Delete to remove it.

When Preview or Place is disabled, the Selected Creator panel states the reason, for example that the creator source has not loaded or that the creator has no loader or modifier.

<!-- media: catalog-place | docs/readme/catalog-place.gif | embed: readme/catalog-place.gif | Shows the Content Catalog over a room, a Preview following the pointer, Place adding it, and the new Placement being selected (9 s). | The Content Catalog open over a room, with a selected object Preview following the cursor, then a Placement appearing at the cursor and becoming selected. -->

## Preview and transform

A Preview is an isolated inspection instance of a chosen creator. It is not a Placement and it is not part of the Room Overlay, so clearing it changes nothing in the session.

1. Select a creator and then Preview to start a Preview.
2. Move the pointer: the Preview follows it through the level view.
3. Select Clear Preview to discard it.
4. Select a Placement to load its Position, Rotation, and Scale into the inspector.
5. Type new values and select Apply. The Placement moves and the change is recorded in history.
6. If the creator does not support position, rotation, or scale editing, Apply reports which group is unsupported and leaves the Placement unchanged.

On the Original Objects page, the same inspector fields and the Apply Modify button edit the selected Original Object instead.

<!-- media: transform | docs/readme/transform.gif | embed: readme/transform.gif | Shows a selected Placement, new inspector values being typed, and Apply moving the object in the room (8 s). | A selected Placement with new Position, Rotation, and Scale values in the inspector, and the object moving to the new transform after Apply. -->

## Properties and opaque properties

The Properties field edits the property strings of the selected object. Each property is one line of raw text.

1. Select a Placement.
2. Edit the Properties field. Put one property per line.
3. Select Apply.
4. Read the status line for the result.

The editor keeps the lines as Opaque Properties: it stores the text and its order, keeps duplicates, and does not interpret a creator key, type, or modifier meaning. Blank lines are dropped and each line is trimmed. Property lines that contain a stored CR/LF are shown read-only, because one property is one line.

To edit the properties of an Original Object, open the Original Objects page, select the object, and select Apply Modify first. Until a modification exists, Apply on the properties field reports that Apply Modify is required.

<!-- media: properties | docs/readme/properties.gif | embed: readme/properties.gif | Shows a selected Placement, properties being typed one per line, and Apply storing them, with the status line reporting the result (8 s). | Typing one property per line into the Properties field of a selected Placement and selecting Apply, with the stored properties reported in the status line. -->

## Original Objects

An Original Object is a game object supplied by the packaged room. Editor Mode captures it from the authored, pre-mod baseline before supported mod preload callbacks run, so its transform, name, and active state are the room's own.

1. Select the page button to open the Original Objects page.
2. Click an Original Object in the room, or press `P`, or select a row in the Overlapping Original Objects list.
3. Type new Position, Rotation, and Scale values and select Apply Modify. This creates a pending modification for that object identity and previews it live.
4. Select Delete to hide the object and create a pending deletion.
5. Select Remove Edit to drop the pending edit for the selected identity. The object returns to the imported operation when one still applies, otherwise to the authored pre-mod baseline.
6. Select Keep on an operation row marked `[CONFLICT]` to choose the operation to keep. Imported duplicate operations for one identity stay read-only until one is kept.

Apply Modify owns at most one operation for an object identity and preserves imported fields when it updates one. Export is what makes a live preview permanent.

<!-- media: original-objects | docs/readme/original-objects.gif | embed: readme/original-objects.gif | Shows the Original Objects page, selecting a room object, applying a modification, then deleting and removing the edit (10 s). | The Original Objects page with a room object selected, a modification applied to its transform, then a deletion preview and Remove Edit restoring the authored baseline. -->

## Preserved Additions

A Preserved Addition is an imported Level Framework addition that this editor profile cannot safely model or structurally validate, such as an unknown creator, an unsupported condition, an invalid transform, or a malformed field. It is retained as its original JSON value for round-trip.

1. Enter the room or select Import, then read the report.
2. The report names each preserved addition as retained unchanged.
3. A Preserved Addition is not a Placement, so it cannot be selected, moved, or edited.
4. Select Export to write it back unchanged.

A known-creator addition whose only unsupported content is Opaque Properties is an Editable Overlay Placement instead, so it stays editable.

## History, undo, redo, and reset

Every applied command is recorded in the active page's edit history.

1. Select Undo to step back and Redo to step forward.
2. Select the History button to open the step list. The marker above the list shows the current position.
3. Select a step row to move the history cursor to that step.
4. Select Close to return to the page.
5. Select Reset to return the session to the imported snapshot and clear the history.

Reset does not write the export file and does not write the Original Save.

<!-- media: history | docs/readme/history.gif | embed: readme/history.gif | Shows several edits, the History panel opening with its step list, and a jump to an earlier step (8 s). | The History panel listing the applied steps with a current-position marker, then the cursor jumping to an earlier step and the room showing that earlier state. -->

## Import, export, and persistence

Edits live in the current Level Edit Session only. A Level Export is the only persistence: until you export, reloading the room or closing the game discards the changes.

1. Select Export. The editor writes the room's Level Export file and reloads the Level Framework snapshot for the next preload.
2. Find the file at `Modding/levels/Editor Mode/<room export key>.json`, where the export key is the Level Framework key of the current room.
3. Select Import to re-read that file for the current room and rebuild the session. Changes you did not export are not kept.
4. Entering a room also imports that room's file when one exists.

The file is one JSON object with three top-level arrays: `additions`, `modifications`, and `deletions`. An addition entry carries `type`, `id`, `position`, `rotation`, `scale`, `condition`, and `properties`; a modification adds `scene` and `path`; a deletion carries only `scene` and `path`. The `position`, `rotation`, and `scale` values are objects with numeric `x`, `y`, and `z` axes. A malformed file is not imported: the editor reports the JSON or field error and leaves the file unchanged.

An export that fails leaves the previous valid file in place and reports the failure. Export never writes the Original Save.

<!-- media: import-export | docs/readme/import-export.png | embed: readme/import-export.png | Shows the Export action reporting the written Level Export path in the status line. | The editor after selecting Export, with the status line naming the written Level Export file and the session state reported as clean. -->

## Localization

Editor UI Text follows the game's selected language and is the only text this mod localizes.

1. Set the language in the game's options.
2. English and Simplified Chinese ship with the mod, as the `en` and `zh` sections of `resources/localization/Editor Mode.txt`.
3. Other game languages fall back to the English section for editor text.
4. Leave the editor open while you change the language: the editor text refreshes on the next frame.

Framework Diagnostic Text is authored by the Level Framework. It is surfaced in reports but keeps its original language.

<!-- media: localization | docs/readme/localization.png | embed: readme/localization.png | Shows the editor interface in Simplified Chinese after the game language was changed. | The editor interface rendered in Simplified Chinese, with the page caption, catalog headers, and status line translated. -->

## Diagnostics and verbose mode

The status paragraph at the top of the editor reports the room, session state, selection, lock state, dependency compatibility, Preview, clipboard, and the last operation. The report area adds the cause when a command fails.

1. Read the status line before and after each command.
2. If a command does not apply, read its report entry for the cause and the suggested action.
3. For pointer and picking problems, open `Modding/config/Editor Mode.cfg` and set `"VerboseDiagnostics": true`.
4. Restart the game. The config is read once when the mod initializes.
5. Repeat the failing action and read the BepInEx log for `[DIAG]` lines about pointer position, pick hit tests, and preview renderer setup.

The config file is created on first launch with `VerboseDiagnostics` set to `false`. The log also records the dependency profile and the dependency gate result at startup.

<!-- media: diagnostics | docs/readme/diagnostics.png | embed: readme/diagnostics.png | Shows the editor status paragraph and a report entry naming a failed operation and its cause. | The editor status paragraph over a room, with a report entry below it naming the failed operation and the reason the command was not applied. -->

## Entering and exiting Editor Mode

Editor Mode is a controlled in-game state. Entering it pauses gameplay and takes over input; exiting restores the state that was captured on entry.

1. Load a save and wait until the room is fully loaded.
2. Press `;` to enter. Gameplay pauses, player control is blocked, the gameplay HUD hides, and the cursor appears.
3. Select Exit, or press `;` again, to leave.
4. The editor restores the pause and time scale, the gameplay HUD, the cursor state, and the player control, collision, damage, and invulnerability state captured on entry.
5. Select Freeze on the Additions page to pause gameplay while staying in the editor, and Resume to resume it.

The editor does not open when no room is ready: on the title screen, during a room transition, or in an unsupported room. Pressing `;` then writes the reason to the log. When a required mod is missing or too old, the mod logs the dependency failure at startup and does not start, so `;` has no effect. When a recovery report is pending, pressing `;` opens that report with a Close button instead of the editor.

## Troubleshooting

| Symptom | Likely cause | What to do |
| --- | --- | --- |
| `;` does nothing and the log reports `Editor Mode disabled` with a missing dependency | Blasphemous.ModdingAPI, Blasphemous.Framework.Levels, or Blasphemous.Framework.UI is missing or below its minimum version | Install the versions from the README dependency table and restart the game. |
| The log reports the Level Framework as `<missing>` | Blasphemous.Framework.Levels is absent or older than 0.2.0, so custom level support is unavailable | Install Blasphemous.Framework.Levels 0.2.0 or newer; Editor Mode does not start without it. |
| `;` does nothing in a room and the log says `Editor Mode activation rejected: no compatible loaded room` | No Room Runtime Context is ready: the game is on the title screen, in a transition, or in an unsupported room | Wait until the room is fully loaded, then press `;` again. |
| A report panel opens instead of the editor | A previous import or export left a failure that needs attention | Read the report, fix the cause, then select Close and press `;` again. |
| The export file is not found | The room has not been exported yet, or you are looking in another room's folder | Select Export in that room, then open `Modding/levels/Editor Mode/` and use the file named after the room's export key. |
| The editor shows the wrong language | The game language is not English or Chinese, or the text is Framework Diagnostic Text | Set the game language in the game options; framework diagnostics stay in their own language. |
| Preview or Place is disabled | The Selected Creator panel reports an unavailable source, a missing loader or modifier, or an unavailable creator registry | Select the creator again to retry the source load and read the Selected Creator panel. |
| An operation row shows `[CONFLICT]` and cannot be edited | Multiple imported operations target the same object identity | Select Keep on the operation you want to keep. |
