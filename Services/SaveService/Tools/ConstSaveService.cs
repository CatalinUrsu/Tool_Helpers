using UnityEngine;

namespace Helpers.Services
{
/// <summary>Provides the default save directories and file extensions used by the storage classes.</summary>
public static class ConstSaveService
{
    public static readonly string SAVES_FOLDER_PATH = Application.persistentDataPath + "/saves";
    public static readonly string SLOTS_FOLDER_PATH = SAVES_FOLDER_PATH + "/slots";

    public static readonly string EXTENSION_TEMP = ".tmp";
    public static readonly string EXTENSION_BACKUP = ".bak";
    public static readonly string EXTENSION_JSON = ".json";
}
}
