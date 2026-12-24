using System;
using System.IO;
using System.Text;
using UnityEngine;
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

#region Public methods

    /// <summary>
    /// Checks if a save slot file exists, considering both the main file and its backup.<br/>
    /// </summary>
    /// <param name="path">The path to the save slot file.</param>
    /// <returns>True if the save slot file or its backup exists; otherwise, false.</returns>
    public static bool SlotFileExists(string path) => File.Exists(path) || File.Exists(path + ConstSaveService.EXTENSION_BACKUP);

    /// <summary>
    /// Attempts to load a save file from disk, verifying its integrity and migrating it if necessary.<br/>
    /// </summary>
    /// <param name="filePath">The path to the save file.</param>
    /// <param name="version">The version of the save file format.</param>
    /// <param name="migrate">An optional action to migrate old JSON data to the current version.</param>
    /// <param name="value">The loaded value if successful; otherwise, the default value of T.</param>
    /// <typeparam name="T">The type to deserialize from JSON, such as settings data or a save slot.</typeparam>
    /// <returns>True if the save file was successfully loaded; otherwise, false.</returns>
    public static bool TryLoadSaveFile<T>(string filePath, int version, Action<JsonObject, int> migrate, out T value)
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
            Debug.LogWarning($"SaveSystem: Failed to load data from {filePath}. {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Writes a save file to disk with the given data and version.<br/>
    /// Writes to a temporary file before moving it into place.
    /// </summary>
    /// <param name="replaceExisting">
    /// :<br/><b>True</b> to allow replacing an existing save and keep its previous version as a backup.
    /// <br/><b>False</b> when creating a new slot so a file that appears after the name check stays intact.
    /// </param>
    public static void WriteSave<T>(string filePath, T data, int version, bool replaceExisting)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));

        EnsureSaveDirectoryExists(filePath);

        // Serialize the data to JSON and compute its hash for integrity verification.
        var dataNode = JsonSerializer.SerializeToNode(data, JsonOptions)!;
        var container = new JsonObject
        {
            ["Version"] = version,
            ["Hash"] = ComputeHash(dataNode),
            ["Data"] = dataNode
        };

        // Write the JSON to a temporary file, then atomically replace the existing save file while preserving a backup.
        var tempPath = filePath + ConstSaveService.EXTENSION_TEMP;
        File.WriteAllText(tempPath, container.ToJsonString(JsonOptions), Encoding.UTF8);

        // If replacing an existing file, create a backup of the original before replacing it.
        if (replaceExisting && File.Exists(filePath))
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

#endregion

#region Private methods

    /// <summary>
    /// Creates JSON serialization options for saving and loading data.<br/>
    /// The options include indentation, field inclusion, and a custom converter for reactive properties.
    /// </summary>
    static JsonSerializerOptions CreateJsonOptions() => new()
    {
        WriteIndented = true,
        IncludeFields = true,
        IgnoreReadOnlyProperties = true,
        Converters = { new ReactivePropertyJsonConverterFactory() }
    };

    /// <summary>
    /// Ensures that the directory for the given file path exists, creating it if necessary.
    /// </summary>
    /// <param name="filePath">The file path for which to ensure the directory exists.</param>
    static void EnsureSaveDirectoryExists(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
    }

    /// <summary>
    /// Creates a static HMAC key for verifying save file integrity. The key is derived from a hardcoded salt and hashed using SHA256.
    /// </summary>
    /// <returns></returns>
    static byte[] CreateHmacKey()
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

    /// <summary>
    /// Computes the HMAC-SHA256 of compact JSON of the node: does not depend on C# type or file indentation.
    /// </summary>
    static string ComputeHash(JsonNode node)
    {
        using var hmac = new HMACSHA256(HMAC_KEY);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(node.ToJsonString()));
        return BitConverter.ToString(hash).Replace("-", string.Empty);
    }

#endregion
}
}
