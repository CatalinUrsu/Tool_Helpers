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
    public IReadOnlyDictionary<string, SlotMetadata<TMetadataDetails>> Slots => new Dictionary<string, SlotMetadata<TMetadataDetails>>(_slots, StringComparer.OrdinalIgnoreCase);

    readonly Dictionary<string, SlotMetadata<TMetadataDetails>> _slots = new(StringComparer.OrdinalIgnoreCase);
    const int MAX_SLOTS_LIMIT = 20;

#endregion

#region Public methods

    public SaveSlotCatalog(int limit)
    {
        if (limit is < 1 or > MAX_SLOTS_LIMIT)
            Debug.LogWarning($"Limit out of range (1 - 20). Requested: {limit}, will be clamp");

        Limit = Math.Clamp(limit, 1, MAX_SLOTS_LIMIT);
    }

    public void Set(string name, SlotMetadata<TMetadataDetails> metadata) => _slots[name] = metadata;
    public bool Remove(string name) => _slots.Remove(name);
    public void Clear() => _slots.Clear();

    public string GetOldestName() => _slots.OrderBy(slot => slot.Value.UpdatedAt)
                                           .ThenBy(slot => slot.Key, StringComparer.OrdinalIgnoreCase)
                                           .Select(slot => slot.Key)
                                           .FirstOrDefault();

#endregion
}
}
