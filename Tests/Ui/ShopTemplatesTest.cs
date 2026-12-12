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
            _storage = new ShopStorage(new LocalizationService(), _dialogs, _paths, new ShopProvider());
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

        // База связей недоступна (здесь её просто нет): магазин остаётся под прежним именем, а пользователь это видит.
        [Fact]
        public void Rename_LinksNotUpdated_IsRolledBackAndReported()
        {
            var viewModel = ViewModel();
            _storage.SaveShopTemplate(Template("A"));
            viewModel.SelectedShop = "A";
            _dialogs.Answer = "C";

            ((System.Windows.Input.ICommand)viewModel.RenameShopCommand).Execute(null);

            Assert.Single(_dialogs.Messages);
            Assert.Equal(["A", "B"], _storage.GetShopNames().Order());
            Assert.True(_storage.ShopExists("A"));
            Assert.Equal("A", viewModel.SelectedShop);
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
                new LocalizationService(), _dialogs, _paths, new ShopProvider(), _storage, new NullLogger()
            ).StartAsync(CancellationToken.None);

            Assert.True(File.Exists(session));
            Assert.Empty(_storage.GetShopNames());
        }

        // Раньше о повреждённом шаблоне знал только журнал: магазин просто пропадал.
        [Fact]
        public async Task BrokenTemplate_IsReported()
        {
            await File.WriteAllTextAsync(Path.Combine(_paths.ShopDirectoryPath, "BAD.json"), "{ bad", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(
                Path.Combine(_paths.AppStorageRootPath, "price-list-layouts.json"), "[]", TestContext.Current.CancellationToken
            );

            await new ShopStorageHostedService(
                new LocalizationService(), _dialogs, _paths, new ShopProvider(), _storage, new NullLogger()
            ).StartAsync(CancellationToken.None);

            Assert.Contains("BAD.json", Assert.Single(_dialogs.Messages));
        }

        private async Task<ShopStorage> RestartAsync()
        {
            var storage = new ShopStorage(new LocalizationService(), _dialogs, _paths, new ShopProvider());
            await new ShopStorageHostedService(
                new LocalizationService(), _dialogs, _paths, new ShopProvider(), storage, new NullLogger()
            ).StartAsync(CancellationToken.None);
            return storage;
        }

        private string ShopPath(string fileName) => Path.Combine(_paths.ShopDirectoryPath, fileName);

        // Копия стоит по алфавиту раньше самого шаблона: раньше загружалась она, и правки пропадали после перезапуска.
        [Theory]
        [InlineData("PROM - Copy.json")]
        [InlineData("PROM — копия.json")]
        public async Task CopyOfTemplate_DoesNotReplaceItAndIsReported(string copy)
        {
            _storage.SaveShopTemplate(Template("PROM"));
            File.Copy(ShopPath("PROM.json"), ShopPath(copy));
            var changed = Template("PROM");
            changed.Price = "Новая цена";
            _storage.SaveShopTemplate(changed);

            var storage = await RestartAsync();

            Assert.Equal("Новая цена", storage.GetShopMapping("PROM")!.Price);
            Assert.Equal(["PROM"], storage.GetShopNames());
            Assert.Contains(copy, Assert.Single(_dialogs.Messages));
            Assert.True(File.Exists(ShopPath(copy)));
        }

        // Имя магазина — MY_SHOP, и удаление искало MY_SHOP.json: магазин возвращался при следующем запуске.
        [Fact]
        public async Task TemplateWithOtherFileName_IsRenamedAndCanBeDeleted()
        {
            _storage.SaveShopTemplate(Template("MY_SHOP"));
            File.Move(ShopPath("MY_SHOP.json"), ShopPath("My Shop.json"));

            var storage = await RestartAsync();

            Assert.Equal(["MY_SHOP.json"], Directory.GetFiles(_paths.ShopDirectoryPath).Select(Path.GetFileName));
            Assert.Empty(_dialogs.Messages);

            storage.RemoveShop("MY_SHOP");
            Assert.Empty((await RestartAsync()).GetShopNames());
        }

        [Fact]
        public void SameWordForTwoStatuses_IsMarked()
        {
            var editor = new ShopTemplateEditor(Template(), key => key, () => { });
            Assert.All(editor.Statuses, s => Assert.Null(s.Hint));

            editor.Statuses[1].Value = "+ ";

            Assert.Equal(["StatusDuplicate", "StatusDuplicate", null, null], editor.Statuses.Select(s => s.Hint));
        }

        [Theory]
        [InlineData("05.03.2026", "dd.MM.yyyy")] // день и месяц неоднозначны — первым привычный порядок
        [InlineData("25.03.2026", "dd.MM.yyyy")]
        [InlineData("5.12.2026", "d.M.yyyy")]
        [InlineData("25/03/2026 18:31", "dd/MM/yyyy HH:mm")]
        [InlineData("03/25/2026", "MM/dd/yyyy")]
        [InlineData("2026-03-05", "yyyy-MM-dd")]
        [InlineData("2026-25-03", "yyyy-dd-MM")]
        [InlineData("20260325", "yyyyMMdd")]
        [InlineData("25032026", "ddMMyyyy")]
        [InlineData("20260325183142", "yyyyMMddHHmmss")]
        [InlineData("2026-03-05T18:31:42", "yyyy-MM-ddTHH:mm:ss")]
        [InlineData("2026-03-05T18:31:42.123Z", "yyyy-MM-ddTHH:mm:ss.fff'Z'")]
        [InlineData("2026-03-05T18:31:42+02:00", "yyyy-MM-ddTHH:mm:sszzz")]
        [InlineData("25 Mar 2026", "dd MMM yyyy")]
        [InlineData("25.03.2026 г.", "dd.MM.yyyy 'г'.")]
        [InlineData("03/25/2026 6:31 PM", "MM/dd/yyyy h:mm tt")]
        [InlineData("45.03.2026", null)]
        [InlineData("завтра", null)]
        [InlineData("", null)]
        public void DateFormat_IsDetectedBySample(string sample, string? expected)
        {
            Assert.Equal(expected, DateFormatAnalyzer.Detect(sample).FirstOrDefault());
        }

        [Theory]
        [InlineData("dd.MM.yyyy", null)]
        [InlineData("yyyy-MM-ddTHH:mm:ssZ", null)]
        [InlineData("dd.MM.yyyy 'Year'", null)]
        [InlineData("d", null)]
        [InlineData("dd.mm.yyyy", "DateHintMinutes")]
        [InlineData("yyyy-M-D", "DateHintLetter")]
        [InlineData("dd.MM.yyyy HH:MM", "DateHintMonthTwice")]
        [InlineData("dd.MM.yyyy hh:mm", "DateHintHalfDay")]
        [InlineData("dd.MM", "DateHintMissing")]
        public void DateFormat_ProbableMistakeIsHinted(string format, string? expected)
        {
            var editor = new ShopTemplateEditor(Template(), key => key, () => { }) { DateFormat = format };

            // Подсказка ничего не запрещает: формат сохраняется как есть.
            Assert.Equal((expected, format), (editor.DateHint, editor.Build().DataFormat));
        }

        [Fact]
        public void DateBuilder_SetsFormat()
        {
            var editor = new ShopTemplateEditor(Template(), key => key, () => { });
            var builder = editor.DateBuilder;

            builder.Sample = "2026-03-25";
            Assert.Equal(("yyyy-MM-dd", 0), (editor.DateFormat, builder.Candidates.Count));

            // Неоднозначную дату программа не выбирает сама.
            builder.Sample = "05.03.2026";
            Assert.Equal(["dd.MM.yyyy", "MM.dd.yyyy"], builder.Candidates.Select(c => c.Format));
            Assert.Equal("yyyy-MM-dd", editor.DateFormat);

            ((System.Windows.Input.ICommand)builder.RemoveLastCommand).Execute(null);
            ((System.Windows.Input.ICommand)builder.RemoveLastCommand).Execute(null);
            Assert.Equal("yyyy-MM", editor.DateFormat);
            ((System.Windows.Input.ICommand)builder.AppendCommand).Execute("/");
            Assert.Equal("yyyy-MM/", editor.DateFormat);
            ((System.Windows.Input.ICommand)builder.ClearCommand).Execute(null);
            Assert.Null(editor.DateFormat);
            ((System.Windows.Input.ICommand)builder.RemoveLastCommand).Execute(null);
            Assert.Null(editor.DateFormat);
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
            public List<string> Messages { get; } = [];

            public Task ShowDefaultDialogAsync(string title, string message, MyIcon icon = MyIcon.None)
            {
                Messages.Add(message);
                return Task.CompletedTask;
            }
            public string? Answer { get; set; }

            public Task<T> RequiredReturnValueDialogAsync<T>(string title, string message, string[] buttons, MyIcon icon = MyIcon.None) =>
                Answer is T answer ? Task.FromResult(answer) : throw new NotSupportedException();
        }
    }
}
