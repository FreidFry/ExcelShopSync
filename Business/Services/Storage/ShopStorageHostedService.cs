using Core.Entity;
using Core.Enums;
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

            List<string> unreadable = [];
            List<string> duplicates = [];
            List<(string Path, ShopTemplate Shop)> loaded = [];
            foreach (var shopJson in shopJsons)
            {
                var shop = TryLoad(shopJson);
                if (shop == null)
                {
                    unreadable.Add(Path.GetFileName(shopJson));
                    continue;
                }
                // Имя из JSON используется как путь к файлу; недопустимое заменяем именем файла.
                if (!ShopNameValidator.IsValid(shop.Name))
                    shop.Name = Path.GetFileNameWithoutExtension(shopJson);
                loaded.Add((shopJson, shop));
            }

            // Сохранение и удаление работают только с «<имя>.json», поэтому такой файл главнее копии с другим именем:
            // иначе после перезапуска вернулась бы копия, а правки пропали.
            foreach (var (path, shop) in loaded.OrderByDescending(x => IsOwnFile(x.Path, x.Shop)))
            {
                if (shopStorage.GetShopNames().Contains(shop.Name))
                {
                    logger.LogWarning($"Shop template {Path.GetFileName(path)} skipped: shop {shop.Name} is already loaded.");
                    duplicates.Add(Path.GetFileName(path));
                    continue;
                }
                if (!IsOwnFile(path, shop))
                    MoveToOwnFile(path, shop);
                result.Add(shop);
                shopStorage.AddShop(shop);
            }

            // Без сообщения пользователь увидел бы только, что магазин пропал из списка.
            if (unreadable.Count + duplicates.Count > 0)
            {
                _ = dialogService.ShowDefaultDialogAsync(
                    localizationService.GetErrorString("BrokenTemplatesTitle"),
                    string.Join(
                        "\n\n",
                        new[] { Describe("BrokenTemplatesText", unreadable), Describe("DuplicateTemplatesText", duplicates) }.OfType<string>()
                    ),
                    MyIcon.Warning
                );
            }
            else if (result.Count < 1)
            {
                var title = localizationService.GetErrorString("NoFetchShops");
                var msg = localizationService.GetErrorString("NoFetchShopsText");
                _ = dialogService.ShowDefaultDialogAsync(title, msg);
            }

            return Task.CompletedTask;
        }

        private string? Describe(string key, List<string> files) =>
            files.Count == 0
                ? null
                : string.Format(
                    localizationService.GetErrorString(key),
                    string.Join(", ", files),
                    appPathsProvider.ShopDirectoryPath
                );

        private static bool IsOwnFile(string path, ShopTemplate shop) =>
            string.Equals(
                Path.GetFileNameWithoutExtension(path),
                shop.Name,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal
            );

        /// <summary>«My Shop.json» хранит магазин MY_SHOP: под прежним именем файл не удалить и не переименовать из программы.</summary>
        private void MoveToOwnFile(string path, ShopTemplate shop)
        {
            try
            {
                File.Move(path, Path.Combine(appPathsProvider.ShopDirectoryPath, $"{shop.Name}.json"));
                logger.LogInfo($"Shop template {Path.GetFileName(path)} renamed to {shop.Name}.json.");
            }
            catch (Exception ex)
            {
                // Магазином можно пользоваться и так: первое сохранение создаст правильный файл.
                logger.LogWarning($"Cannot rename shop template {Path.GetFileName(path)}: {ex.Message}");
            }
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
                // иначе он превращается в «магазин» SESSION. price-list-layouts.json — разметка прайс-листов.
                if (string.Equals(fileName, settingsFileName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fileName, "session.json", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fileName, "price-list-layouts.json", StringComparison.OrdinalIgnoreCase))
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
