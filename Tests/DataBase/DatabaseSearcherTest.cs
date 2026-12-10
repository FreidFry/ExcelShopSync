using LocalDataBaseModule.Services;
using Tests.Settings;

namespace Tests.DataBase
{
    public class DatabaseSearcherTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();
        private readonly ProductLinkStore _store;
        private readonly DatabaseSearcher _searcher;

        public DatabaseSearcherTest()
        {
            var database = _paths.CreateLinksDatabase();
            _store = new ProductLinkStore(database);
            _store.Add(
                "MASTER-1",
                new Dictionary<string, string?> { ["My Shop"] = "O'Neil", ["Quote\"Shop"] = "Q-1" }
            );
            _searcher = new DatabaseSearcher(database);
        }

        [Fact]
        public void SearchProduct_ArticleWithApostrophe_ReturnsMasterArticle() =>
            Assert.Equal("MASTER-1", _searcher.SearchProduct("My Shop", "O'Neil"));

        [Fact]
        public void SearchProduct_ShopNameWithQuote_ReturnsMasterArticle() =>
            Assert.Equal("MASTER-1", _searcher.SearchProduct("Quote\"Shop", "Q-1"));

        [Theory]
        [InlineData("NOPE")]
        [InlineData("o'neil")]
        [InlineData("Q-1")]
        public void SearchProduct_UnknownArticle_ReturnsInput(string article) =>
            Assert.Equal(article, _searcher.SearchProduct("My Shop", article));

        [Theory]
        [InlineData("")]
        [InlineData("Missing Shop")]
        public void SearchProduct_UnknownShop_ReturnsInput(string shopName) =>
            Assert.Equal("O'Neil", _searcher.SearchProduct(shopName, "O'Neil"));

        // Связи держатся в памяти, но правка в окне должна быть видна сразу.
        [Fact]
        public void SearchProduct_SeesChanges()
        {
            Assert.Equal("S", _searcher.SearchProduct("My Shop", "S"));

            var id = _store.Add("MASTER-2", new Dictionary<string, string?> { ["My Shop"] = "S" });
            Assert.Equal("MASTER-2", _searcher.SearchProduct("My Shop", "S"));

            _store.Delete(id);
            Assert.Equal("S", _searcher.SearchProduct("My Shop", "S"));
        }

        public void Dispose() => _paths.Dispose();
    }
}
