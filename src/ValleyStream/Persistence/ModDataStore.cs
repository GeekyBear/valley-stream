using StardewModdingAPI;
using StardewValley;

namespace ValleyStream.Persistence;

/// <summary>Saves and loads mod data, either for the current save or shared by all saves.</summary>
/// <remarks>
/// This uses global data files even for per-save data, since SMAPI's save data is only written when the player sleeps.
/// Otherwise viewers would lose things they paid for if the streamer quits without saving.
/// </remarks>
internal sealed class ModDataStore
{
    private readonly IDataHelper Data;
    private readonly IMonitor Monitor;
    private readonly string FolderPath;

    /// <summary>The data which couldn't be read or backed up, so it must not be overwritten.</summary>
    private readonly HashSet<string> ProtectedKeys = new();

    /// <param name="data">The SMAPI data API.</param>
    /// <param name="monitor">The log.</param>
    /// <param name="folderPath">The folder where SMAPI saves this mod's global data.</param>
    public ModDataStore(IDataHelper data, IMonitor monitor, string folderPath)
    {
        this.Data = data;
        this.Monitor = monitor;
        this.FolderPath = folderPath;
    }

    /// <summary>Load data for the current save, or create it if there's none.</summary>
    /// <param name="name">The unique name for this type of data.</param>
    public T Load<T>(string name) where T : class, new() => this.LoadShared<T>(GetSaveKey(name));

    /// <summary>Immediately save data for the current save.</summary>
    /// <param name="name">The unique name for this type of data.</param>
    /// <param name="data">The data to save.</param>
    public void Save<T>(string name, T data) where T : class => this.SaveShared(GetSaveKey(name), data);

    /// <summary>Load data shared by all saves, or create it if there's none.</summary>
    /// <param name="key">The unique name for the data.</param>
    public T LoadShared<T>(string key) where T : class, new()
    {
        try
        {
            T data = this.Data.ReadGlobalData<T>(key) ?? new T();
            this.ProtectedKeys.Remove(key);
            return data;
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"Couldn't load the '{key}' data:\n{ex}", LogLevel.Error);
            this.BackUp(key);
            return new T();
        }
    }

    /// <summary>Immediately save data shared by all saves.</summary>
    /// <param name="key">The unique name for the data.</param>
    /// <param name="data">The data to save.</param>
    public void SaveShared<T>(string key, T data) where T : class
    {
        if (this.ProtectedKeys.Contains(key))
            return;

        try
        {
            this.Data.WriteGlobalData(key, data);
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"Couldn't save the '{key}' data:\n{ex}", LogLevel.Error);
        }
    }

    /// <summary>Copy a file which couldn't be read, so its data can be recovered by hand.</summary>
    private void BackUp(string key)
    {
        try
        {
            string path = Path.Combine(this.FolderPath, $"{key}.json");
            string backupPath = Path.Combine(this.FolderPath, $"{key}.broken-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
            File.Copy(path, backupPath, overwrite: true);
            this.ProtectedKeys.Remove(key);
            this.Monitor.Log($"The unreadable file was copied to {backupPath}.", LogLevel.Warn);
        }
        catch (Exception ex)
        {
            this.ProtectedKeys.Add(key);
            this.Monitor.Log($"Couldn't copy the unreadable '{key}' file, so changes to it won't be saved:\n{ex}", LogLevel.Error);
        }
    }

    private static string GetSaveKey(string name) => $"{name}-{Game1.uniqueIDForThisGame}";
}
