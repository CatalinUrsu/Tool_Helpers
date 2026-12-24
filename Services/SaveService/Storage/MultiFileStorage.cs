using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;

namespace Helpers.Services
{
/// <summary>
/// Stores slot parts in separate files linked by a manifest.
/// Call Register for each part before creating the save service.
/// </summary>
public sealed class MultiFileStorage<TData, TDetails> : IPartialSaveStorage<TData, TDetails> where TData : class, new() where TDetails : struct
{
#region External Types

    /// <summary>Lists the exact file versions and metadata to load together as one snapshot.</summary>
    sealed class Manifest
    {
        public int SaveVersion;
        public MetadataSlot<TDetails> Metadata;
        public Dictionary<string, Guid> Parts;
    }

    /// <summary>Stores a part value with its format version and the file ID expected by the manifest.</summary>
    sealed class Payload<T>
    {
        public Guid Id;
        public int Version;
        public T Value;
    }

    /// <summary>Pairs a registered handle with the functions that read and write its data.</summary>
    sealed class Part
    {
        public SavePart Handle;
        public bool Optional;
        public Action<string, Guid, TData> Write;
        public Func<string, Guid, TData, bool> Read;
    }

#endregion

#region Fields

    const string MANIFEST = "manifest.json";
    const string BACKUP = ".bak";
    const int FORMAT = 1;

    readonly string _root;
    readonly bool _backupParts;
    readonly object _gate = new();
    readonly Dictionary<string, Part> _parts = new(StringComparer.OrdinalIgnoreCase);
    bool _configured;

#endregion

#region Public methods

    /// <summary>Enable backupParts to duplicate new parts. The previous manifest is retained either way.</summary>
    public MultiFileStorage(string directory, bool backupParts = false)
    {
        _root = Path.GetFullPath(directory);
        _backupParts = backupParts;
    }

    /// <summary>Bind a unique name and version to a model field. Keep the returned handle for partial saves.</summary>
    public SavePart Register<TPart>(string name,
                                    int version,
                                    Func<TData, TPart> getter,
                                    Action<TData, TPart> setter,
                                    bool optional = false)
    {
        lock (_gate)
        {
            if (_configured)
                throw new InvalidOperationException("Register parts before opening the catalog.");
            if (!SaveServiceTool.IsValidSlotName(name))
                throw new ArgumentException("Invalid part name.", nameof(name));
            if (getter == null || setter == null)
                throw new ArgumentNullException(getter == null ? nameof(getter) : nameof(setter));

            var handle = new SavePart(name);
            _parts.Add(name, new Part
            {
                Handle = handle,
                Optional = optional,
                Write = (path, id, data) => SaveServiceTool.WriteSave(path,
                                                                      new Payload<TPart> { Id = id, Version = version, Value = getter(data) }, FORMAT, false),
                Read = (path, id, data) =>
                {
                    if (!ReadPayload(path, id, out Payload<TPart> payload) || payload.Version != version)
                        return false;

                    setter(data, payload.Value);
                    return true;
                }
            });
            return handle;
        }
    }

    /// <summary>A slot remains reserved while either manifest exists.</summary>
    public bool Exists(string name)
    {
        lock (_gate)
            return HasManifest(ManifestPath(name));
    }

    /// <summary>Lists directories with a manifest and freezes part registration on the first scan.</summary>
    public IEnumerable<string> GetSlotNames()
    {
        lock (_gate)
        {
            Configure();
            var names = new List<string>();
            if (Directory.Exists(_root))
                foreach (var dir in Directory.EnumerateDirectories(_root))
                {
                    var name = Path.GetFileName(dir);
                    if (SaveServiceTool.IsValidSlotName(name) && Exists(name))
                        names.Add(name);
                }

            return names;
        }
    }

    /// <summary>Loads one complete snapshot, falling back to the previous manifest if recovery fails.</summary>
    public bool TryRead(string name, int version, out SaveSlot<TData, TDetails> slot)
    {
        lock (_gate)
        {
            Configure();
            var path = ManifestPath(name);
            slot = default;
            if (!ReadSnapshot(path, version, out var manifest, out var data) &&
                !ReadSnapshot(path + BACKUP, version, out manifest, out data))
                return false;

            slot = new SaveSlot<TData, TDetails> { Metadata = manifest.Metadata.WithName(name), Data = data };
            return true;
        }
    }

    /// <summary>Publishes all registered parts together and retains references to disabled modules.</summary>
    public void Write(string name, int version, SaveSlot<TData, TDetails> slot, bool replaceExisting)
    {
        lock (_gate)
            Commit(name, version, slot, replaceExisting, _parts.Values);
    }

    /// <summary>Updates only the selected parts. Empty, duplicate or foreign handles are rejected before writing.</summary>
    public TData WriteParts(string name, int version, SaveSlot<TData, TDetails> slot, SavePart[] parts)
    {
        lock (_gate)
        {
            if (parts == null || parts.Length == 0)
                throw new ArgumentException("Select at least one part.", nameof(parts));

            var selected = new HashSet<Part>();
            foreach (var handle in parts)
                if (handle == null || !_parts.TryGetValue(handle.Name, out var part) ||
                    part.Handle != handle || !selected.Add(part))
                    throw new ArgumentException("Duplicate or foreign save part.", nameof(parts));

            return Commit(name, version, slot, true, selected);
        }
    }

    /// <summary>Removes both manifests before collecting the part files they referenced.</summary>
    public void Delete(string name)
    {
        lock (_gate)
        {
            var path = ManifestPath(name);
            if (!HasManifest(path))
                return;

            File.Delete(path);
            File.Delete(path + BACKUP);
            Prune(PartsDirectory(path), null, null);
        }
    }

    /// <summary>Deletes slots discovered through their manifests and leaves unrelated directories alone.</summary>
    public void DeleteAll()
    {
        lock (_gate)
            foreach (var name in GetSlotNames())
                Delete(name);
    }

#endregion

#region Private methods

    /// <summary>Start from the last readable manifest so disabled modules and unselected parts survive.</summary>
    TData Commit(string name, int version, SaveSlot<TData, TDetails> slot, bool replace, IEnumerable<Part> selected)
    {
        Configure();
        if (slot?.Data == null || slot.Metadata.UpdatedAt == default)
            throw new ArgumentException("Data and timestamp are required.", nameof(slot));

        var path = ManifestPath(name);
        if (HasManifest(path) != replace)
            throw new IOException($"Slot '{name}' no longer matches the requested operation.");

        Manifest previous = null;
        var recovered = replace && !ReadSnapshot(path, version, out previous, out _);
        if (recovered && !ReadSnapshot(path + BACKUP, version, out previous, out _))
            throw new IOException($"Slot '{name}' has no readable snapshot.");

        var next = new Manifest
        {
            SaveVersion = version,
            Metadata = slot.Metadata,
            Parts = previous == null ? new() : new Dictionary<string, Guid>(previous.Parts, StringComparer.OrdinalIgnoreCase)
        };

        var directory = PartsDirectory(path);
        Directory.CreateDirectory(directory);
        foreach (var part in selected)
        {
            var id = Guid.NewGuid();
            var file = PartPath(directory, id);
            part.Write(file, id, slot.Data);
            if (_backupParts)
            {
                File.Copy(file, file + BACKUP);
                if (!ReadPayload(file + BACKUP, id, out Payload<JsonElement> _))
                    throw new IOException("Could not verify part backup.");
            }
            next.Parts[part.Handle.Name] = id;
        }

        if (!ReadParts(directory, next, out var verified))
            throw new IOException("Could not verify the new snapshot.");

        // After recovery the backup is already the last good snapshot. Keep it intact.
        SaveServiceTool.WriteSave(path, next, FORMAT, replace, recovered);
        Prune(directory, next, previous);
        return verified;
    }

    /// <summary>Accept only a complete snapshot. Never mix versions from two manifests.</summary>
    bool ReadSnapshot(string path, int version, out Manifest manifest, out TData data)
    {
        data = null;
        return SaveServiceTool.TryLoadSaveFile(path, FORMAT, null, out manifest)
               && manifest?.Parts != null && manifest.Metadata.UpdatedAt != default
               && manifest.SaveVersion == version && ReadParts(PartsDirectory(path), manifest, out data);
    }

    /// <summary>Check even disabled parts without needing their CLR types. Only absent optional keys use defaults.</summary>
    bool ReadParts(string directory, Manifest manifest, out TData data)
    {
        data = new TData();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in manifest.Parts)
        {
            if (!seen.Add(entry.Key) || entry.Value == Guid.Empty)
                return false;

            _parts.TryGetValue(entry.Key, out var part);
            var file = PartPath(directory, entry.Value);
            if (!ReadPart(part, file, entry.Value, data) && !ReadPart(part, file + BACKUP, entry.Value, data))
                return false;
        }

        foreach (var part in _parts.Values)
            if (!part.Optional && !seen.Contains(part.Handle.Name))
                return false;

        return true;
    }

    /// <summary>Unknown modules still require a valid envelope and matching file identity.</summary>
    static bool ReadPart(Part part, string file, Guid id, TData data) =>
        part == null ? ReadPayload(file, id, out Payload<JsonElement> _) : part.Read(file, id, data);

    /// <summary>Match immutable IDs to prevent accepting an unrelated but valid file.</summary>
    static bool ReadPayload<T>(string file, Guid id, out Payload<T> payload) =>
        SaveServiceTool.TryLoadSaveFile(file, FORMAT, null, out payload) && payload != null && payload.Id == id;

    /// <summary>Only collect generated files unreachable from both snapshots. Failed cleanup can retry on the next commit.</summary>
    static void Prune(string directory, Manifest current, Manifest backup)
    {
        try
        {
            if (!Directory.Exists(directory))
                return;

            foreach (var path in Directory.EnumerateFiles(directory))
            {
                var file = Path.GetFileName(path);
                if (file.EndsWith(BACKUP, StringComparison.Ordinal))
                    file = Path.GetFileNameWithoutExtension(file);

                if (Path.GetExtension(file) == ".json" && Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out var id)
                                                       && current?.Parts.ContainsValue(id) != true && backup?.Parts.ContainsValue(id) != true)
                    File.Delete(path);
            }
        }
        catch (IOException) { /* Already committed. */ }
        catch (UnauthorizedAccessException) { /* Already committed. */ }
    }

    /// <summary>Freeze registrations even when the initial directory is empty.</summary>
    void Configure()
    {
        if (_parts.Count == 0)
            throw new InvalidOperationException("Register at least one part.");
        _configured = true;
    }

    /// <summary>Reject paths outside the slot root.</summary>
    string ManifestPath(string name)
    {
        if (!SaveServiceTool.IsValidSlotName(name))
            throw new ArgumentException("Invalid slot name.", nameof(name));
        return Path.Combine(_root, name, MANIFEST);
    }

    /// <summary>A backup alone reserves the name.</summary>
    static bool HasManifest(string path) => File.Exists(path) || File.Exists(path + BACKUP);

    /// <summary>Both manifests share immutable files in the same directory.</summary>
    static string PartsDirectory(string path) => Path.Combine(Path.GetDirectoryName(path), "Parts");

    /// <summary>Only generated IDs become file names.</summary>
    static string PartPath(string directory, Guid id) => Path.Combine(directory, id.ToString("N") + ".json");

#endregion
}
}
