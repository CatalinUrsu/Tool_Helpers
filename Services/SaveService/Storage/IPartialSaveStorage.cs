namespace Helpers.Services
{
/// <summary>Implement this interface to update selected parts together while preserving the rest of the slot.</summary>
public interface IPartialSaveStorage<TData, TDetails> : ISaveStorage<TData, TDetails> where TDetails : struct
{
    /// <summary>Commits registered parts together and returns the complete snapshot. Invalid selections or unreadable slots throw.</summary>
    TData WriteParts(string name, int version, SaveSlot<TData, TDetails> slot, SavePartHandle[] parts);
}
}
