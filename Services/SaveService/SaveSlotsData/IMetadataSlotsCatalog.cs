using ObservableCollections;

namespace Helpers.Services
{
/// <summary>Read the slot limit and subscribe to Slots to keep the menu in sync with saved games.</summary>
public interface IMetadataSlotsCatalog<TMetadataDetails> where TMetadataDetails : struct
{
    int Limit { get; }
    int Count { get; }
    bool HasFreeSlot { get; }

    /// <summary>
    /// Complete snapshots of saved slots
    /// </summary>
    IReadOnlyObservableList<MetadataSlot<TMetadataDetails>> Slots { get; }
}
}
