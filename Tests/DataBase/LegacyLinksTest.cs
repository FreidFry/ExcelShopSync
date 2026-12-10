using Core.Interfaces.DataBase;
using LocalDataBaseModule.Data;
using LocalDataBaseModule.Legacy;
using LocalDataBaseModule.Persistance;
using LocalDataBaseModule.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Tests.Settings;

namespace Tests.DataBase
{
    /// <summary>Перенос связей из базы прежних версий, где у каждого магазина была своя колонка.</summary>
    public class LegacyLinksTest : IDisposable
    {
        // «Count» — имя свойства словаря: такой магазин не должен ломать чтение.
        // Имена колонок — как их писали давние версии; «розетка» и «РОЗЕТКА» — один магазин.
        private static readonly string[] Columns = ["My Shop", "Q\"S", "Count", "розетка", "РОЗЕТКА"];
        private static readonly string[] Shops = ["MY_SHOP", "Q\"S", "COUNT", "РОЗЕТКА"];

        private readonly TempAppPaths _paths = new();

        private string OwnPath => Path.Combine(_paths.AppStorageRootPath, "Products.db");
        private string[] Backups => Directory.GetFiles(_paths.AppStorageRootPath, "Products.old-*.db");

        [Fact]
        public void OwnDatabase_IsReplacedOnceWithBackup()
        {
            CreateLegacy(OwnPath);

            var database = _paths.CreateLinksDatabase();
            var store = new ProductLinkStore(database);

            var links = store.Load(Shops).OrderBy(l => l.MasterArticle).ToList();
            Assert.Equal(["00123", "M'1"], links.Select(l => l.MasterArticle));
            Assert.Equal(["007", null, null, "old"], Shops.Select(s => links[0].ShopArticles[s]));
            Assert.Equal(["S1", "Q-1", "C", "new"], Shops.Select(s => links[1].ShopArticles[s]));
            Assert.Equal(2, LegacyLinksReader.Read(Assert.Single(Backups))!.Count);

            // Следующий запуск не возвращает удалённое пользователем.
            store.Delete(links[0].Id);
            new DbCreateManager(database, new NullLogger()).InitializeDatabase();
            Assert.Single(store.Load([]));
            Assert.Single(Backups);
        }

        // Программу закрыли посреди создания новой базы: остался недописанный файл.
        [Fact]
        public void InterruptedCreation_StartsOver()
        {
            CreateLegacy(OwnPath);
            File.WriteAllText(OwnPath + ".new", "garbage");

            Assert.Equal(2, new ProductLinkStore(_paths.CreateLinksDatabase()).Load([]).Count);
            Assert.False(File.Exists(OwnPath + ".new"));
        }

        // Файл, который не читается как база, нельзя молча заменить пустым.
        [Fact]
        public void BrokenDatabase_IsNotReplaced()
        {
            File.WriteAllText(OwnPath, new string('x', 5000));

            Assert.Throws<SqliteException>(_paths.CreateLinksDatabase);
            SqliteConnection.ClearAllPools();

            Assert.Equal(new string('x', 5000), File.ReadAllText(OwnPath));
        }

        [Fact]
        public void File_IsMergedWithoutOverwriting()
        {
            var path = Path.Combine(_paths.AppStorageRootPath, "from.db");
            CreateLegacy(path);
            var before = File.ReadAllBytes(path);
            var database = _paths.CreateLinksDatabase();
            var store = new ProductLinkStore(database);
            store.Add("M'1", new Dictionary<string, string?> { ["MY_SHOP"] = "MINE" });
            var importer = new LegacyLinksImporter(database);

            Assert.Equal(new LinksImportResult(1, 5, 1), importer.ImportFile(path));
            Assert.Equal(new LinksImportResult(0, 0, 1), importer.ImportFile(path));

            var link = store.Load(Shops).Single(l => l.MasterArticle == "M'1");
            Assert.Equal(["MINE", "Q-1", "C", "new"], Shops.Select(s => link.ShopArticles[s]));
            Assert.Equal(before, File.ReadAllBytes(path));
        }

        [Fact]
        public void FileWithoutLegacyTable_IsRejected()
        {
            var database = _paths.CreateLinksDatabase();
            Assert.Null(new LegacyLinksImporter(database).ImportFile(OwnPath));
        }

        [Fact]
        public void NewDatabase_HasNoBackup()
        {
            _paths.CreateLinksDatabase();
            Assert.Empty(Backups);
        }

        private static void CreateLegacy(string path)
        {
            using var context = new LegacyLinksContext(path, Columns, SqliteOpenMode.ReadWriteCreate);
            context.Database.EnsureCreated();
            context.Rows.AddRange(
                Row("M'1", "S1", "Q-1", "C", "old", "new"),
                Row("00123", "007", null, null, "old", null)
            );
            context.SaveChanges();
        }

        private static Dictionary<string, object> Row(string master, params string?[] articles)
        {
            Dictionary<string, object> row = new() { [LegacyLinksContext.MasterArticle] = master };
            for (var i = 0; i < articles.Length; i++)
                row[LegacyLinksContext.ShopProperty(i)] = articles[i]!;
            return row;
        }

        public void Dispose() => _paths.Dispose();
    }
}
