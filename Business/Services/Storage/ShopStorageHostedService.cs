using Core.Entity;
using Core.Helpers;
using Core.Interfaces.Common;
using Core.Interfaces.Storage;
using Core.Interfaces.Shop;
using Microsoft.Extensions.Hosting;

namespace Business.Services.Storage
{
    public class ShopStorageHostedService(
        ILocalizationService localizationService,
        IDialogService dialogService,
        IColumnMappingStorage columnMappingStorage,
        IAppPathsProvider appPathsProvider,
        IShopProvider shopProvider,
        IShopStorage shopStorage,
        ILogger logger) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            var result = new List<ShopTemplate>();

            Directory.CreateDirectory(appPathsProvider.ShopDirectoryPath);
            MigrateLegacyShopTemplates();

            var shopJsons = Directory.GetFiles(appPathsProvider.ShopDirectoryPath, "*.json").ToList();

            foreach (var shopJson in shopJsons)
            {
                var shop = TryLoad(shopJson);
                if (shop == null)
                    continue;
                // Имя из JSON используется как путь к файлу; недопустимое заменяем именем файла.
                if (!ShopNameValidator.IsValid(shop.Name))
                    shop.Name = Path.GetFileNameWithoutExtension(shopJson);
                if (shopStorage.GetShopNames().Contains(shop.Name))
                    continue;
                result.Add(shop);
                shopStorage.AddShop(shop);
                columnMappingStorage.AddColumn(shop);
            }

            if (result.Count < 1)
            {
                var title = localizationService.GetErrorString("NoFetchShops");
                var msg = localizationService.GetErrorString("NoFetchShopsText");
                _ = dialogService.ShowDefaultDialogAsync(title, msg);
            }

            return Task.CompletedTask;
        }

        private ShopTemplate? TryLoad(string path)
        {
            try
            {
                return shopProvider.Load(path);
            }
            catch (Exception ex)
            {
                // Один повреждённый шаблон не должен ронять запуск приложения.
                logger.LogError($"Cannot load shop template {Path.GetFileName(path)}: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Старые версии сохраняли шаблоны в корень папки приложения, а читали из Shops.
        /// Переносим такие файлы в Shops, не трогая settings.json, session.json и уже существующие шаблоны.
        /// </summary>
        private void MigrateLegacyShopTemplates()
        {
            var rootPath = appPathsProvider.AppStorageRootPath;
            if (!Directory.Exists(rootPath))
                return;

            var settingsFileName = Path.GetFileName(appPathsProvider.SettingsFilePath);

            foreach (var legacyPath in Directory.GetFiles(rootPath, "*.json"))
            {
                var fileName = Path.GetFileName(legacyPath);
                // session.json — выбор задач и файлов главного окна (SessionStateStore), а не шаблон:
                // иначе он превращается в «магазин» SESSION.
                if (string.Equals(fileName, settingsFileName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fileName, "session.json", StringComparison.OrdinalIgnoreCase))
                    continue;

                var target = Path.Combine(appPathsProvider.ShopDirectoryPath, fileName);
                if (File.Exists(target))
                {
                    logger.LogWarning($"Legacy shop template {fileName} not migrated: already exists in Shops.");
                    continue;
                }

                if (TryLoad(legacyPath) == null)
                    continue;

                try
                {
                    File.Move(legacyPath, target);
                    logger.LogInfo($"Migrated legacy shop template {fileName} to Shops.");
                }
                catch (Exception ex)
                {
                    logger.LogError($"Cannot migrate legacy shop template {fileName}: {ex.Message}");
                }
            }
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
