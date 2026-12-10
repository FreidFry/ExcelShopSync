using LocalDataBaseModule.Data;
using LocalDataBaseModule.Persistance;
using LocalDataBaseModule.Services;
using Ui.AppConfigs;

namespace Tests.Settings
{
    public class DatabaseMoveTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();
        private readonly NullLogger _logger = new();

        [Fact]
        public void ChangingDataBasePath_MovesDatabaseAndKeepsData()
        {
            var manager = new ConfigManager(_paths, _logger);
            using var database = new LinksDatabase(manager.Current, _logger);
            Fill(database, "kept");

            var newDir = Path.Combine(_paths.AppStorageRootPath, "moved");
            var draft = manager.Load();
            draft.DataBasePath = newDir;
            manager.SaveSettings(draft);

            Assert.True(File.Exists(Path.Combine(newDir, "Products.db")));
            Assert.False(File.Exists(Path.Combine(_paths.AppStorageRootPath, "Products.db")));
            Assert.Equal("kept", Master(database));
        }

        // Базу переносят одним файлом: данные не должны оставаться в соседних -wal и -shm.
        [Fact]
        public void Database_IsSingleFile()
        {
            using var database = new LinksDatabase(new ConfigManager(_paths, _logger).Current, _logger);
            Fill(database, "M");

            Assert.Equal(["Products.db"], Directory.GetFiles(_paths.AppStorageRootPath).Select(Path.GetFileName));
        }

        [Fact]
        public void ChangingDataBasePath_ExistingDatabase_IsNotOverwritten()
        {
            var otherDir = Path.Combine(_paths.AppStorageRootPath, "other");
            var manager = new ConfigManager(_paths, _logger);

            // База в другой папке со своими данными.
            var otherDraft = manager.Load();
            otherDraft.DataBasePath = otherDir;
            using (var other = new LinksDatabase(otherDraft, _logger))
                Fill(other, "other");

            using var database = new LinksDatabase(manager.Current, _logger);
            Fill(database, "current");
            var searcher = new DatabaseSearcher(database);
            Assert.Equal("current", searcher.SearchProduct("SHOP", "S"));

            var draft = manager.Load();
            draft.DataBasePath = otherDir;
            manager.SaveSettings(draft);

            // Переключились на существующую базу, не затерев её; прежняя осталась на месте.
            Assert.Equal("other", Master(database));
            Assert.Equal("other", searcher.SearchProduct("SHOP", "S"));
            Assert.True(File.Exists(Path.Combine(_paths.AppStorageRootPath, "Products.db")));
        }

        private void Fill(LinksDatabase database, string master)
        {
            new DbCreateManager(database, _logger).InitializeDatabase();
            new ProductLinkStore(database).Add(master, new Dictionary<string, string?> { ["SHOP"] = "S" });
        }

        private static string Master(LinksDatabase database) =>
            Assert.Single(new ProductLinkStore(database).Load([])).MasterArticle;

        public void Dispose() => _paths.Dispose();
    }
}
