using System;
using System.Linq;
using UnityEngine;
using System.Collections.Generic;

namespace Helpers
{
public class SaveSlotCatalog<TMetadataDetails> where TMetadataDetails: struct
{
#region Fields

    public int Limit { get; }
    public int Count => _slots.Count;
    public bool HasFreeSlot => Count < Limit;
    public IReadOnlyCollection<SaveSlotMetadata<TMetadataDetails>> Slots => _slots.Values.OrderBy(slot => slot.Number).ToArray();

    readonly Dictionary<int, SaveSlotMetadata<TMetadataDetails>> _slots = new();
    const int MAX_SLOTS_LIMIT = 20;

#endregion

#region Public methods

    public SaveSlotCatalog(int limit)
    {
        if (limit is < 1 or > MAX_SLOTS_LIMIT)
            Debug.LogWarning($"Limit out of range (1 - 20). Requested: {limit}, will be clamp");

        Limit = Math.Clamp(limit, 1, MAX_SLOTS_LIMIT);
    }

    public void Set(SaveSlotMetadata<TMetadataDetails> metadata) => _slots[metadata.Number] = metadata;
    public bool Remove(int number) => _slots.Remove(number);
    public bool TryGet(int number, out SaveSlotMetadata<TMetadataDetails> metadata) => _slots.TryGetValue(number, out metadata);

    public int GetFirstFreeNumber()
    {
        if (!HasFreeSlot)
            throw new InvalidOperationException("No free save slot.");

        for (var number = 1; number <= Limit; number++)
            if (!_slots.ContainsKey(number))
                return number;

        throw new InvalidOperationException("No free save slot.");
    }

    public SaveSlotMetadata<TMetadataDetails> GetOldest()
    {
        if (Count == 0)
            throw new InvalidOperationException("No save slots.");

        return _slots.Values
                     .OrderBy(slot => slot.UpdatedAt)
                     .ThenBy(slot => slot.Number)
                     .First();
    }

#endregion
}
}
