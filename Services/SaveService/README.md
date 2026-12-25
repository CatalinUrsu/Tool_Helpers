# SaveService

One slot holds one playthrough. The game supplies the state and a small summary for the menu. The service selects the active slot and updates the catalog. Storage decides which files to read, replace and recover.

## Contents

1. [How saving works](#how-saving-works)
2. [Quick start](#quick-start) - create, load and overwrite
3. [Menu and slot management](#menu-and-slot-management) - continue, refresh and delete
4. [Partial saves](#partial-saves) - register parts and save a purchase
5. [Recovery and compatibility](#recovery-and-compatibility) - backups, versions and DLC
6. [API reference](#api-reference)

| Area | Jump to a type |
| --- | --- |
| Game | [ISaveService](#isaveservice) · [SaveService](#saveservice-api) · [ESlotCreationResult](#eslotcreationresult) |
| State | [SaveSlot](#saveslot) · [Metadata](#metadata) · [ExtensibleSaveData](#extensiblesavedata) |
| Menu | [IMetadataSlotsCatalog](#imetadataslotscatalog) · [MetadataSlotsCatalog](#metadataslotscatalog) |
| Storage | [ISaveStorage](#isavestorage) · [SingleFileStorage](#singlefilestorage) · [IPartialSaveStorage](#ipartialsavestorage) · [MultiFileStorage](#multifilestorage) · [SavePartHandle](#saveparthandle) |
| Files | [ConstSaveService](#constsaveservice) · [SaveServiceTool](#saveservicetool) · [Standalone settings](#standalone-settings) |

## How saving works

```mermaid
flowchart TD
    Game["Game code"] -->|ISaveService| Service[SaveService]
    Service -->|updates| Catalog[MetadataSlotsCatalog]
    Menu -->|IMetadataSlotsCatalog| Catalog
    Service -->|SaveSlot| Storage{ISaveStorage}
    Storage --> Single[SingleFileStorage]
    Storage --> Multi["MultiFileStorage via IPartialSaveStorage"]
    Single --> Tool[SaveServiceTool]
    Multi --> Tool
    Tool --> Disk[(JSON files)]
```

1. **Open** - the constructor reads candidate saves and lists readable ones. The catalog retains only metadata. No slot is active yet.
2. **Select** - create a slot or load it by name. Read gameplay state from `ActiveSlotData` and the menu summary from `ActiveMetadata`.
3. **Edit** - changes stay in memory until you explicitly save. Update the summary whenever its source values change.
4. **Commit** - storage writes the snapshot. The service then activates the target slot and publishes its metadata to the catalog.

| Choose | What changes on a purchase | Trade-off |
| --- | --- | --- |
| `SingleFileStorage` | Rewrites the entire slot | Simplest setup for small saves |
| `MultiFileStorage` | Can write just inventory and a manifest | Requires registration and still reads the complete snapshot for verification |

## Quick start

Reference `Helpers.Services` in your assembly definition. The examples share these types and imports. Run the operation snippets inside methods and keep the service for the lifetime of the game session.

```csharp
using System;
using System.IO;
using Helpers.Services;

public sealed class GameData : ExtensibleSaveData
{
    public int Day = 1;
    public InventoryData Inventory = new InventoryData();
}

public sealed class InventoryData : ExtensibleSaveData
{
    public int Gold = 500;
    public bool HasHelmet;
}

public struct MenuDetails
{
    public int Day;
}
```

**Open a dedicated directory.** Choose this setup or the [multi-file setup](#partial-saves). Switching formats does not convert existing saves.

```csharp
ISaveService<GameData, MenuDetails> saves =
    new SaveService<GameData, MenuDetails>(
        ConstSaveService.SLOTS_FOLDER_PATH, version: 1, slotLimit: 5);
```

**New game** - run once when the player chooses a free slot.

```csharp
var initial = new GameData();
var details = new MenuDetails { Day = initial.Day };
var result = saves.CreateNewSlot(initial, details, "Slot_0");
if (result != ESlotCreationResult.Created)
{
    UnityEngine.Debug.LogWarning(result);
    return;
}
```

**Resume and advance one day** - on a later launch, use the name from the selected menu entry.

```csharp
if (!saves.LoadSlot("Slot_0", out var game))
    return;

var meta = saves.ActiveMetadata;
game.Day++;
var summary = meta.Details;
summary.Day = game.Day;
if (!saves.OverwriteSlot(meta.Name, game, summary))
    UnityEngine.Debug.LogWarning("The slot is no longer available.");
```

> [!IMPORTANT]
> A failed write does not undo edits to a shared object. If a change must be reversible, keep the old values or edit a separate copy. A successful full write keeps the supplied object as the active model.

## Menu and slot management

Read `SlotCatalog.Slots` when opening the menu. Observe the list for additions, replacements, removals and resets while the menu is open. Use `Name` as the key. List position can change.

**Continue** - pick the most recent readable entry. Catalog order has no time guarantee.

```csharp
IMetadataSlotsCatalog<MenuDetails> catalog = saves.SlotCatalog;
Metadata<MenuDetails> latest = default;
foreach (var entry in catalog.Slots)
    if (entry.UpdatedAt > latest.UpdatedAt)
        latest = entry;

if (latest.Name != null && saves.LoadSlot(latest.Name, out var resumed))
    UnityEngine.Debug.Log($"Resumed day {resumed.Day}");
```

- Call `saves.RefreshSlots()` after external file changes. It reads full snapshots synchronously and leaves the active selection alone.
- After player confirmation, `saves.DeleteSlot(entry.Name)` removes one slot and its backups. Deleting the active slot resets both active properties.
- `saves.DeleteAllSaves()` removes all candidates in this storage, including unreadable ones, then clears the selection and catalog.

> [!WARNING]
> Single-file storage treats every validly named `.json` or `.json.bak` file in its directory as a slot candidate. Keep settings outside that directory.

## Partial saves

[↑ Contents](#contents)

Use this setup **instead of** the single-file constructor. Register every part before creating the service. The initial scan freezes registration. `TData` must be a class with a public parameterless constructor.

```csharp
var storage = new MultiFileStorage<GameData, MenuDetails>(
    Path.Combine(ConstSaveService.SAVES_FOLDER_PATH, "worlds"),
    backupParts: true);

SavePartHandle dayPart = storage.Register<int>(
    "Day", 1, data => data.Day, (data, day) => data.Day = day);
SavePartHandle inventoryPart = storage.Register<InventoryData>(
    "Inventory", 1, data => data.Inventory,
    (data, inventory) => data.Inventory = inventory);

var saves = new SaveService<GameData, MenuDetails>(storage, version: 1);
```

Use the [new game snippet](#quick-start) to create the first full snapshot in this directory. Only fields covered by registered getters persist. Keep related changes together so a purchase cannot save the item without the payment.

```csharp
var game = saves.ActiveSlotData;
if (game == null || game.Inventory.HasHelmet || game.Inventory.Gold < 100)
    return;

var meta = saves.ActiveMetadata;
game.Inventory.Gold -= 100;
game.Inventory.HasHelmet = true;
if (!saves.SaveParts(meta.Name, game, meta.Details, inventoryPart))
    return;

game = saves.ActiveSlotData;
```

> [!IMPORTANT]
> `SaveParts` rebuilds the active object from the committed snapshot. Reacquire it after each successful call. Unselected parts come from disk, so unsaved edits to them disappear from the new active model. The supplied metadata always replaces the previous summary.

If the purchase also advances the day, replace the save call above with one commit covering both parts.

```csharp
game.Day++;
var summary = meta.Details;
summary.Day = game.Day;
if (!saves.SaveParts(meta.Name, game, summary, dayPart, inventoryPart))
    return;
```

## Recovery and compatibility

**Single file** - `Slot_0.json` holds the entire slot. A normal overwrite keeps the previous readable file as `Slot_0.json.bak`. Loading tries the primary first, then the backup. After fallback, the next overwrite preserves the good backup.

**Multiple files** - after the helmet purchase the slot looks like this. A, B and C stand for 32-digit hexadecimal GUIDs.

```text
Slot_0/
├── manifest.json        Day → A, Inventory → C
├── manifest.json.bak    Day → A, Inventory → B
└── Parts/
    ├── A.json           day 1
    ├── B.json           500 gold, no helmet
    └── C.json           400 gold, helmet owned
```

Storage writes C, verifies A + C together, then replaces the manifest. It keeps B while the backup references it. A read tries each part's own backup first if needed, then falls back to the previous **whole manifest** if assembly fails.

With `backupParts: true`, each newly written part also gets a verified `.json.bak` copy (omitted above). The default is `false`. Without a copy, losing shared part A can break both snapshots.

| Change | Behavior |
| --- | --- |
| Single-file version changes | The reader attempts deserialization even when versions differ. Slot reads supply no migration callback. |
| Multi-file version changes | `Manifest.SaveVersion` must match the service version. Each known payload must match its registered version. Plan conversion before changing either. |
| A build lacks a JSON field | [ExtensibleSaveData](#extensiblesavedata) preserves unknown fields on loaded objects. |
| DLC adds a part | Pass `optional: true` to allow older manifests without that key. A listed part must still be readable. |
| DLC is disabled | Unknown parts are checked for integrity and identity. Their references survive even a full overwrite of that slot. |

If neither snapshot is readable, the slot can disappear from the menu while its name remains reserved. Preserve the files for recovery. A normal overwrite refuses to replace two unreadable snapshots.

## API reference

[↑ Contents](#contents) · [Quick start](#quick-start) · [Partial saves](#partial-saves)

### ISaveService

[Source](ISaveService.cs) · [↑ Contents](#contents)

Use `ISaveService<TData, TDetails>` as the game-facing dependency. `TData` is the playable state. `TDetails` is a struct copied into each menu entry.

```csharp
bool CanStart(ISaveService<GameData, MenuDetails> service)
    => service.SlotCatalog.HasFreeSlot;
```

| Member | Contract |
| --- | --- |
| `SlotCatalog` | Read-only view of the menu entries and creation limit |
| `ActiveMetadata`, `ActiveSlotData` | Last successful selection, both initially `default` |
| `CreateNewSlot(data, details, name)` | Creates and activates a new slot. See [results](#eslotcreationresult). |
| `OverwriteSlot(name, data, details)` | Writes all known data. Returns `false` for invalid or missing names. |
| `SaveParts(name, data, details, params parts)` | Writes selected parts together. Same name failure as overwrite. |
| `LoadSlot(name, out data)` | Returns `false` and default output on an invalid name or failed read. Keeps the previous selection. |
| `RefreshSlots()` | Rescans storage and reconciles the catalog. |
| `DeleteSlot(name)` | Returns `false` for an invalid or absent name. |
| `DeleteAllSaves()` | Removes all slots managed by this storage. |
| `Dispose()` | Call at owner shutdown. The base implementation is empty. Save explicitly first. |

<details>
<summary>When a call throws instead of returning a result</summary>

- A write reaching the service with null data throws `ArgumentNullException`.
- `SaveParts` checks storage support first (`NotSupportedException`), then requires a nonempty selection (`ArgumentException`). For an existing slot, multi-file storage rejects null, repeated and foreign handles.
- File access and commit failures can throw even for methods returning `bool`. Handle `IOException` and `UnauthorizedAccessException` at the game boundary before reporting success.

</details>

### SaveService API

[Source](SaveService.cs) · [↑ Contents](#contents)

`SaveService<TData, TDetails>` implements the [service contract](#isaveservice). Both constructors take a required version and an optional `slotLimit` (default 10).

```csharp
var files = new SingleFileStorage<GameData, MenuDetails>(
    ConstSaveService.SLOTS_FOLDER_PATH);
var service = new SaveService<GameData, MenuDetails>(files, version: 1);
```

Passing a directory instead of `files` creates the same storage internally. Subclasses can use [standalone file helpers](#standalone-settings).

<details>
<summary>Internal state and call order</summary>

| Member | Role |
| --- | --- |
| `_storage`, `_version`, `_catalog` | Selected backend, requested save version and mutable metadata list |
| `Exists` | Validates the name before checking storage. |
| `Write` | Wraps data and UTC metadata in a slot. Calls `Write` or `WriteParts`, then `Activate`. |
| `Activate` | Restores the name, sets both active properties, then updates the catalog so observers see the new selection. |
| `ClearActive` | Resets both properties before catalog deletion notifications. |

</details>

### ESlotCreationResult

[Source](ISaveService.cs) · [↑ Contents](#contents)

Check the result of [creating a slot](#quick-start) before entering gameplay. Validation runs in the order below.

| Value | Suggested response |
| --- | --- |
| `InvalidName` | Ask for a valid file name. |
| `NameInUse` | Offer another name or load the existing slot. A backup alone reserves the name. |
| `LimitReached` | Show existing slots and let the player choose one to manage. |
| `Created` | Continue with `saves.ActiveSlotData`. |

### SaveSlot

[Source](SaveSlotsData/SaveSlot.cs) · [↑ Contents](#contents)

`SaveSlot<TSlotSaveData, TMetadataDetails>` carries two public fields between service and storage. `Data` holds gameplay state. `Metadata` holds the menu summary. A custom backend can build a snapshot like this.

```csharp
var snapshot = new SaveSlot<GameData, MenuDetails>
{
    Data = new GameData(),
    Metadata = new Metadata<MenuDetails>(DateTime.UtcNow, new MenuDetails { Day = 1 })
};
```

### Metadata

[Source](SaveSlotsData/Metadata.cs) · [↑ Contents](#contents)

This readonly struct stores UTC `UpdatedAt` and project-specific `Details`. The two-argument JSON constructor leaves `Name` unset because the file or directory supplies it. Use the three-argument constructor for a named entry or `WithName` to copy an existing one.

```csharp
var entry = snapshot.Metadata.WithName("Slot_0");
var label = $"{entry.Name} · Day {entry.Details.Day} · {entry.UpdatedAt.ToLocalTime():g}";
```

### ExtensibleSaveData

[Source](ExtensibleSaveData.cs) · [↑ Contents](#contents)

This optional abstract base captures unknown JSON properties in `ExtraData`, a dictionary of `JsonElement` values marked with `[JsonExtensionData]`. Derive each nested object that needs preservation, as in the [example model](#quick-start).

```csharp
// Keep unknown inventory fields by editing the loaded instance.
if (saves.LoadSlot("Slot_0", out var loaded))
    loaded.Inventory.Gold += 25;
```

Replacing the inventory with a fresh instance discards its extension data unless you copy it. Save the edited model explicitly.

### IMetadataSlotsCatalog

[Source](SaveSlotsData/IMetadataSlotsCatalog.cs) · [↑ Contents](#contents)

The menu reads `Slots` as an `IReadOnlyObservableList<Metadata<TDetails>>`. `Count` tracks visible entries. `HasFreeSlot` means `Count < Limit`. A specific name may still be taken.

```csharp
var menu = saves.SlotCatalog;
var capacity = $"{menu.Count}/{menu.Limit}";
bool showNewGame = menu.HasFreeSlot;
```

### MetadataSlotsCatalog

[Source](SaveSlotsData/MetadataSlotsCatalog.cs) · [↑ Contents](#contents)

The service owns this mutable catalog. Its constructor clamps the requested limit to 1–20 (`MAX_SLOTS_LIMIT`). The service enforces capacity during creation. Direct catalog changes only affect the in-memory `_slots` list.

```csharp
var preview = new MetadataSlotsCatalog<MenuDetails>(5);
preview.Set("Slot_0", snapshot.Metadata);
preview.Remove("slot_0");  // Case-insensitive match.
preview.Clear();
```

<details>
<summary>How refresh avoids redundant menu updates</summary>

`Set` adds or replaces an entry and keeps its original spelling. `Remove` reports whether it found the name. `Clear` empties the list. Internal `ReplaceAll` removes missing names using `Contains`, then uses `FindIndex` and `IsSame` to update only new or changed entries. `SlotNameMatch` ignores case. `IsSame` compares the timestamp and details.

</details>

### ISaveStorage

[Source](Storage/ISaveStorage.cs) · [↑ Contents](#contents)

A backend implements the following operations. Game code normally goes through the service because direct storage calls bypass active state and catalog updates.

```csharp
ISaveStorage<GameData, MenuDetails> backend = files;
foreach (var name in backend.GetSlotNames())
    if (backend.TryRead(name, 1, out var slot))
        UnityEngine.Debug.Log($"{name} · Day {slot.Data.Day}");
```

| Method | Responsibility |
| --- | --- |
| `Exists(name)` | Check whether a primary or backup reserves the name. |
| `GetSlotNames()` | Enumerate candidates, including backup-only slots. |
| `TryRead(name, version, out slot)` | Return a complete readable snapshot when possible. |
| `Write(name, version, slot, replaceExisting)` | Create or replace a full snapshot. |
| `Delete(name)`, `DeleteAll()` | Remove one or all candidates and their backups. |

### SingleFileStorage

[Source](Storage/SingleFileStorage.cs) · [↑ Contents](#contents)

The [constructor example](#saveservice-api) passes a dedicated directory. `_directory` stores its absolute path. `SlotPath` validates names before appending `.json`. `GetSlotNames` merges primary and backup names case-insensitively.

```csharp
bool reserved = files.Exists("Slot_0");
bool readable = files.TryRead("Slot_0", 1, out var restored);
```

`TryReadFile` checks file integrity, non-null data and a non-default timestamp. `TryRead` and `Write` use these checks for [backup recovery](#recovery-and-compatibility).

### IPartialSaveStorage

[Source](Storage/IPartialSaveStorage.cs) · [↑ Contents](#contents)

Extends `ISaveStorage` with `WriteParts(name, version, slot, parts)`. It returns the complete verified model, including unchanged parts. Check support before offering partial saves.

```csharp
bool SupportsParts(ISaveStorage<GameData, MenuDetails> backend)
    => backend is IPartialSaveStorage<GameData, MenuDetails>;
```

### MultiFileStorage

[Source](Storage/MultiFileStorage.cs) · [↑ Contents](#contents) · [Setup and purchase example](#partial-saves)

The constructor accepts a directory and `backupParts` (default `false`). `Register<TPart>` creates one mapping per persisted part and returns its handle.

| Argument | Meaning |
| --- | --- |
| `name` | Stable, valid file-style key, unique ignoring case |
| `version` | Expected payload version for this part |
| `getter` / `setter` | Extract the value on write / restore it into a fresh model on read |
| `optional` | Allow a missing key on read and keep the model default. Defaults to `false`. |

<details>
<summary>Private types and fields, with the inventory example</summary>

| Type | Example after the purchase |
| --- | --- |
| `Part` | `Handle` identifies Inventory. `Optional` is false. `Write` extracts inventory and `Read` checks its version before invoking the setter. |
| `Manifest` | `SaveVersion = 1`, `Metadata` describes day 1 and `Parts` maps Day to A and Inventory to C. |
| `Payload<T>` | File C contains `Id = C`, `Version = 1` and `Value` with 400 gold and the helmet. |

`_root` is the absolute directory. `_backupParts` controls extra copies. `_gate` serializes operations on this instance. `_parts` maps keys to descriptors. `_configured` freezes registration. `MANIFEST`, `BACKUP` and `FORMAT` specify `manifest.json`, `.bak` and file envelope version 1.

</details>

<details>
<summary>Commit, read and cleanup methods</summary>

- `Configure` requires at least one registration and locks the mapping when listing, reading or committing. Late registration throws `InvalidOperationException`.
- `Write` selects all registered parts. `WriteParts` validates the handles. Both call `Commit`, which checks the previous snapshot, writes new payloads, verifies the assembled model and publishes the manifest.
- `ReadSnapshot` checks manifest structure, timestamp and save version. `ReadParts` rebuilds the model, rejecting duplicate keys, empty IDs and missing required keys. `ReadPart` dispatches known and unknown entries. `ReadPayload` verifies the file and expected ID.
- `ManifestPath` validates the slot name. `HasManifest` checks both copies. `PartsDirectory` and `PartPath` resolve payload locations.
- `Prune` removes recognized payload files and backups unreferenced by either retained manifest. Cleanup is best effort. `Delete` removes both manifests and prunes all recognized parts. Empty directories can remain.

</details>

### SavePartHandle

[Source](Storage/SavePartHandle.cs) · [↑ Contents](#contents)

An opaque token returned by `Register`. Its constructor and `Name` are internal. Keep the token from the same storage instance. A matching name alone is insufficient.

```csharp
SavePartHandle[] changed = { dayPart, inventoryPart };
// Pass changed as the final argument to saves.SaveParts(...).
```

### ConstSaveService

[Source](Tools/ConstSaveService.cs) · [↑ Contents](#contents)

`SAVES_FOLDER_PATH` points to `Application.persistentDataPath/saves`. `SLOTS_FOLDER_PATH` adds `/slots`. The file helpers use `EXTENSION_JSON` (`.json`), `EXTENSION_TEMP` (`.tmp`) and `EXTENSION_BACKUP` (`.bak`).

```csharp
var settingsPath = Path.Combine(ConstSaveService.SAVES_FOLDER_PATH, "settings.json");
```

### SaveServiceTool

[Source](Tools/SaveServiceTool.cs) · [↑ Contents](#contents)

Static JSON and file helpers shared by both backends. Use object-shaped data for standalone files because the reader expects a JSON object.

```csharp
if (SaveServiceTool.IsValidSlotName("Slot_0"))
{
    var path = SaveServiceTool.GetSaveSlotPath(ConstSaveService.SLOTS_FOLDER_PATH, "Slot_0");
    bool taken = SaveServiceTool.SlotFileExists(path);
}
```

| Method | Behavior |
| --- | --- |
| `IsValidSlotName` | Rejects blank or untrimmed names, trailing dots, invalid file characters, reserved device names and names exceeding 255 characters with `.json.bak`. |
| `GetSaveSlotPath` | Combines a directory and an already validated name with `.json`. |
| `SlotFileExists` | Checks the primary and backup paths without reading contents. |
| `TryLoadSaveFile<T>` | Checks one file, optionally migrates older data, then deserializes. Returns `false` on failure. |
| `WriteSave<T>` | Writes a temporary file, then moves or replaces it. Use `keepExistingBackup: true` after recovering from a backup. |

<details>
<summary>JSON envelope and internal helpers</summary>

`CreateJsonOptions` builds `JsonOptions` with indented output, public fields included and read-only properties ignored. `EnsureSaveDirectoryExists` creates the parent directory. Files contain `Version`, `Hash` and `Data`. `CreateHmacKey` initializes the stable `HMAC_KEY`. `ComputeHash` calculates HMAC-SHA256 over compact JSON for `Data`. The file remains readable JSON.

</details>

### Standalone settings

[Source](SaveService.cs) · [↑ Contents](#contents)

A subclass can expose protected `TryLoad<T>` (primary, then backup) or `LoadOrCreate<T>` (same fallback, then a new in-memory default). Neither writes automatically.

```csharp
public sealed class Settings
{
    public float Volume = 1f;
}

public sealed class GameSaves : SaveService<GameData, MenuDetails>
{
    public GameSaves() : base(ConstSaveService.SLOTS_FOLDER_PATH, version: 1) { }

    public Settings ReadSettings(string path) =>
        LoadOrCreate<Settings>(path, version: 2, migrate: (json, oldVersion) =>
        {
            if (oldVersion < 2 && json["Volume"] == null)
                json["Volume"] = 1f;
        });
}
```

The migration callback receives the verified data object and stored version. Persist the result explicitly. This example preserves an existing backup if the primary cannot be read.

```csharp
var owner = new GameSaves();
var settings = owner.ReadSettings(settingsPath);
settings.Volume = 0.75f;
bool validPrimary = SaveServiceTool.TryLoadSaveFile<Settings>(
    settingsPath, 2, null, out _);
SaveServiceTool.WriteSave(settingsPath, settings, version: 2,
    replaceExisting: true, keepExistingBackup: !validPrimary);
```

[↑ Contents](#contents)
