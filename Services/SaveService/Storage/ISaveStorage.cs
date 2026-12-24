using System.Collections.Generic;

namespace Helpers.Services
{
/// <summary>
/// Implement this interface to add a storage format.
/// The save service manages the catalog and active slot.
/// </summary>
public interface ISaveStorage<TData, TDetails> where TDetails : struct
{
    /// <summary>Checks for a main or backup snapshot, even if unreadable.</summary>
    bool Exists(string name);

    /// <summary>Lists candidate names including backups, empty for an absent directory.</summary>
    IEnumerable<string> GetSlotNames();

    /// <summary>Reads a complete valid snapshot for this version or returns false if neither copy works.</summary>
    bool TryRead(string name, int version, out SaveSlot<TData, TDetails> slot);

    /// <summary>Publishes a slot, throwing on a conflicting create or failed write.</summary>
    void Write(string name, int version, SaveSlot<TData, TDetails> slot, bool replaceExisting);

    /// <summary>Removes a named slot and backups, propagating I/O errors.</summary>
    void Delete(string name);

    /// <summary>Removes all slots owned by this storage, propagating I/O errors.</summary>
    void DeleteAll();
}
}
