using System.Collections.Generic;

namespace Helpers
{
public interface ISaveService<TMetadataDetails> where TMetadataDetails : struct
{
    IReadOnlyCollection<SaveSlotMetadata<TMetadataDetails>> Slots { get; }
    int? ActiveSlotNumber { get; }
    bool HasFreeSlot { get; }

    void Flush();
    void Delete(string filePath);
    void DeleteDirectory(string directory = "");

    int CreateNewSlot<TData>(TData data, int version, string name = "");
    bool SaveSlot<TData>(int number, int version, string name, TData data, TMetadataDetails metadataDetails);
    bool LoadSlot<TData>(int number, int version, out TData data);
    bool DeleteSlot(int number);
    int? GetOldestSlotNumber();

    // void RefreshSlots<TSaveData>(int version, Func<int, string, DateTime, SaveSlotMetadata<TMetadataDetails>> metadataFactory);
    void RefreshSlots<TSaveData>(int version);
}
}
