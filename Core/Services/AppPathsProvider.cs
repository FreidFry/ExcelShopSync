using Core.Interfaces.Common;

namespace Core.Services
{
    /// <summary>
    /// Пути приложения. Данные пользователя (шаблоны, настройки) лежат в профиле, чтобы переживать
    /// обновление и переустановку; <c>UserData</c> — рядом с exe.
    /// </summary>
    public class AppPathsProvider : IAppPathsProvider
    {
        private static string UserProfilePath => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        public string UserDataDirectoryPath => Path.Combine(AppContext.BaseDirectory, "UserData");
        public string AppStorageRootPath => Path.Combine(UserProfilePath, "F4Labs", "ExcelShopSyncronizer");
        public string ShopDirectoryPath => Path.Combine(AppStorageRootPath, "Shops");

        public string SettingsFilePath => Path.Combine(AppStorageRootPath, "settings.json");

        public void EnsureRootDirectories()
        {
            Directory.CreateDirectory(AppStorageRootPath);
            Directory.CreateDirectory(UserDataDirectoryPath);
            Directory.CreateDirectory(ShopDirectoryPath);
        }
    }
}
