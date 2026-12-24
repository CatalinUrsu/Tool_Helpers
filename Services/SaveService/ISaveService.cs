using System;
using System.Collections.Generic;

namespace Helpers.Services
{
public enum ESlotCreationResult
{
    Created,
    NameInUse,
    InvalidName,
    LimitReached
}

public interface ISaveService<TMetadataDetails> : IDisposable where TMetadataDetails : struct
{
    ISaveSlotCatalog<TMetadataDetails> SlotCatalog { get; }
    SlotMetadata<TMetadataDetails> ActiveSlotMetadata { get; }

    /// <summary>
    /// Creates a slot without replacing an existing file. Pass null for a unique name derived from <paramref name="defaultName"/>.
    /// </summary>
    ESlotCreationResult CreateNewSlot<TSaveData>(TSaveData data, TMetadataDetails details, int version, string name);

    /// <summary>
    ///
    /// </summary>
    /// <param name="name"></param>
    /// <param name="version"></param>
    /// <param name="data"></param>
    /// <param name="details"></param>
    /// <typeparam name="TSaveData"></typeparam>
    /// <returns></returns>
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
