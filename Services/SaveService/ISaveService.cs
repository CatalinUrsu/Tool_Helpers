using System;

namespace Helpers.Services
{
/// <summary>Check this result before starting a new game. Only Created means the slot was written.</summary>
public enum ESlotCreationResult
{
    Created,
    NameInUse,
    InvalidName,
    LimitReached
}

/// <summary>Use this service to manage named slots. Creating, loading or writing a slot makes it active.</summary>
public interface ISaveService<TData, TDetails> : IDisposable where TDetails : struct
{
    IMetadataSlotsCatalog<TDetails> SlotCatalog { get; }
    Metadata<TDetails> ActiveMetadata { get; }
    TData ActiveSlotData { get; }

    /// <summary>Creates and activates a slot. Returns a conflict, invalid name or limit result without overwriting.</summary>
    ESlotCreationResult CreateNewSlot(TData data, TDetails details, string name);

    /// <summary>Writes all known data and activates the slot. Returns false for invalid or missing names.</summary>
    bool OverwriteSlot(string name, TData data, TDetails details);

    /// <summary>Commits registered parts together. Invalid handles throw, missing slots return false, single files are unsupported.</summary>
    bool SaveParts(string name, TData data, TDetails details, params SavePartHandle[] parts);

    /// <summary>Activates a verified snapshot or returns false and default data without changing the active slot.</summary>
    bool LoadSlot(string name, out TData data);

    /// <summary>Rebuilds the catalog from readable snapshots, including backup-only slots.</summary>
    void RefreshSlots();

    /// <summary>Removes the slot and its backups. Returns false for invalid or missing names.</summary>
    bool DeleteSlot(string name);

    /// <summary>Deletes slots in this storage and resets active state after successful deletion.</summary>
    void DeleteAllSaves();
}
}
