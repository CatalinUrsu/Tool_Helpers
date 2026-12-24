namespace Helpers.Services
{
/// <summary>
/// Identifies a part registered in a multi-file save.
/// Pass it to SaveParts on the service that uses the same storage instance.
/// </summary>
public sealed class SavePartHandle
{
    internal string Name { get; }

    /// <summary>Creates a handle tied to one registration, even when other stores use the same name.</summary>
    internal SavePartHandle(string name) => Name = name;
}
}
