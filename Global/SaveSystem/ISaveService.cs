namespace Helpers
{
public interface ISaveService
{
    /// <summary>
    /// Writes progress (save.json).
    /// </summary>
    void Flush();

    /// <summary>
    /// Deletes the specified file.
    /// </summary>
    /// <param name="filePath">The path of the file to delete.</param>
    void Delete(string filePath);

    /// <summary>
    /// Deletes the specified directory.
    /// </summary>
    /// <param name="directory">The path of the directory to delete. If empty, deletes the default directory.</param>
    void DeleteDirectory(string directory = "");
}
}
