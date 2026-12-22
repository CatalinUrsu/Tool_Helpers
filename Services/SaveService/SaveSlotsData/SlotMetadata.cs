using System;
using System.Text.Json.Serialization;

namespace Helpers.Services
{
[Serializable]
public readonly struct SlotMetadata<TMetadataDetails>
{
    [JsonIgnore]
    public readonly string Name;

    public readonly DateTime UpdatedAt;
    public readonly TMetadataDetails Details;

    [JsonConstructor]
    public SlotMetadata(DateTime updatedAt, TMetadataDetails details) : this(null, updatedAt, details) { }

    public SlotMetadata(string name, DateTime updatedAt, TMetadataDetails details)
    {
        Name = name;
        UpdatedAt = updatedAt;
        Details = details;
    }

    /// <summary>
    /// Returns a copy with the slot's file name, which is not stored in JSON.
    /// </summary>
    public SlotMetadata<TMetadataDetails> WithName(string name) => new(name, UpdatedAt, Details);
}
}
