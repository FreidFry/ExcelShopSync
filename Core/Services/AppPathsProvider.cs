using Core.Interfaces.Common;

namespace Core.Services
{
    /// <summary>
    /// Пути приложения. Данные пользователя (шаблоны, настройки) лежат в профиле, чтобы переживать
    /// обновление и переустановку.
    /// </summary>
    public class AppPathsProvider : IAppPathsProvider
    {
        private static string UserProfilePath => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        public string AppStorageRootPath => Path.Combine(UserProfilePath, "F4Labs", "ExcelShopSyncronizer");
        public string ShopDirectoryPath => Path.Combine(AppStorageRootPath, "Shops");

        public string SettingsFilePath => Path.Combine(AppStorageRootPath, "settings.json");
    }
}
