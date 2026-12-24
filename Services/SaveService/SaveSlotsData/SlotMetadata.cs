using System;
using System.Text.Json.Serialization;

namespace Helpers.Services
{
/// <summary>
/// Describes a slot for the catalog.
/// Use Name to select the slot and Details to display game-specific information.
/// </summary>
[Serializable]
public readonly struct SlotMetadata<TMetadataDetails>
{
    [JsonIgnore]
    public readonly string Name;

    public readonly DateTime UpdatedAt;
    public readonly TMetadataDetails Details;

    /// <summary>Restores persisted metadata before the file name is known.</summary>
    [JsonConstructor]
    public SlotMetadata(DateTime updatedAt, TMetadataDetails details) : this(null, updatedAt, details) { }

    /// <summary>Associates display details and a save time with the slot name used by the catalog.</summary>
    public SlotMetadata(string name, DateTime updatedAt, TMetadataDetails details)
    {
        Name = name;
        UpdatedAt = updatedAt;
        Details = details;
    }

    /// <summary> Returns a copy with the slot's file name, which is not stored in JSON. </summary>
    public SlotMetadata<TMetadataDetails> WithName(string name) => new(name, UpdatedAt, Details);
}
}
