using System;

namespace Helpers.Services
{
/// <summary>Groups save data with its metadata so storage can read and write them together.</summary>
[Serializable]
public class SaveSlot<TSlotSaveData, TMetadataDetails> where TMetadataDetails : struct
{
    public TSlotSaveData Data;
    public SlotMetadata<TMetadataDetails> Metadata;
}
}
