using System;
using System.Text.Json.Nodes;
using System.Collections.Generic;

namespace Helpers.Services
{
/// <summary>
/// Manages slots for one save type.
/// Pass a directory for single-file saves or a configured storage instance.
/// </summary>
public class SaveService<TData, TDetails> : ISaveService<TData, TDetails> where TDetails : struct
{
#region Fields

    readonly ISaveStorage<TData, TDetails> _storage;
    readonly MetadataSlotsCatalog<TDetails> _catalog;
    readonly int _version;

    public IMetadataSlotsCatalog<TDetails> SlotCatalog => _catalog;
    public Metadata<TDetails> ActiveMetadata { get; private set; }
    public TData ActiveSlotData { get; private set; }

#endregion

#region Public methods

    /// <summary>Opens the catalog in a dedicated directory with one JSON file per slot.</summary>
    public SaveService(string directory, int version, int slotLimit = 10) : this(new SingleFileStorage<TData, TDetails>(directory), version, slotLimit) { }

    /// <summary>Scans the supplied storage immediately. Register all parts before calling this constructor.</summary>
    public SaveService(ISaveStorage<TData, TDetails> storage, int version, int slotLimit = 10)
    {
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        _version = version;
        _catalog = new MetadataSlotsCatalog<TDetails>(slotLimit);
        RefreshSlots();
    }

    /// <summary>Creates and activates a slot only if the name is valid, unused and within the slot limit.</summary>
    public ESlotCreationResult CreateNewSlot(TData data, TDetails details, string name)
    {
        if (!SaveServiceTool.IsValidSlotName(name))
            return ESlotCreationResult.InvalidName;
        if (_storage.Exists(name))
            return ESlotCreationResult.NameInUse;
        if (!_catalog.HasFreeSlot)
            return ESlotCreationResult.LimitReached;

        Write(name, data, details, false);
        return ESlotCreationResult.Created;
    }

    /// <summary>Replaces all known data in an existing slot. Returns false if the name is invalid or missing.</summary>
    public bool OverwriteSlot(string name, TData data, TDetails details)
    {
        if (!Exists(name))
            return false;

        Write(name, data, details, true);
        return true;
    }

    /// <summary>Commits the selected parts together. The active model includes unchanged values from disk.</summary>
    public bool SaveParts(string name, TData data, TDetails details, params SavePartHandle[] parts)
    {
        if (_storage is not IPartialSaveStorage<TData, TDetails>)
            throw new NotSupportedException("This storage only supports complete saves.");
        if (parts == null || parts.Length == 0)
            throw new ArgumentException("Select at least one part.", nameof(parts));
        if (!Exists(name))
            return false;

        Write(name, data, details, true, parts);
        return true;
    }

    /// <summary>Activates a verified snapshot. On failure the previous slot stays active.</summary>
    public bool LoadSlot(string name, out TData data)
    {
        data = default;
        if (!SaveServiceTool.IsValidSlotName(name) || !_storage.TryRead(name, _version, out var slot))
            return false;

        data = slot.Data;
        Activate(name, slot);
        return true;
    }

    /// <summary>Rescans storage after external changes without switching the active slot.</summary>
    public void RefreshSlots()
    {
        var slots = new List<Metadata<TDetails>>();
        foreach (var name in _storage.GetSlotNames())
            if (_storage.TryRead(name, _version, out var slot))
                slots.Add(slot.Metadata.WithName(name));

        _catalog.ReplaceAll(slots);
    }

    /// <summary>Deletes both snapshots and releases the active model if it belongs to this slot.</summary>
    public bool DeleteSlot(string name)
    {
        if (!Exists(name))
            return false;

        _storage.Delete(name);
        if (string.Equals(name, ActiveMetadata.Name, StringComparison.OrdinalIgnoreCase))
            ClearActive();
        _catalog.Remove(name);
        return true;
    }

    /// <summary>Removes slots from this storage and clears the active selection.</summary>
    public void DeleteAllSaves()
    {
        _storage.DeleteAll();
        ClearActive();
        _catalog.Clear();
    }

    /// <summary>Ends catalog notifications without saving pending changes.</summary>
    public virtual void Dispose() { }

#endregion

#region Protected methods

    /// <summary>Uses defaults when neither file can be read. The new instance stays in memory until explicitly saved.</summary>
    protected T LoadOrCreate<T>(string filePath, int version = 0, Action<JsonObject, int> migrate = null) where T : class, new() =>
        TryLoad(filePath, version, migrate, out T loaded) ? loaded : new T();

    /// <summary>Tries the backup if reading or migrating the main file fails.</summary>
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

    /// <summary>Reject invalid names before accessing the filesystem.</summary>
    bool Exists(string name) => SaveServiceTool.IsValidSlotName(name) && _storage.Exists(name);

    /// <summary>Only publish after committing. Partial writes return unchanged parts from disk.</summary>
    void Write(string name, TData data, TDetails details, bool replace, SavePartHandle[] parts = null)
    {
        if (data is null)
            throw new ArgumentNullException(nameof(data));

        var slot = new SaveSlot<TData, TDetails> { Data = data, Metadata = new Metadata<TDetails>(DateTime.UtcNow, details) };
        if (parts == null)
            _storage.Write(name, _version, slot, replace);
        else
            slot.Data = ((IPartialSaveStorage<TData, TDetails>)_storage).WriteParts(name, _version, slot, parts);

        Activate(name, slot);
    }

    /// <summary>Restore the non-serialized name before notifying catalog observers.</summary>
    void Activate(string name, SaveSlot<TData, TDetails> slot)
    {
        ActiveMetadata = slot.Metadata.WithName(name);
        ActiveSlotData = slot.Data;
        _catalog.Set(name, ActiveMetadata);
    }

    /// <summary>Release the model before notifying subscribers of deletion.</summary>
    void ClearActive()
    {
        ActiveMetadata = default;
        ActiveSlotData = default;
    }

#endregion
}
}
