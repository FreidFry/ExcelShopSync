using Core.Interfaces.Common;
using LocalDataBaseModule.Data;
using LocalDataBaseModule.Persistance;
using Ui.AppConfigs;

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

        /// <summary>Готовая к работе пустая база связей в этой папке.</summary>
        public LinksDatabase CreateLinksDatabase()
        {
            var logger = new NullLogger();
            var database = new LinksDatabase(new ConfigManager(this, logger).Current, logger);
            new DbCreateManager(database, logger).InitializeDatabase();
            return database;
        }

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
}
