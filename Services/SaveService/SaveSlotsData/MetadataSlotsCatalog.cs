using System;
using UnityEngine;
using ObservableCollections;
using System.Collections.Generic;

namespace Helpers.Services
{
/// <summary>Tracks readable slots and publishes their metadata</summary>
public class MetadataSlotsCatalog<TMetadataDetails> : IMetadataSlotsCatalog<TMetadataDetails> where TMetadataDetails : struct
{
#region Fields

    public int Limit { get; }
    public int Count => _slots.Count;
    public bool HasFreeSlot => Count < Limit;
    public IReadOnlyObservableList<MetadataSlot<TMetadataDetails>> Slots => _slots;

    readonly ObservableList<MetadataSlot<TMetadataDetails>> _slots;
    const int MAX_SLOTS_LIMIT = 20;

#endregion

#region Public methods

    /// <summary>Limits new slots to the requested capacity, clamped to 1 through 20.</summary>
    public MetadataSlotsCatalog(int limit)
    {
        if (limit is < 1 or > MAX_SLOTS_LIMIT)
            Debug.LogWarning($"Limit out of range (1 - 20). Requested: {limit}, will be clamp");

        Limit = Math.Clamp(limit, 1, MAX_SLOTS_LIMIT);
        _slots = new(Limit);
    }

    /// <summary>Publishes new metadata while preserving the original spelling of an existing name.</summary>
    public void Set(string name, MetadataSlot<TMetadataDetails> metadata)
    {
        if (name == null)
            throw new ArgumentNullException(nameof(name));

        var index = FindIndex(name);

        if (index < 0)
            _slots.Add(metadata.WithName(name));
        else
            _slots[index] = metadata.WithName(_slots[index].Name);
    }

    /// <summary>Drops a catalog entry without touching files. Returns false if the name was absent.</summary>
    public bool Remove(string name)
    {
        if (name == null)
            throw new ArgumentNullException(nameof(name));

        var index = FindIndex(name);
        if (index < 0)
            return false;

        _slots.RemoveAt(index);
        return true;
    }

    /// <summary>Publishes an empty catalog without deleting files.</summary>
    public void Clear() => _slots.Clear();

#endregion

#region Private methods

    /// <summary>Applies a rescan, publishing only actual changes.</summary>
    internal void ReplaceAll(IReadOnlyList<MetadataSlot<TMetadataDetails>> slots)
    {
        //
        for (var i = _slots.Count - 1; i >= 0; i--)
            if (!Contains(slots, _slots[i].Name))
                _slots.RemoveAt(i);

        foreach (var slot in slots)
        {
            var index = FindIndex(slot.Name);
            if (index < 0 || !IsSame(_slots[index], slot))
                Set(slot.Name, slot);
        }
    }

    /// <summary>Matches slot names without regard to case. A missing slot returns -1.</summary>
    int FindIndex(string name)
    {
        for (var i = 0; i < _slots.Count; i++)
            if (SlotNameMatch(_slots[i].Name, name))
                return i;

        return -1;
    }

    static bool Contains(IReadOnlyList<MetadataSlot<TMetadataDetails>> slots, string name)
    {
        foreach (var slot in slots)
            if (SlotNameMatch(slot.Name, name))
                return true;

        return false;
    }

    static bool SlotNameMatch(string slotName, string name) => string.Equals(slotName, name, StringComparison.OrdinalIgnoreCase);

    static bool IsSame(MetadataSlot<TMetadataDetails> a, MetadataSlot<TMetadataDetails> b) =>
        a.UpdatedAt == b.UpdatedAt && EqualityComparer<TMetadataDetails>.Default.Equals(a.Details, b.Details);

#endregion
}
}
