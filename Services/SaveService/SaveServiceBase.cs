using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Helpers.Services
{
/// <summary>
/// Provides reliable save/load operations using JSON serialization.
///
/// Features:
/// • Atomic file replacement.
/// • Automatic backup creation.
/// • Save integrity verification (HMAC-SHA256 of the JSON written to disk, so new fields in the type do not break old saves).
/// • Save version + migrate callback for format changes.
/// • UTF-8 encoding.
/// • System.Text.Json serialization.
/// </summary>
public class SaveServiceBase<TMetadataDetails>: ISaveService<TMetadataDetails> where TMetadataDetails : struct
{
#region Fields

    public IReadOnlyCollection<SaveSlotMetadata<TMetadataDetails>> Slots => Catalog.Slots;
    public int? ActiveSlotNumber { get; protected set; }
    public bool HasFreeSlot => Catalog.HasFreeSlot;

    static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    static readonly byte[] HMAC_KEY = CreateHmacKey();
    const string EXTENSION_TEMP = ".tmp";
    const string EXTENSION_BACKUP = ".bak";
    const string SLOT_FILE_FORMAT = "save_{0}.json";

    protected readonly SaveSlotCatalog<TMetadataDetails> Catalog;

#endregion

#region Public methods

    protected SaveServiceBase(int slotLimit = 10) => Catalog = new SaveSlotCatalog<TMetadataDetails>(slotLimit);

    public virtual void Flush() { }

    /// <summary>
    /// Deletes a save file and its backup.
    /// </summary>
    public void Delete(string filePath)
    {
        if (File.Exists(filePath))
            File.Delete(filePath);

        var backupPath = filePath + EXTENSION_BACKUP;

        if (File.Exists(backupPath))
            File.Delete(backupPath);
    }

    public void DeleteDirectory(string directory = "")
    {
        var saveFilePath = !string.IsNullOrEmpty(directory) ? directory : ConstSaveService.SAVES_FOLDER_PATH;

        if (Directory.Exists(saveFilePath))
            Directory.Delete(saveFilePath, true);
    }

    public int CreateNewSlot<TData>(TData data, int version, string name = "")
    {
        if (!HasFreeSlot)
            throw new InvalidOperationException("No free save slot.");

        var number = Catalog.GetFirstFreeNumber();
        if (string.IsNullOrEmpty(name))
            name = $"Save {number}";

        ActiveSlotNumber = number;
        SaveSlot(number, version, name, data, new TMetadataDetails());
        return number;
    }

    public bool SaveSlot<TData>(int number, int version, string name, TData data, TMetadataDetails metadataDetails)
    {
        if (number < 1 )
            return false;

        var slotNumberLimit = Catalog.Limit;

        if (number > slotNumberLimit)
            return false;

        var now = DateTime.UtcNow;
        var slotMetadata = new SaveSlotMetadata<TMetadataDetails>(number, name, now, metadataDetails);
        var slot = new SaveSlot<TData,TMetadataDetails>
        {
            Data = data,
            Metadata = slotMetadata
        };

        Save(GetSaveSlotPath(number), slot, version);

        ActiveSlotNumber = number;
        Catalog.Set(slotMetadata);
        return true;
    }

    public bool LoadSlot<TData>(int number, int version, out TData data)
    {
        data = default;
        var slotPath = GetSaveSlotPath(number);

        if (!TryLoad(slotPath, version, null, out SaveSlot<TData, TMetadataDetails> slot))
            return false;

        data = slot.Data;
        ActiveSlotNumber = number;
        return true;
    }

    public bool DeleteSlot(int number)
    {
        if (!Catalog.TryGet(number, out _))
            return false;

        Delete(GetSaveSlotPath(number));
        Catalog.Remove(number);

        if (ActiveSlotNumber == number)
            ActiveSlotNumber = null;

        return true;
    }

    public int? GetOldestSlotNumber() =>
        Catalog.Count == 0 ? null : Catalog.GetOldest().Number;

    // public void RefreshSlots<TSaveData>(int version, Func<int, string, DateTime, SaveSlotMetadata<TMetadataDetails>> metadataFactory)
    // {
    //     var directory = ConstSaveService.SAVES_FOLDER_PATH;
    //
    //     if (!Directory.Exists(directory))
    //         return;
    //
    //     var slotsPaths = Directory.GetFiles(directory, "save_*.json");
    //
    //     foreach (var path in slotsPaths)
    //     {
    //         if (!IsSlotValid<TSaveData>(path, version, out var slot))
    //             continue;
    //
    //         Catalog.Set(metadataFactory(slot.Metadata.Number,
    //                                     slot.Metadata.Name,
    //                                     slot.Metadata.UpdatedAt));
    //     }
    // }

    public void RefreshSlots<TSaveData>(int version)
    {
        var directory = ConstSaveService.SAVES_FOLDER_PATH;

        if (!Directory.Exists(directory))
            return;

        var slotsPaths = Directory.GetFiles(directory, "save_*.json");

        foreach (var path in slotsPaths)
        {
            if (!IsSlotValid<TSaveData>(path, version, out var slot))
                continue;

            Catalog.Set(slot.Metadata);
        }
    }

#endregion

#region Protected methods

    protected void Save<T>(string filePath, T data, int version = 0)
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

        var tempPath = filePath + EXTENSION_TEMP;
        File.WriteAllText(tempPath, container.ToJsonString(JsonOptions), Encoding.UTF8);

        if (File.Exists(filePath)) // Atomically replaces the existing save while preserving a backup.
            File.Replace(tempPath, filePath, filePath + EXTENSION_BACKUP);
        else
            File.Move(tempPath, filePath);
    }

    /// <param name="version">Current save format version. Older files are passed to <paramref name="migrate"/> before deserialization.</param>
    /// <param name="migrate">Changes old JSON in place: (data, fileVersion).</param>
    protected T LoadOrCreate<T>(string filePath, int version = 0, Action<JsonObject, int> migrate = null) where T : class, new() =>
        TryLoad(filePath, version, migrate, out T loaded) ? loaded : new T();

    /// <summary>
    /// Attempts to load an object from disk.
    /// Returns false if the file is missing or corrupted.
    /// </summary>
    protected bool TryLoad<T>(string filePath, int version, Action<JsonObject, int> migrate, out T value)
    {
        value = default!;

        if (File.Exists(filePath) && TryLoadInternal(filePath, version, migrate, out value))
            return true;

        var backupPath = filePath + EXTENSION_BACKUP;
        return File.Exists(backupPath) && TryLoadInternal(backupPath, version, migrate, out value);
    }

#endregion

#region Private methods

    static JsonSerializerOptions CreateJsonOptions() => new()
    {
        WriteIndented = true,
        IncludeFields = true,
        IgnoreReadOnlyProperties = true,
        Converters = { new ReactivePropertyJsonConverterFactory() }
    };

    static void EnsureSaveDirectoryExists(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
    }

    static bool TryLoadInternal<T>(string filePath, int version, Action<JsonObject, int> migrate, out T value)
    {
        value = default!;

        try
        {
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

    static string GetSaveSlotPath(int number) => Path.Combine(ConstSaveService.SAVES_FOLDER_PATH, string.Format(SLOT_FILE_FORMAT, number));

    /// <summary>
    /// Computes the HMAC-SHA256 of compact JSON of the node: does not depend on C# type or file indentation.
    /// </summary>
    static string ComputeHash(JsonNode node)
    {
        using var hmac = new HMACSHA256(HMAC_KEY);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(node.ToJsonString()));
        return BitConverter.ToString(hash).Replace("-", string.Empty);
    }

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

    bool IsSlotValid<TSaveData>(string path, int version, out SaveSlot<TSaveData, TMetadataDetails> slot)
    {
        var match = Regex.Match(Path.GetFileNameWithoutExtension(path), @"^save_(\d+)$");
        slot = null;

        if (!match.Success)
            return false;

        var number = int.Parse(match.Groups[1].Value);

        if (number < 1 || number > Catalog.Limit)
            return false;

        return TryLoad(path, version, null, out slot);
    }

#endregion
}
}
