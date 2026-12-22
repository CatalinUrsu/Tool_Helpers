using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;

namespace Helpers.Services
{
public static class SaveServiceTool
{
#region Fields

    static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    static readonly byte[] HMAC_KEY = CreateHmacKey();

#endregion

    public static JsonSerializerOptions CreateJsonOptions() => new()
    {
        WriteIndented = true,
        IncludeFields = true,
        IgnoreReadOnlyProperties = true,
        Converters = { new ReactivePropertyJsonConverterFactory() }
    };

    public static void EnsureSaveDirectoryExists(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
    }

    public static bool SlotFileExists(string path) => File.Exists(path) || File.Exists(path + ConstSaveService.EXTENSION_BACKUP);

    public static bool TryLoadSaveSlot<T>(string filePath, int version, Action<JsonObject, int> migrate, out T value)
    {
        value = default!;

        try
        {
            if(!File.Exists(filePath))
                return false;

            // Load the save file and parse it as JSON.
            var container = JsonNode.Parse(File.ReadAllText(filePath, Encoding.UTF8))!.AsObject();
            var data = container["Data"]!.AsObject();
            var hash = container["Hash"]!.GetValue<string>();
            var fileVersion = container["Version"]?.GetValue<int>() ?? 0;

            // Verify that the save has not been corrupted or modified.
            if (!string.Equals(hash, ComputeHash(data), StringComparison.Ordinal))
                return false;

            if (fileVersion < version)
                migrate?.Invoke(data, fileVersion);

            value = data.Deserialize<T>(JsonOptions)!;
            return true;
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogWarning($"SaveSystem: Failed to load data from {filePath}. {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    public static void WriteSave<T>(string filePath, T data, int version, bool replaceExisting)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));

        EnsureSaveDirectoryExists(filePath);

        var dataNode = JsonSerializer.SerializeToNode(data, JsonOptions)!;
        var container = new JsonObject
        {
            ["Version"] = version,
            ["Hash"] = ComputeHash(dataNode),
            ["Data"] = dataNode
        };

        var tempPath = filePath + ConstSaveService.EXTENSION_TEMP;
        File.WriteAllText(tempPath, container.ToJsonString(JsonOptions), Encoding.UTF8);

        if (replaceExisting && File.Exists(filePath)) // Atomically replaces the existing save while preserving a backup.
            File.Replace(tempPath, filePath, filePath + ConstSaveService.EXTENSION_BACKUP);
        else
            File.Move(tempPath, filePath);
    }

    /// <summary>
    /// Validates a slot name for use as a file name.<br/>
    /// Returns false if the name is null, empty, whitespace, contains invalid characters, or exceeds the maximum length.
    /// </summary>
    public static bool IsValidSlotName(string name)
    {
        const int maxFileNameLength = 255;
        if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.EndsWith(".", StringComparison.Ordinal) ||
            name.Length + ConstSaveService.EXTENSION_JSON.Length + ConstSaveService.EXTENSION_BACKUP.Length > maxFileNameLength ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return false;

        // Windows reserves device names even when they have an extension.
        var deviceName = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (deviceName is "CON" or "PRN" or "AUX" or "NUL")
            return false;

        return deviceName.Length != 4 ||
               (!deviceName.StartsWith("COM", StringComparison.Ordinal) && !deviceName.StartsWith("LPT", StringComparison.Ordinal)) ||
               "123456789¹²³".IndexOf(deviceName[3]) < 0;
    }

    public static string GetSaveSlotPath(string slotsDirectory, string name) => Path.Combine(slotsDirectory, name + ConstSaveService.EXTENSION_JSON);

    /// <summary>
    /// Computes the HMAC-SHA256 of compact JSON of the node: does not depend on C# type or file indentation.
    /// </summary>
    static string ComputeHash(JsonNode node)
    {
        using var hmac = new HMACSHA256(HMAC_KEY);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(node.ToJsonString()));
        return BitConverter.ToString(hash).Replace("-", string.Empty);
    }

    public static byte[] CreateHmacKey()
    {
        var salt = new byte[]
        {
            0x46, 0x6F, 0x72, 0x67, 0x65, 0x68, 0x6F, 0x6C, 0x64,
            0x53, 0x61, 0x76, 0x65, 0x53, 0x79, 0x73, 0x74, 0x65, 0x6D,
            0x4C, 0x69, 0x67, 0x68, 0x74, 0x57, 0x65, 0x69, 0x67, 0x68, 0x74
        };

        using var sha256 = SHA256.Create();
        return sha256.ComputeHash(salt);
    }
}
}
