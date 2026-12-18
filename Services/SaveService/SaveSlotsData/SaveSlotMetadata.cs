using System;

namespace Helpers
{
[Serializable]
public readonly struct SaveSlotMetadata<TMetadataDetails>
{
    public int Number { get; }
    public string Name { get; }
    public DateTime UpdatedAt { get; }
    public TMetadataDetails Details { get; }

    public SaveSlotMetadata(int number, string name, DateTime updatedAt, TMetadataDetails details)
    {
        Number = number;
        Name = name;
        UpdatedAt = updatedAt;
        Details = details;
    }
}
}
