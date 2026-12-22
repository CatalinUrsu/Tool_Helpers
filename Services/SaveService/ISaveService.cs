using System;
using System.Collections.Generic;

namespace Helpers.Services
{
public enum SlotCreationResult
{
    Created,
    NameInUse,
    InvalidName,
    LimitReached
}

public interface ISaveService<TMetadataDetails> : IDisposable where TMetadataDetails : struct
{
    ISaveSlotCatalog<TMetadataDetails> SlotCatalog { get; }
    string ActiveSlotName { get; }

    /// <summary>
    /// Creates a slot without replacing an existing file. Pass null for a unique name derived from <paramref name="defaultName"/>.
    /// </summary>
    SlotCreationResult CreateNewSlot<TSaveData>(TSaveData data, TMetadataDetails details, int version, string defaultName, string name = null);

    bool OverwriteSlot<TSaveData>(string name, int version, TSaveData data, TMetadataDetails details);

    bool LoadSlot<TSaveData>(string name, int version, out TSaveData data);

    /// <summary>
    /// Rebuilds the catalog from readable slot files and backups.
    /// </summary>
    /// <param name="version">The current save format version.</param>
    /// <typeparam name="TSaveData">The type of the progress stored in a slot.</typeparam>
    void RefreshSlots<TSaveData>(int version);

    void Flush();

    bool DeleteSlot(string name);

    void Delete(string filePath);

    /// <summary>
    /// Deletes all slot files and their backups, clears the catalog and resets the active slot.
    /// </summary>
    void DeleteAllSaves();
}
}
