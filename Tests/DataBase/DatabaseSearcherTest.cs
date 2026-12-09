using LocalDataBaseModule.Services;
using Microsoft.Data.Sqlite;

namespace Tests.DataBase
{
    public class DatabaseSearcherTest : IDisposable
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        private readonly DatabaseSearcher _searcher;

        public DatabaseSearcherTest()
        {
            _connection.Open();
            Execute(
                """
                CREATE TABLE "ProductShopMapping" (
                    "Id" INTEGER PRIMARY KEY AUTOINCREMENT,
                    MasterArticle VARCHAR(100) UNIQUE NOT NULL,
                    "My Shop" VARCHAR(100),
                    "Quote""Shop" VARCHAR(100)
                );
                INSERT INTO "ProductShopMapping" (MasterArticle, "My Shop", "Quote""Shop")
                VALUES ('MASTER-1', 'O''Neil', 'Q-1');
                """
            );
            _searcher = new DatabaseSearcher(new InMemorySqliteContext(_connection));
        }

        [Fact]
        public void SearchProduct_ArticleWithApostrophe_ReturnsMasterArticle() =>
            Assert.Equal("MASTER-1", _searcher.SearchProduct("My Shop", "O'Neil"));

        [Fact]
        public void SearchProduct_ShopNameWithQuote_ReturnsMasterArticle() =>
            Assert.Equal("MASTER-1", _searcher.SearchProduct("Quote\"Shop", "Q-1"));

        [Fact]
        public void SearchProduct_UnknownArticle_ReturnsInput() =>
            Assert.Equal("NOPE", _searcher.SearchProduct("My Shop", "NOPE"));

        [Theory]
        [InlineData("")]
        [InlineData("Missing Shop")]
        public void SearchProduct_NoShopColumn_ReturnsInput(string shopName) =>
            Assert.Equal("O'Neil", _searcher.SearchProduct(shopName, "O'Neil"));

        [Fact]
        public void SearchProduct_InjectionAttempt_DoesNotModifyTable()
        {
            _searcher.SearchProduct("My Shop", "x'; DROP TABLE ProductShopMapping; --");
            Assert.Equal("MASTER-1", _searcher.SearchProduct("My Shop", "O'Neil"));
        }

        private void Execute(string sql)
        {
            using var command = _connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        public void Dispose() => _connection.Dispose();
    }
}
