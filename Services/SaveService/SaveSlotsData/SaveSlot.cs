using System;

namespace Helpers
{
[Serializable]
public class SaveSlot<TData, TMetadataDetails> where TMetadataDetails : struct
{
    public TData Data;
    public SaveSlotMetadata<TMetadataDetails> Metadata;
}
}
