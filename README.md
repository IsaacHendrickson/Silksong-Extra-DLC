# Silksong Extra DLC

A Hollow Knight: Silksong mod that will add new areas, enemies, tools and quests.

There is no new content yet. This version adds **edit mode**, which opens everything the mod adds in an editor inside the game, so that it can be changed there.

## Installing

You need [Architect](https://thunderstore.io/c/hollow-knight-silksong/p/cometcake575/Architect/), an in-game level editor. In r2modman:

1. Pick Hollow Knight: Silksong and your profile.
2. Under **Online**, search for **Architect** by cometcake575 and download it with its dependencies. If you have it already, update it.
3. Under **Settings**, choose **Import local mod** and pick this mod's zip.
4. Press **Start modded**.

Back up your save before testing a new version.

## Editing in the game

1. Load a save and press **E**. You can now fly around, and nothing can hurt you.
2. Pause the game to see the editor: objects to place at the bottom right, and buttons for the **Map**, **Script** and **Workshop** pages.
   - **Map** is the room you're in: rock, scenery, enemies, doors.
   - **Script** links things together, such as a lever and a gate.
   - **Workshop** holds rooms, items, tools, quests and journal entries. **Open** on a room takes you there.
3. Unpause to place, move and erase things with the mouse. To change something that is already there, hold Shift and click it with the Cursor tool.
4. Press **E** again to save and play the result.

Z undoes, Y redoes. R rotates, F flips, + and - resize. [Architect's guide](https://starshooter.gitbook.io/architect/architect-silksong/) explains the rest.

**Take care with the Reset tool (the rocket).** It clears the whole room and can't be undone.

### What can't be edited this way

- Behaviour that is written in code, such as a new enemy's attacks. Enemies can be placed, moved and given different settings.
- Team Cherry's own objects. They can be hidden with an Object Remover, but not picked up and changed like the mod's own.
- Other mods, including the trial mod MyFirstMod.

### Where your edits go

They are kept in the `SilksongExtraDLC` folder next to your save files, not in the mod's own folder, which mod managers replace on every update. Under **Options**, **Mods**, **Silksong Extra DLC**:

- **Pack my edits** makes a zip of your changes, to send to whoever maintains this repository.
- **Open my edits folder** shows the files.
- **Edit mode** turns all this off, so that the game runs the mod like any other player's. Restart after changing it.

When you install a newer version, its changes are merged into your edited copy, object by object. If you and the update changed the same thing, yours is kept and the game's log says so. The `Backups` folder has the last 20 different versions of your edits.

While edit mode is on, levels you built or downloaded in Architect before aren't loaded. They are untouched and come back when it is off.

## For developers

| Folder | Holds |
| --- | --- |
| `Architect/` | The content: rooms, prefabs, pictures and sounds, and `workshop.json` with items and quests |
| `Editor/` | Edit mode |
| `tools/ImportEdits` | Brings edits from the game into `Architect/` |
| `tests/` | Tests for merging and storing edits |

Build the mod's zip into `thunderstore/dist` with `dotnet build -c Release SilksongExtraDLC.csproj`, and run the tests with `dotnet test tests/Tests.csproj`.

To bring in edits, run this in the repository, then review the difference and commit it:

```
dotnet run --project tools/ImportEdits -- "dlc-edits 2026-12-31 20-00-00.zip"
```

Give every object an id (`pid`) that stays the same between versions. Merging relies on it.

This repository contains no Silksong art. Rooms name scenery and enemies that Architect loads from the player's own copy of the game.
