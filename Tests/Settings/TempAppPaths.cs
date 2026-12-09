using Core.Interfaces.Common;

namespace Tests.Settings
{
    /// <summary>Пути приложения во временной папке, чтобы тесты не трогали данные пользователя.</summary>
    internal sealed class TempAppPaths : IAppPathsProvider, IDisposable
    {
        public TempAppPaths()
        {
            AppStorageRootPath = Path.Combine(Path.GetTempPath(), "ess-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(AppStorageRootPath);
        }

        public string UserDataDirectoryPath => Path.Combine(AppStorageRootPath, "UserData");
        public string AppStorageRootPath { get; }
        public string SettingsFilePath => Path.Combine(AppStorageRootPath, "settings.json");
        public string ShopDirectoryPath => Path.Combine(AppStorageRootPath, "Shops");

        public void Dispose()
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try
            {
                Directory.Delete(AppStorageRootPath, recursive: true);
            }
            catch (IOException) { }
        }
    }

    internal sealed class NullLogger : ILogger
    {
        public List<string> Errors { get; } = [];

        public void Log(string message, string? pref = null) { }

        public void LogError(string message, string member = "", string file = "") =>
            Errors.Add(message);

        public void LogInfo(string message) { }

        public void LogWarning(string message, string member = "", string file = "") { }
    }
}
