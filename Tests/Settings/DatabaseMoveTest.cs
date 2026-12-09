using LocalDataBaseModule.Persistance;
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
            using var context = new SqliteDbContext(manager.Current, _logger);
            context.ExecuteNonQuery("CREATE TABLE Marker (Value TEXT); INSERT INTO Marker VALUES ('kept');");

            var newDir = Path.Combine(_paths.AppStorageRootPath, "moved");
            var draft = manager.Load();
            draft.DataBasePath = newDir;
            manager.SaveSettings(draft);

            Assert.True(File.Exists(Path.Combine(newDir, "Products.db")));
            Assert.False(File.Exists(Path.Combine(_paths.AppStorageRootPath, "Products.db")));
            Assert.Equal("kept", context.ExecuteScalar("SELECT Value FROM Marker"));
        }

        [Fact]
        public void ChangingDataBasePath_ExistingDatabase_IsNotOverwritten()
        {
            var otherDir = Path.Combine(_paths.AppStorageRootPath, "other");
            var manager = new ConfigManager(_paths, _logger);

            // База в другой папке со своими данными.
            var otherDraft = manager.Load();
            otherDraft.DataBasePath = otherDir;
            using (var other = new SqliteDbContext(otherDraft, _logger))
                other.ExecuteNonQuery("CREATE TABLE Marker (Value TEXT); INSERT INTO Marker VALUES ('other');");

            using var context = new SqliteDbContext(manager.Current, _logger);
            context.ExecuteNonQuery("CREATE TABLE Marker (Value TEXT); INSERT INTO Marker VALUES ('current');");

            var draft = manager.Load();
            draft.DataBasePath = otherDir;
            manager.SaveSettings(draft);

            // Переключились на существующую базу, не затерев её; прежняя осталась на месте.
            Assert.Equal("other", context.ExecuteScalar("SELECT Value FROM Marker"));
            Assert.True(File.Exists(Path.Combine(_paths.AppStorageRootPath, "Products.db")));
        }

        public void Dispose() => _paths.Dispose();
    }
}
