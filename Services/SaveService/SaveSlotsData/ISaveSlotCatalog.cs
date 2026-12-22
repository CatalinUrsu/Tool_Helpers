using R3;
using System.Collections.Generic;

namespace Helpers.Services
{
public interface ISaveSlotCatalog<TMetadataDetails> where TMetadataDetails : struct
{
    int Limit { get; }
    int Count { get; }
    bool HasFreeSlot { get; }

    /// <summary>
    /// Complete snapshots ordered by most recently saved, then by name.
    /// </summary>
    ReadOnlyReactiveProperty<IReadOnlyList<SlotMetadata<TMetadataDetails>>> Slots { get; }
}
}
