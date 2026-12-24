using System;
using System.Text.Json;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Helpers.Services
{
/// <summary>
/// Derive from this type to preserve unknown JSON fields. Update the loaded instance to keep those fields when saving.<br/>
/// Useful for DLC data support
/// </summary>
[Serializable]
public abstract class ExtensibleSaveData
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement> ExtraData { get; set; }
}
}
