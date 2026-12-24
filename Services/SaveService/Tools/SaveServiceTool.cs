using System;
using System.IO;
using System.Text;
using UnityEngine;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;

namespace Helpers.Services
{
/// <summary>
/// Reads and writes JSON files with integrity checks.
/// Use it for standalone files such as settings or inside a storage implementation.
/// </summary>
public static class SaveServiceTool
{
#region Fields

    static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    static readonly byte[] HMAC_KEY = CreateHmacKey();

#endregion

#region Public methods

    /// <summary>Checks whether either file reserves this path, without validating its contents.</summary>
    public static bool SlotFileExists(string path) => File.Exists(path) || File.Exists(path + ConstSaveService.EXTENSION_BACKUP);

    /// <summary>Verifies one file before applying an optional migration. Returns false on read or conversion failure.</summary>
    public static bool TryLoadSaveFile<T>(string filePath, int version, Action<JsonObject, int> migrate, out T value)
    {
        value = default!;

        try
        {
            if(!File.Exists(filePath))
                return false;

            var container = JsonNode.Parse(File.ReadAllText(filePath, Encoding.UTF8))!.AsObject();
            var data = container["Data"]!.AsObject();
            var hash = container["Hash"]!.GetValue<string>();
            var fileVersion = container["Version"]?.GetValue<int>() ?? 0;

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

    /// <summary>Publishes via a temporary file. Use keepExistingBackup after recovery to protect the last good copy.</summary>
    public static void WriteSave<T>(string filePath, T data, int version, bool replaceExisting, bool keepExistingBackup = false)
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

        if (replaceExisting && File.Exists(filePath))
            File.Replace(tempPath, filePath, keepExistingBackup ? null : filePath + ConstSaveService.EXTENSION_BACKUP);
        else
            File.Move(tempPath, filePath);
    }

    /// <summary>Rejects unsafe paths, reserved device names and names too long for a backup file.</summary>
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

    /// <summary>Builds the primary JSON path for an already validated slot name.</summary>
    public static string GetSaveSlotPath(string slotsDirectory, string name) => Path.Combine(slotsDirectory, name + ConstSaveService.EXTENSION_JSON);

#endregion

#region Private methods

    /// <summary>Keeps public fields and R3 values consistent across reads and writes.</summary>
    static JsonSerializerOptions CreateJsonOptions() => new()
    {
        WriteIndented = true,
        IncludeFields = true,
        IgnoreReadOnlyProperties = true
    };

    /// <summary>Allows the first save to create its parent directory when needed.</summary>
    static void EnsureSaveDirectoryExists(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
    }

    /// <summary>Derives the same integrity key across sessions so existing saves remain readable.</summary>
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

    /// <summary>Computes the HMAC over compact JSON so formatting does not affect verification.</summary>
    static string ComputeHash(JsonNode node)
    {
        using var hmac = new HMACSHA256(HMAC_KEY);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(node.ToJsonString()));
        return BitConverter.ToString(hash).Replace("-", string.Empty);
    }

#endregion
}
}
