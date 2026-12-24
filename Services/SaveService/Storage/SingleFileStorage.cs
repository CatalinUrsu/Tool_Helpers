using System;
using System.IO;
using System.Collections.Generic;

namespace Helpers.Services
{
/// <summary>Stores each slot in one JSON file. Reads the backup if the main file is missing or invalid.</summary>
public sealed class SingleFileStorage<TData, TDetails> : ISaveStorage<TData, TDetails> where TDetails : struct
{
    readonly string _directory;

    /// <summary>Use a dedicated directory because each valid JSON file name is treated as a slot.</summary>
    public SingleFileStorage(string directory) => _directory = Path.GetFullPath(directory);

#region Public methods

    /// <summary>A backup alone reserves the name, even if the primary file is missing.</summary>
    public bool Exists(string name) => SaveServiceTool.SlotFileExists(SlotPath(name));

    /// <summary>Lists each candidate once, including slots represented only by a backup.</summary>
    public IEnumerable<string> GetSlotNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(_directory))
            return names;

        foreach (var path in Directory.EnumerateFiles(_directory))
        {
            var file = Path.GetFileName(path);
            if (file.EndsWith(".json.bak", StringComparison.OrdinalIgnoreCase))
                file = Path.GetFileNameWithoutExtension(file);

            if (file.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                if (SaveServiceTool.IsValidSlotName(name))
                    names.Add(name);
            }
        }

        return names;
    }

    /// <summary>Falls back to the backup when the main file fails integrity or structure checks.</summary>
    public bool TryRead(string name, int version, out SaveSlot<TData, TDetails> slot)
    {
        var path = SlotPath(name);
        return TryReadFile(path, version, out slot)
               || TryReadFile(path + ".bak", version, out slot);
    }

    /// <summary>Rotates a readable primary into the backup. After recovery the good backup stays intact.</summary>
    public void Write(string name, int version, SaveSlot<TData, TDetails> slot, bool replaceExisting)
    {
        var path = SlotPath(name);
        if (!replaceExisting && SaveServiceTool.SlotFileExists(path))
            throw new IOException($"Slot '{name}' already exists.");

        // After fallback the primary is corrupt. Never rotate it over the last good copy.
        var recovered = replaceExisting && !TryReadFile(path, version, out _);
        if (recovered && !TryReadFile(path + ".bak", version, out _))
            throw new IOException($"Slot '{name}' has no readable snapshot.");

        SaveServiceTool.WriteSave(path, slot, version, replaceExisting, recovered);
    }

    /// <summary>Removes both files so the backup cannot restore a deleted slot.</summary>
    public void Delete(string name)
    {
        var path = SlotPath(name);
        File.Delete(path);
        File.Delete(path + ".bak");
    }

    /// <summary>Removes all slot candidates in this directory, including unreadable saves.</summary>
    public void DeleteAll()
    {
        foreach (var name in GetSlotNames())
            Delete(name);
    }

#endregion

#region Private methods

    /// <summary>Keep slot files inside the configured directory.</summary>
    string SlotPath(string name)
    {
        if (!SaveServiceTool.IsValidSlotName(name))
            throw new ArgumentException("Invalid slot name.", nameof(name));

        return SaveServiceTool.GetSaveSlotPath(_directory, name);
    }

    /// <summary>Check the slot structure as well as file integrity before accepting a snapshot.</summary>
    static bool TryReadFile(string path, int version, out SaveSlot<TData, TDetails> slot) =>
        SaveServiceTool.TryLoadSaveFile(path, version, null, out slot)
        && slot is { Data: not null }
        && slot.Metadata.UpdatedAt != default;

#endregion
}
}
