using System;

namespace Helpers.Services
{
[Serializable]
public class SaveSlot<TSlotSaveData, TMetadataDetails> where TMetadataDetails : struct
{
    public TSlotSaveData Data;
    public SlotMetadata<TMetadataDetails> Metadata;
}
}
