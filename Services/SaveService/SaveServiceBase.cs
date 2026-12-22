using System;
using System.IO;
using System.Text.Json.Nodes;
using System.Collections.Generic;

namespace Helpers.Services
{
/// <summary>
/// Provides reliable save/load operations using JSON serialization.
///
/// Features:
/// • Atomic file replacement.
/// • Automatic backup creation.
/// • Save integrity verification (HMAC-SHA256 of the JSON written to disk, so new fields in the type do not break old saves).
/// • Save version + migrate callback for format changes.
/// • UTF-8 encoding.
/// • System.Text.Json serialization.
/// </summary>
public abstract class SaveServiceBase<TMetadataDetails> : ISaveService<TMetadataDetails>, IDisposable where TMetadataDetails : struct
{
#region Fields

    public ISaveSlotCatalog<TMetadataDetails> SlotCatalog => _сatalog;
    public string ActiveSlotName { get; private set; }

    protected readonly SaveSlotCatalog<TMetadataDetails> _сatalog;
    readonly string _slotsDirectory;

#endregion

#region Public methods

    protected SaveServiceBase(int slotLimit = 10) : this(ConstSaveService.SLOTS_FOLDER_PATH, slotLimit) { }

    // Allows tests to use a temporary directory instead of touching the player's saves.

    protected SaveServiceBase(string slotsDirectory, int slotLimit)
    {
        _slotsDirectory = Path.GetFullPath(slotsDirectory);
        _сatalog = new SaveSlotCatalog<TMetadataDetails>(slotLimit);
    }

    public virtual SlotCreationResult CreateNewSlot<TSaveData>(TSaveData data, TMetadataDetails details, int version, string defaultName, string name = null)
    {
        var slotName = name ?? defaultName;

        if (!SaveServiceTool.IsValidSlotName(slotName))
            return SlotCreationResult.InvalidName;

        if (name != null && SaveServiceTool.SlotFileExists(SaveServiceTool.GetSaveSlotPath(_slotsDirectory, name)))
            return SlotCreationResult.NameInUse;

        if (!_сatalog.HasFreeSlot)
            return SlotCreationResult.LimitReached;

        // Add a suffix to a default name if a save already uses it (e.g. "2023_01_01_12-00", "2023_01_01_12-00 (2)", "2023_01_01_12-00 (3)", etc.).
        if (name == null)
        {
            var suffix = 2;
            while (SaveServiceTool.SlotFileExists(SaveServiceTool.GetSaveSlotPath(_slotsDirectory, slotName)))
            {
                slotName = $"{defaultName} ({suffix})";
                if (!SaveServiceTool.IsValidSlotName(slotName))
                    return SlotCreationResult.InvalidName;

                suffix++;
            }
        }

        WriteSlot(slotName, version, data, details, replaceExisting: false);
        return SlotCreationResult.Created;
    }

    public bool OverwriteSlot<TSaveData>(string name, int version, TSaveData data, TMetadataDetails details)
    {
        if (!SaveServiceTool.IsValidSlotName(name) || !SaveServiceTool.SlotFileExists(SaveServiceTool.GetSaveSlotPath(_slotsDirectory, name)))
            return false;

        WriteSlot(name, version, data, details, replaceExisting: true);
        return true;
    }

    public bool LoadSlot<TSaveData>(string name, int version, out TSaveData data)
    {
        data = default;
        if (!SaveServiceTool.IsValidSlotName(name) || !TryReadSlot<TSaveData>(name, version, out var slot))
            return false;

        data = slot.Data;
        ActiveSlotName = name;
        _сatalog.Set(name, slot.Metadata);
        return true;
    }

    public void RefreshSlots<TSaveData>(int version)
    {
        var slots = new List<SlotMetadata<TMetadataDetails>>();
        if (!Directory.Exists(_slotsDirectory))
        {
            _сatalog.ReplaceAll(slots);
            return;
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Enumerate all files in the slots directory, including backups, and extract valid slot names.
        foreach (var path in Directory.EnumerateFiles(_slotsDirectory))
        {
            var fileName = Path.GetFileName(path);

            if (fileName.EndsWith(ConstSaveService.EXTENSION_JSON + ConstSaveService.EXTENSION_BACKUP, StringComparison.OrdinalIgnoreCase))
                fileName = Path.GetFileNameWithoutExtension(fileName);

            if (fileName.EndsWith(ConstSaveService.EXTENSION_JSON, StringComparison.OrdinalIgnoreCase))
                names.Add(Path.GetFileNameWithoutExtension(fileName));
        }

        // Read each slot file and add its metadata to the catalog if valid.
        foreach (var name in names)
        {
            if (SaveServiceTool.IsValidSlotName(name) && TryReadSlot<TSaveData>(name, version, out var slot))
                slots.Add(slot.Metadata.WithName(name));
        }

        _сatalog.ReplaceAll(slots);
    }

    public abstract void Flush();

    public bool DeleteSlot(string name)
    {
        if (!SaveServiceTool.IsValidSlotName(name))
            return false;

        var saveSlotPath = SaveServiceTool.GetSaveSlotPath(_slotsDirectory, name);

        if (!SaveServiceTool.SlotFileExists(saveSlotPath))
            return false;

        Delete(saveSlotPath);
        if (string.Equals(ActiveSlotName, name, StringComparison.OrdinalIgnoreCase))
            ActiveSlotName = null;

        _сatalog.Remove(name);

        return true;
    }

    public void Delete(string filePath)
    {
        if (File.Exists(filePath))
            File.Delete(filePath);

        var backupPath = filePath + ConstSaveService.EXTENSION_BACKUP;

        if (File.Exists(backupPath))
            File.Delete(backupPath);
    }

    public void DeleteAllSaves()
    {
        // Delete all slot files and their backups in the slots directory.
        if (Directory.Exists(_slotsDirectory))
        {
            foreach (var path in Directory.EnumerateFiles(_slotsDirectory))
            {
                if (path.EndsWith(ConstSaveService.EXTENSION_JSON, StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith(ConstSaveService.EXTENSION_JSON + ConstSaveService.EXTENSION_BACKUP, StringComparison.OrdinalIgnoreCase))
                    File.Delete(path);
            }
        }

        // Clear the catalog and reset the active slot name.
        ActiveSlotName = null;
        _сatalog.Clear();
    }

    public virtual void Dispose() => _сatalog.Dispose();

#endregion

#region Protected methods

    /// <summary>
    /// Loads the main file or falls back to its .bak copy. Returns a new instance if neither can be loaded.
    /// </summary>
    /// <typeparam name="T">The type to deserialize from JSON, such as settings data or a save slot.</typeparam>
    /// <returns>The loaded instance or a new instance if loading failed.</returns>
    protected T LoadOrCreate<T>(string filePath, int version = 0, Action<JsonObject, int> migrate = null) where T : class, new() =>
        TryLoad(filePath, version, migrate, out T loaded) ? loaded : new T();

    /// <summary>
    /// Loads the main file or falls back to its .bak copy. Returns false if neither can be loaded.
    /// </summary>
    /// <typeparam name="T">The type to deserialize from JSON, such as settings data or a save slot.</typeparam>
    protected bool TryLoad<T>(string filePath, int version, Action<JsonObject, int> migrate, out T value)
    {
        value = default!;

        if (SaveServiceTool.TryLoadSaveFile(filePath, version, migrate, out value))
            return true;

        var backupPath = filePath + ConstSaveService.EXTENSION_BACKUP;
        return SaveServiceTool.TryLoadSaveFile(backupPath, version, migrate, out value);
    }

#endregion

#region Private methods

    void WriteSlot<TSaveData>(string name, int version, TSaveData data, TMetadataDetails details, bool replaceExisting)
    {
        if (data is null)
            throw new ArgumentNullException(nameof(data));

        var metadata = new SlotMetadata<TMetadataDetails>(DateTime.UtcNow, details);
        var slot = new SaveSlot<TSaveData, TMetadataDetails> { Data = data, Metadata = metadata };
        var slotPath = SaveServiceTool.GetSaveSlotPath(_slotsDirectory, name);
        SaveServiceTool.WriteSave(slotPath, slot, version, replaceExisting);

        ActiveSlotName = name;
        _сatalog.Set(name, metadata);
    }

    bool TryReadSlot<TSaveData>(string name, int version, out SaveSlot<TSaveData, TMetadataDetails> slot)
    {
        var slotPath = SaveServiceTool.GetSaveSlotPath(_slotsDirectory, name);
        return TryLoad(slotPath, version, null, out slot) &&
               slot is { Data: not null } && slot.Metadata.UpdatedAt != default;
    }

#endregion
}
}
