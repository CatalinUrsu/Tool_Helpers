using System;

namespace Helpers
{
[Serializable]
public class SaveSlot<TSlotSaveData, TMetadataDetails> where TMetadataDetails : struct
{
    public TSlotSaveData Data;
    public SlotMetadata<TMetadataDetails> Metadata;
}
}
