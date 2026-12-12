using Avalonia.Controls;
using Core.Entity;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Localization;
using Ui.Interfaces;
using Ui.ModelView.Models;
using Ui.Services;

namespace Tests.Ui
{
    public class UnknownShopPromptTest
    {
        private readonly RecordingDialogs _dialogs = new();

        private UnknownShopPrompt Prompt() =>
            new(null!, new NoWindows(), _dialogs, new LocalizationService(), new NullLogger());

        private static IExcelFile File(string? shop, params string[] headers)
        {
            var sheet = new ExcelSheet { UnmappedHeaders = headers.Select((h, i) => (h, i + 1)).ToDictionary(x => x.h, x => x.Item2) };
            return new SheetFile("rozetka.xlsx", shop, [sheet]);
        }

        [Fact]
        public async Task KnownShop_NoDialog()
        {
            Assert.False(await Prompt().CheckFilesAsync([File("ROZETKA", "Артикул")]));
            Assert.Empty(_dialogs.Messages);
        }

        [Fact]
        public async Task UnknownShop_AsksToCreateTemplate_DeclineKeepsRun()
        {
            _dialogs.Answer = false;

            Assert.False(await Prompt().CheckFilesAsync([File("", "Артикул", "Ціна")]));

            var question = Assert.Single(_dialogs.Questions);
            Assert.Contains("rozetka.xlsx", question);
        }

        [Fact]
        public async Task UnknownShopWithoutHeaders_OnlyWarns()
        {
            Assert.False(await Prompt().CheckFilesAsync([File(null)]));

            Assert.Empty(_dialogs.Questions);
            Assert.Contains("rozetka.xlsx", Assert.Single(_dialogs.Messages));
        }

        // Подошли несколько магазинов: новый шаблон не предлагаем, магазин выбирают при запуске.
        [Fact]
        public async Task SeveralShops_NoTemplateOffer()
        {
            var file = File("", "Артикул");
            file.ShopCandidates = ["A", "B"];

            Assert.False(await Prompt().CheckFilesAsync([file]));
            Assert.Empty(_dialogs.Questions);
        }

        [Fact]
        public async Task NoAmbiguousFiles_RunContinuesWithoutWindow()
        {
            Assert.True(await Prompt().ChooseShopsAsync([File("A")], [File("")]));
        }

        [Fact]
        public void ShopChoice_OnlySourceCanBePriceList()
        {
            var file = File("");
            file.ShopCandidates = ["A", "B"];

            Assert.Equal(["A", "B"], new ShopChoice(file, "target").Options);

            var source = new ShopChoice(file, "source", "price");
            Assert.Null(source.Selected);
            Assert.Equal(["A", "B", "price"], source.Options);
            source.Selected = "B";
            Assert.Equal("B", source.Shop);
            source.Selected = "price";
            Assert.Null(source.Shop);
        }

        private sealed class SheetFile(string name, string? shop, List<IExcelSheet> sheets) : IExcelFile
        {
            public string FileLocation { get; set; } = name;
            public string FileName { get; set; } = name;
            public string? ShopName { get; set; } = shop;
            public IReadOnlyList<string> ShopCandidates { get; set; } = [];
            public PriceListMatch? PriceList { get; set; }
            public bool HasChangedOnDisk => false;
            public TimeSpan OpenTime { get; set; }
            public TimeSpan ReadTime { get; set; }
            public IEnumerable<IExcelSheet> SheetList => sheets;
        }

        private sealed class RecordingDialogs : IDialogService
        {
            public bool Answer { get; set; }
            public List<string> Questions { get; } = [];
            public List<string> Messages { get; } = [];

            public Task<bool> QuestionDialogAsync(string title, string message, MyIcon icon = MyIcon.Question)
            {
                Questions.Add(message);
                return Task.FromResult(Answer);
            }

            public Task ShowDefaultDialogAsync(string title, string message, MyIcon icon = MyIcon.None)
            {
                Messages.Add(message);
                return Task.CompletedTask;
            }

            public Task<T> RequiredReturnValueDialogAsync<T>(string title, string message, string[] buttons, MyIcon icon = MyIcon.None) =>
                throw new NotSupportedException();

            public Task<bool> OkCancelDialogAsync(string title, string message, MyIcon icon = MyIcon.None) =>
                throw new NotSupportedException();
        }

        // Окно шаблонов в этих сценариях открываться не должно.
        private sealed class NoWindows : IWindowPresenter
        {
            public TWindow Create<TWindow>() where TWindow : class => throw new InvalidOperationException("window created");
            public void Show(Window window) => throw new InvalidOperationException();
            public Task ShowDialogAsync(Window window, CancellationToken cancellationToken = default) => throw new InvalidOperationException();
            public Window? GetActiveWindow() => null;
        }

        private sealed class NullLogger : ILogger
        {
            public void Log(string message, string? pref = null) { }
            public void LogError(string message, string member = "", string file = "") { }
            public void LogInfo(string message) { }
            public void LogWarning(string message, string member = "", string file = "") { }
        }
    }
}
