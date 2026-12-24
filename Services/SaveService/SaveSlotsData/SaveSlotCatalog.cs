using R3;
using System;
using System.Linq;
using UnityEngine;
using System.Collections.Generic;

namespace Helpers.Services
{
public class SaveSlotCatalog<TMetadataDetails> : ISaveSlotCatalog<TMetadataDetails>, IDisposable where TMetadataDetails : struct
{
#region Fields

    public int Limit { get; }
    public int Count => _slots.Count;
    public bool HasFreeSlot => Count < Limit;
    public ReadOnlyReactiveProperty<IReadOnlyList<SlotMetadata<TMetadataDetails>>> Slots => _slotsSnapshot;

    readonly List<SlotMetadata<TMetadataDetails>> _slots = new();
    readonly ReactiveProperty<IReadOnlyList<SlotMetadata<TMetadataDetails>>> _slotsSnapshot =
        new(Array.Empty<SlotMetadata<TMetadataDetails>>());
    const int MAX_SLOTS_LIMIT = 20;

#endregion

#region Public methods

    public SaveSlotCatalog(int limit)
    {
        if (limit is < 1 or > MAX_SLOTS_LIMIT)
            Debug.LogWarning($"Limit out of range (1 - 20). Requested: {limit}, will be clamp");

        Limit = Math.Clamp(limit, 1, MAX_SLOTS_LIMIT);
    }

    public void Set(string name, SlotMetadata<TMetadataDetails> metadata)
    {
        if (name == null)
            throw new ArgumentNullException(nameof(name));

        var index = FindIndex(name);

        if (index < 0)
            _slots.Add(metadata.WithName(name));
        else
            _slots[index] = metadata.WithName(_slots[index].Name);

        PublishSlots();
    }

    public bool Remove(string name)
    {
        if (name == null)
            throw new ArgumentNullException(nameof(name));

        var index = FindIndex(name);
        if (index < 0)
            return false;

        _slots.RemoveAt(index);
        PublishSlots();
        return true;
    }

    public void Clear()
    {
        _slots.Clear();
        PublishSlots();
    }

    public void Dispose() => _slotsSnapshot.Dispose();

#endregion

#region Private methods

    internal void ReplaceAll(IEnumerable<SlotMetadata<TMetadataDetails>> slots)
    {
        _slots.Clear();
        _slots.AddRange(slots);
        PublishSlots();
    }

    void PublishSlots()
    {
        var sorted = _slots.OrderByDescending(slot => slot.UpdatedAt)
                           .ThenBy(slot => slot.Name, StringComparer.OrdinalIgnoreCase)
                           .ToArray();
        _slotsSnapshot.Value = Array.AsReadOnly(sorted);
    }

    int FindIndex(string name) =>
        _slots.FindIndex(slot => string.Equals(slot.Name, name, StringComparison.OrdinalIgnoreCase));

#endregion
}
}
