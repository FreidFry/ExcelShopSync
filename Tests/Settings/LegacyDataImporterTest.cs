using Business.Services.Storage;
using Core.Enums;
using Core.Services;
using LocalDataBaseModule.Data;
using LocalDataBaseModule.Legacy;
using LocalDataBaseModule.Persistance;
using LocalDataBaseModule.Services;
using Microsoft.Data.Sqlite;
using Ui.AppConfigs;

namespace Tests.Settings
{
    /// <summary>Обновление с 2.5.8.2: раньше шаблоны, связи и настройки после него пропадали.</summary>
    public class LegacyDataImporterTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();
        private readonly TempAppPaths _old = new();
        private readonly NullLogger _logger = new();

        private string AppDirectory => Path.Combine(_old.AppStorageRootPath, "app");
        private string DatabaseDirectory => Path.Combine(_old.AppStorageRootPath, "F4Labs");
        private string OldShop => Path.Combine(AppDirectory, "UserData", "Shops", "PROM.json");

        private void Import() => new LegacyDataImporter(_paths, _logger).Import([AppDirectory], DatabaseDirectory);

        private void CreateOldShop()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OldShop)!);
            // Прежняя версия записывала в шаблон имя своего типа.
            File.WriteAllText(
                OldShop,
                """{"$type":"ExcelShSy.Infrastructure.Persistence.Model.ShopTemplate, ExcelShSy.Infrastructure","Name":"PROM","UnmappedHeaders":["Код"],"Article":"Код"}"""
            );
        }

        private void CreateOldSettings(string? databasePath)
        {
            Directory.CreateDirectory(AppDirectory);
            var path = System.Text.Json.JsonSerializer.Serialize(databasePath);
            File.WriteAllText(
                Path.Combine(AppDirectory, "settings.json"),
                $$"""{"Language":"uk-UA","DataBasePath":{{path}},"CreateNewFileWhileSave":false,"CheckForUpdates":false,"LastUpdateCheck":"2026-01-01T00:00:00"}"""
            );
        }

        private static void CreateOldDatabase(string directory)
        {
            Directory.CreateDirectory(directory);
            using var context = new LegacyLinksContext(
                Path.Combine(directory, "Products.db"), ["PROM"], SqliteOpenMode.ReadWriteCreate
            );
            context.Database.EnsureCreated();
            context.Rows.Add(
                new Dictionary<string, object>
                {
                    [LegacyLinksContext.MasterArticle] = "M1",
                    [LegacyLinksContext.ShopProperty(0)] = "P1",
                }
            );
            context.SaveChanges();
        }

        private string? LinkedArticle()
        {
            SqliteConnection.ClearAllPools();
            var database = new LinksDatabase(new ConfigManager(_paths, _logger).Current, _logger);
            new DbCreateManager(database, _logger).InitializeDatabase();
            return new ProductLinkStore(database).Load(["PROM"]).SingleOrDefault()?.ShopArticles["PROM"];
        }

        [Fact]
        public void ShopsLinksAndSettings_AreCopied()
        {
            CreateOldShop();
            CreateOldSettings(DatabaseDirectory);
            CreateOldDatabase(DatabaseDirectory);

            Import();

            var shop = new ShopProvider().Load(Path.Combine(_paths.ShopDirectoryPath, "PROM.json"))!;
            Assert.Equal(("PROM", "Код"), (shop.Name, shop.Article));
            Assert.Equal("P1", LinkedArticle());

            var settings = new ConfigManager(_paths, _logger).Current;
            Assert.Equal(LanguaguesEnum.SupportedLanguagues.Ukrainian, settings.Language);
            Assert.False(settings.CreateNewFileWhileSave);
            Assert.False(settings.AutoCheckUpdate);
            Assert.Equal(_paths.AppStorageRootPath, settings.DataBasePath);

            Assert.True(File.Exists(OldShop));
            Assert.Single(LegacyLinksReader.Read(Path.Combine(DatabaseDirectory, "Products.db"))!);
            Assert.Empty(_logger.Errors);
        }

        // Настроек нет, если их ни разу не меняли.
        [Fact]
        public void WithoutOldSettings_ShopsAndLinksAreCopied()
        {
            CreateOldShop();
            CreateOldDatabase(DatabaseDirectory);

            Import();

            Assert.True(File.Exists(Path.Combine(_paths.ShopDirectoryPath, "PROM.json")));
            Assert.Equal("P1", LinkedArticle());
        }

        [Fact]
        public void DatabaseInChosenFolder_StaysThere()
        {
            var chosen = Path.Combine(_old.AppStorageRootPath, "chosen");
            CreateOldShop();
            CreateOldSettings(chosen);
            CreateOldDatabase(chosen);

            Import();

            Assert.Equal(chosen, new ConfigManager(_paths, _logger).Current.DataBasePath);
            Assert.Equal("P1", LinkedArticle());
            Assert.False(File.Exists(Path.Combine(_paths.AppStorageRootPath, "Products.db")));
        }

        [Fact]
        public void DeletedShop_DoesNotComeBack()
        {
            CreateOldShop();
            Import();
            var shop = Path.Combine(_paths.ShopDirectoryPath, "PROM.json");
            File.Delete(shop);

            Import();

            Assert.False(File.Exists(shop));
        }

        [Fact]
        public void ExistingShop_IsNotOverwritten()
        {
            CreateOldShop();
            Directory.CreateDirectory(_paths.ShopDirectoryPath);
            var shop = Path.Combine(_paths.ShopDirectoryPath, "PROM.json");
            File.WriteAllText(shop, "mine");

            Import();

            Assert.Equal("mine", File.ReadAllText(shop));
        }

        [Fact]
        public void NothingToImport_LeavesNoFiles()
        {
            Import();
            Assert.Empty(Directory.GetFileSystemEntries(_paths.AppStorageRootPath));
        }

        public void Dispose()
        {
            _paths.Dispose();
            _old.Dispose();
        }
    }
}
