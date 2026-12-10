using Core.Entity;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using LocalDataBaseModule.Services;
using Localization;
using Tests.Settings;
using global::Ui.ModelView.View;

namespace Tests.DataBase
{
    public class ProductLinksTest : IDisposable
    {
        private const string Shop = "My Shop";

        private readonly TempAppPaths _paths = new();
        private readonly ProductLinkStore _store;

        public ProductLinksTest()
        {
            _store = new ProductLinkStore(_paths.CreateLinksDatabase());
        }

        private ProductLink Single() => Assert.Single(_store.Load([Shop]));

        private ProductLinksViewModel ViewModel(IProductLinkImporter? importer = null) =>
            new(
                new NoInit(),
                new OneShop(),
                _store,
                importer!,
                new PickedFile(),
                new YesDialogs(),
                new LocalizationService(),
                new NullLogger()
            );

        [Fact]
        public void RenameAndRemoveShop()
        {
            var first = _store.Add("M1", new Dictionary<string, string?> { ["A"] = "1", ["B"] = "old" });
            _store.Add("M2", new Dictionary<string, string?> { ["B"] = "2" });

            _store.RenameShop("Missing", "X");
            _store.RenameShop("A", "C");
            Assert.Equal("1", _store.Load(["C"]).Single(l => l.Id == first).ShopArticles["C"]);

            // Имя занято связями прежнего магазина: у переименованного они важнее, остальные не теряются.
            _store.RenameShop("C", "B");
            Assert.Equal(["2", "1"], _store.Load(["B"]).Select(l => l.ShopArticles["B"]));

            _store.RemoveShop("B");
            Assert.Equal([null, null], _store.Load(["B"]).Select(l => l.ShopArticles["B"]));
        }

        [Fact]
        public void Import_ShowsNewRows()
        {
            var vm = ViewModel(new AddingImporter(_store));
            var imported = new TaskCompletionSource();
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(vm.Status))
                    imported.TrySetResult();
            };

            ((System.Windows.Input.ICommand)vm.ImportCommand).Execute(null);

            Assert.True(imported.Task.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            Assert.Equal("M1", Assert.Single(vm.Rows).Master.Value);
        }

        private sealed class AddingImporter(ProductLinkStore store) : IProductLinkImporter
        {
            public LinksImportResult ImportFile(string path)
            {
                store.Add("M1", new Dictionary<string, string?>());
                return new LinksImportResult(1, 0, 0);
            }
        }

        private sealed class PickedFile : IFileProvider
        {
            public Task<string?> PickDatabaseFilePath() => Task.FromResult<string?>("old.db");
            public Task<List<string>?> PickExcelFilePaths() => throw new NotSupportedException();
            public Core.Interfaces.Excel.IExcelFile FetchExcelFile(string path) => throw new NotSupportedException();
            public List<Core.Interfaces.Excel.IExcelFile> FetchExcelFile(List<string> paths) =>
                throw new NotSupportedException();
        }

        // Ошибку записи EF оборачивает — окно должно сообщить о ней, а не упасть.
        [Fact]
        public void FailedSave_IsRevertedWithMessage()
        {
            var id = _store.Add("M1", new Dictionary<string, string?>());
            var vm = ViewModel();
            // Товар удалили мимо окна: внешний ключ не даст записать артикул.
            _store.Delete(id);

            vm.Rows[0].Cells[1].Value = "S";

            Assert.Null(vm.Rows[0].Cells[1].Value);
            Assert.NotNull(vm.Status);
        }

        [Fact]
        public void Store_AddEditDelete()
        {
            var id = _store.Add("M'1", new Dictionary<string, string?> { [Shop] = "S1" });
            Assert.Equal((id, "M'1", "S1"), (Single().Id, Single().MasterArticle, Single().ShopArticles[Shop]));

            _store.SetMasterArticle(id, "M2");
            _store.SetShopArticle(id, Shop, null);
            Assert.Equal(("M2", null), (Single().MasterArticle, Single().ShopArticles[Shop]));

            _store.Delete(id);
            Assert.Empty(_store.Load([Shop]));
        }

        [Fact]
        public void NewRow_IsSavedWhenMasterArticleEntered()
        {
            var vm = ViewModel();
            ((System.Windows.Input.ICommand)vm.AddCommand).Execute(null);
            var row = Assert.Single(vm.Rows);

            row.Cells[1].Value = "S1";
            Assert.Empty(_store.Load([Shop]));

            row.Master.Value = " M1 ";
            Assert.Equal(("M1", "S1"), (Single().MasterArticle, Single().ShopArticles[Shop]));
        }

        [Fact]
        public void BadMasterArticle_IsReverted()
        {
            _store.Add("M1", new Dictionary<string, string?>());
            _store.Add("M2", new Dictionary<string, string?>());
            var row = ViewModel().Rows[0];

            row.Master.Value = "M1";
            Assert.Equal("M2", row.Master.Value);

            row.Master.Value = "";
            Assert.Equal("M2", row.Master.Value);
            Assert.Equal(["M2", "M1"], _store.Load([]).Select(l => l.MasterArticle));
        }

        [Fact]
        public void SameShopArticleTwice_IsSavedWithWarning()
        {
            _store.Add("M1", new Dictionary<string, string?> { [Shop] = "S" });
            _store.Add("M2", new Dictionary<string, string?>());
            var vm = ViewModel();

            vm.Rows[0].Cells[1].Value = "S";

            Assert.Contains("M1", vm.Status);
            Assert.All(_store.Load([Shop]), l => Assert.Equal("S", l.ShopArticles[Shop]));
        }

        // Правка в отфильтрованной таблице раньше попадала в копию строк и терялась.
        [Fact]
        public void EditAndDelete_WorkWhileSearching()
        {
            _store.Add("M1", new Dictionary<string, string?>());
            _store.Add("M2", new Dictionary<string, string?>());
            var vm = ViewModel();
            vm.SearchText = "m1";

            var row = Assert.Single(vm.View.Cast<global::Ui.ModelView.Models.ProductLinks.LinkRow>());
            row.Cells[1].Value = "S1";
            Assert.Equal("S1", _store.Load([Shop]).Single(l => l.MasterArticle == "M1").ShopArticles[Shop]);

            ((System.Windows.Input.ICommand)vm.RemoveCommand).Execute(new List<object> { row });
            Assert.Equal("M2", Single().MasterArticle);
            Assert.Single(vm.Rows);
        }

        public void Dispose() => _paths.Dispose();

        private sealed class NoInit : IDataBaseInitializer
        {
            public void InitializeDatabase() { }
        }

        private sealed class OneShop : IShopStorage
        {
            public List<string> GetShopNames() => [Shop];
            public ShopTemplate? GetShopMapping(string shopName) => null;
            public bool ShopExists(string shopName) => false;
            public void SaveShopTemplate(ShopTemplate shop) { }
            public Task UpdateShopAsync(ShopTemplate updatedShop) => Task.CompletedTask;
            public void AddShop(string shopName) { }
            public void AddShop(ShopTemplate shop) { }
            public event Action<string>? ShopsChanged { add { } remove { } }
            public void RemoveShop(string shopName) { }
            public void RenameShop(string oldName, string newName) { }
        }

        private sealed class YesDialogs : IDialogService
        {
            public Task<bool> QuestionDialogAsync(string title, string message, MyIcon icon = MyIcon.Question) =>
                Task.FromResult(true);
            public Task<bool> OkCancelDialogAsync(string title, string message, MyIcon icon = MyIcon.None) =>
                Task.FromResult(true);
            public Task ShowDefaultDialogAsync(string title, string message, MyIcon icon = MyIcon.None) =>
                Task.CompletedTask;
            public Task ShowStandardDialogAsWindowAsync(string title, string message, MyButtonEnum buttons = MyButtonEnum.Ok, MyIcon icon = MyIcon.None) =>
                Task.CompletedTask;
            public Task<T> RequiredReturnValueDialogAsync<T>(string title, string message, string[] buttons, MyIcon icon = MyIcon.None) =>
                throw new NotSupportedException();
        }
    }
}
