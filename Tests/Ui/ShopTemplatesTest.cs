using Business.Services.Storage;
using Core.Consts;
using Core.Entity;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Services;
using Localization;
using Tests.Settings;
using global::Ui.ModelView.Models.ShopManager;
using global::Ui.ModelView.View;

namespace Tests.Ui
{
    public class ShopTemplatesTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();
        private readonly CountingDialogs _dialogs = new();
        private readonly ShopStorage _storage;

        public ShopTemplatesTest()
        {
            Directory.CreateDirectory(_paths.ShopDirectoryPath);
            _storage = new ShopStorage(new ColumnMappingStorage(), new LocalizationService(), _dialogs, _paths, new ShopProvider());
        }

        private static ShopTemplate Template(string name = "SHOP")
        {
            var template = new ShopTemplate
            {
                Name = name,
                UnmappedHeaders = ["Код", "Цена"],
                Article = "Код",
                Price = "Цена",
                DataFormat = "dd.MM.yyyy",
                DiscountDateEnd = "Конец",
            };
            template.AvailabilityMap[ConstAvailability.InStock] = "+";
            return template;
        }

        private ShopManagerViewModel ViewModel()
        {
            _storage.AddShop(Template("A"));
            _storage.AddShop(Template("B"));
            return new ShopManagerViewModel(
                _storage, new NullLogger(), null!, new LocalizationService(), null!, _dialogs, null!
            );
        }

        [Fact]
        public void Editor_BuildReturnsSameTemplate()
        {
            var changes = 0;
            var built = new ShopTemplateEditor(Template(), key => key, () => changes++).Build();

            Assert.Equivalent(Template(), built);
            Assert.Equal(0, changes);
        }

        // Список, которому меняют варианты, сам присылает null — колонка не должна стираться.
        [Fact]
        public void ColumnField_KeepsValueWhenHeadersChange()
        {
            var editor = new ShopTemplateEditor(Template(), key => key, () => { });

            editor.ReplaceHeaders(["Другая"]);
            editor.Article.Selected = null;

            Assert.Equal("Код", editor.Article.Value);
            Assert.Contains(editor.Article.Options, o => o.Value == "Код");
            Assert.Equal("HeaderMissing", editor.Article.Hint);
        }

        [Fact]
        public void ColumnField_CanBeCleared()
        {
            var editor = new ShopTemplateEditor(Template(), key => key, () => { });

            editor.Article.Selected = editor.Article.Options[0];

            Assert.Null(editor.Build().Article);
            Assert.Equal("ArticleRequired", editor.Article.Hint);
        }

        [Fact]
        public void BrokenDateFormat_IsMarked()
        {
            var editor = new ShopTemplateEditor(Template(), key => key, () => { }) { DateFormat = "%" };
            Assert.True(editor.IsDateInvalid);
        }

        [Fact]
        public void SwitchShop_AsksOnlyWhenChanged()
        {
            var vm = ViewModel();
            vm.SelectedShop = "B";
            Assert.Equal((0, "B"), (_dialogs.Questions, vm.Editor!.Name));

            vm.Editor.RemoveHeader("Цена");
            Assert.True(vm.HasChanges);
            vm.SelectedShop = "A";

            // Ответ «нет»: правки отброшены, шаблон на месте.
            Assert.Equal((1, "A", false), (_dialogs.Questions, vm.Editor!.Name, vm.HasChanges));
            Assert.Contains("Цена", _storage.GetShopMapping("B")!.UnmappedHeaders);
        }

        // session.json лежит рядом с настройками; при переносе старых шаблонов он становился «магазином».
        [Fact]
        public async Task SessionFile_IsNotTakenForShop()
        {
            var session = Path.Combine(_paths.AppStorageRootPath, "session.json");
            await File.WriteAllTextAsync(session, "{\"Tasks\":[]}", TestContext.Current.CancellationToken);

            await new ShopStorageHostedService(
                new LocalizationService(), _dialogs, new ColumnMappingStorage(), _paths, new ShopProvider(), _storage, new NullLogger()
            ).StartAsync(CancellationToken.None);

            Assert.True(File.Exists(session));
            Assert.Empty(_storage.GetShopNames());
        }

        public void Dispose() => _paths.Dispose();

        private sealed class CountingDialogs : IDialogService
        {
            public int Questions { get; private set; }

            public Task<bool> QuestionDialogAsync(string title, string message, MyIcon icon = MyIcon.Question)
            {
                Questions++;
                return Task.FromResult(false);
            }

            public Task<bool> OkCancelDialogAsync(string title, string message, MyIcon icon = MyIcon.None) =>
                Task.FromResult(false);
            public Task ShowDefaultDialogAsync(string title, string message, MyIcon icon = MyIcon.None) =>
                Task.CompletedTask;
            public Task ShowStandardDialogAsWindowAsync(string title, string message, MyButtonEnum buttons = MyButtonEnum.Ok, MyIcon icon = MyIcon.None) =>
                Task.CompletedTask;
            public Task<T> RequiredReturnValueDialogAsync<T>(string title, string message, string[] buttons, MyIcon icon = MyIcon.None) =>
                throw new NotSupportedException();
        }
    }
}
