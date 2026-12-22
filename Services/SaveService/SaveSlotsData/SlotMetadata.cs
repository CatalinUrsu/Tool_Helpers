using System;
using System.Text.Json.Serialization;

namespace Helpers
{
[Serializable]
public readonly struct SlotMetadata<TMetadataDetails>
{
    public readonly DateTime UpdatedAt;
    public readonly TMetadataDetails Details;

    [JsonConstructor]
    public SlotMetadata(DateTime updatedAt, TMetadataDetails details)
    {
        UpdatedAt = updatedAt;
        Details = details;
    }
}
}
