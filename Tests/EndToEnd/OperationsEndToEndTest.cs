using Core.Consts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Properties;
using Core.Reports;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using OfficeOpenXml;
using Tests.DataBase;
using Tests.Settings;

namespace Tests.EndToEnd
{
    /// <summary>
    /// Сквозные проверки: настоящие .xlsx на диске, шаблон магазина, загрузка файлов,
    /// операции и сохранение через тот же DI, что и в приложении. Ловят поломки вроде
    /// пустого списка листов, при которых операции молча ничего не меняют.
    /// </summary>
    public class OperationsEndToEndTest : IDisposable
    {
        private const string ShopName = "TESTSHOP";
        private const string HeaderArticle = "Код товару";
        private const string HeaderPrice = "Ціна продажу";
        private const string HeaderOldPrice = "Стара ціна";

        private readonly TempAppPaths _paths = new();
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        private readonly string _dir;
        private readonly string _targetPath;
        private readonly string _sourcePath;
        private ServiceProvider? _provider;

        public OperationsEndToEndTest()
        {
            _connection.Open();
            _dir = Path.Combine(_paths.AppStorageRootPath, "work");
            Directory.CreateDirectory(_dir);
            _targetPath = Path.Combine(_dir, "shop.xlsx");
            _sourcePath = Path.Combine(_dir, "price.xlsx");

            // Магазин: A1 и A2 есть в прайсе, A3 нет.
            WriteWorkbook(
                _targetPath,
                [HeaderArticle, HeaderPrice, HeaderOldPrice],
                [
                    ["A1", 100m, null],
                    ["A2", 200m, null],
                    ["A3", 50m, null],
                ]
            );
            // Прайс распознаётся по стандартным заголовкам (Артикул / Цена).
            WriteWorkbook(
                _sourcePath,
                ["Артикул", "Цена"],
                [
                    ["A1", 110m],
                    ["A2", 180m],
                ]
            );
        }

        private ServiceProvider Build(IRunPreviewService? preview = null, Action<ShopTemplate>? configure = null)
        {
            var services = new ServiceCollection();
            services.AddDependencyInjection();
            services.AddSingleton<IAppPathsProvider>(_paths);
            services.AddSingleton<ILogger>(new NullLogger());
            services.AddSingleton<ISqliteDbContext>(new InMemorySqliteContext(_connection));
            if (preview != null)
                services.AddSingleton(preview);
            _provider = services.BuildServiceProvider();

            var shop = new ShopTemplate
            {
                Name = ShopName,
                UnmappedHeaders = [HeaderArticle, HeaderPrice, HeaderOldPrice],
                Article = HeaderArticle,
                Price = HeaderPrice,
                OldPrice = HeaderOldPrice,
            };
            configure?.Invoke(shop);
            _provider.GetRequiredService<IShopStorage>().AddShop(shop);
            _provider.GetRequiredService<IColumnMappingStorage>().AddColumn(shop);
            return _provider;
        }

        private static Task RunAsync(IServiceProvider provider, params string[] tasks) =>
            RunAsync(provider, null, CancellationToken.None, tasks);

        private static async Task RunAsync(
            IServiceProvider provider,
            IProgress<RunProgress>? progress,
            CancellationToken token,
            params string[] tasks
        )
        {
            var options = provider.GetRequiredService<ProductProcessingOptions>();
            foreach (var task in tasks)
                Assert.True(options.TrySetFlag(task, true), task);

            var files = provider.GetRequiredService<IFileManager>();
            files.InitializeAllFiles();
            try
            {
                await provider
                    .GetRequiredService<IOperationTaskFactory>()
                    .ExecuteOperations([.. tasks], progress, token);
            }
            finally
            {
                files.ClearAfterComplete();
            }
        }

        private void AddPaths(IServiceProvider provider, bool withSource = true)
        {
            var files = provider.GetRequiredService<IFileManager>();
            files.TargetPaths.Add(_targetPath);
            if (withSource)
                files.SourcePaths.Add(_sourcePath);
        }

        // По умолчанию CreateNewFileWhileSave = true: результат пишется в «shopNew.xlsx».
        private string SavedPath => Path.Combine(_dir, "shopNew.xlsx");

        [Fact]
        public async Task SyncPrices_UpdatesFoundArticles_LeavesMissingOnes()
        {
            var provider = Build();
            AddPaths(provider);

            await RunAsync(provider, nameof(ProductProcessingOptions.ShouldSyncPrices));

            var prices = ReadColumn(SavedPath, 2);
            Assert.Equal(110m, prices["A1"]);
            Assert.Equal(180m, prices["A2"]);
            Assert.Equal(50m, prices["A3"]);
        }

        [Fact]
        public async Task IncreasePrices_WritesMarkedUpPriceToOldPriceColumn()
        {
            var provider = Build();
            AddPaths(provider, withSource: false);
            provider.GetRequiredService<ProductProcessingOptions>().PriceIncreaseMultiplier = 1.5m;

            await RunAsync(provider, nameof(ProductProcessingOptions.ShouldIncreasePrices));

            var oldPrices = ReadColumn(SavedPath, 3);
            Assert.Equal(150m, oldPrices["A1"]);
            Assert.Equal(300m, oldPrices["A2"]);
            Assert.Equal(75m, oldPrices["A3"]);
        }

        [Fact]
        public async Task SyncThenIncrease_MarkupIsAppliedToSyncedPrice()
        {
            var provider = Build();
            AddPaths(provider);
            provider.GetRequiredService<ProductProcessingOptions>().PriceIncreaseMultiplier = 1.5m;

            // Порядок флажков обратный: порядок выполнения задаёт TaskAttribute.Order.
            await RunAsync(
                provider,
                nameof(ProductProcessingOptions.ShouldIncreasePrices),
                nameof(ProductProcessingOptions.ShouldSyncPrices)
            );

            var oldPrices = ReadColumn(SavedPath, 3);
            Assert.Equal(165m, oldPrices["A1"]);
            Assert.Equal(270m, oldPrices["A2"]);
        }

        [Fact]
        public async Task PreviewCancelled_NothingSavedAndNoReport()
        {
            var preview = new FakePreview(confirm: false);
            var provider = Build(preview);
            AddPaths(provider);

            await RunAsync(provider, nameof(ProductProcessingOptions.ShouldSyncPrices));

            Assert.False(File.Exists(SavedPath));
            Assert.Empty(Directory.GetFiles(_dir, "*report*"));
            Assert.Equal(100m, ReadColumn(_targetPath, 2)["A1"]);

            var report = Assert.IsType<RunReport>(preview.Seen);
            Assert.Equal(2, report.Changes.Count);
            var missing = Assert.Single(report.Skipped);
            Assert.Equal("A3", missing.Article);
            Assert.Equal(SkipReason.NotFoundInSource, missing.Reason);
        }

        [Fact]
        public async Task PreviewConfirmed_SavesAndWritesReportNextToResult()
        {
            var provider = Build(new FakePreview(confirm: true));
            AddPaths(provider);

            await RunAsync(provider, nameof(ProductProcessingOptions.ShouldSyncPrices));

            Assert.Equal(110m, ReadColumn(SavedPath, 2)["A1"]);
            var reportPath = Assert.Single(Directory.GetFiles(_dir, "shopNew report *.xlsx"));
            using var package = new ExcelPackage(new FileInfo(reportPath));
            Assert.Equal(3, package.Workbook.Worksheets.Count);
        }

        [Fact]
        public async Task Progress_ReportsStagesTaskAndRows()
        {
            var provider = Build();
            AddPaths(provider);
            var progress = new RecordingProgress();

            await RunAsync(provider, progress, CancellationToken.None, nameof(ProductProcessingOptions.ShouldSyncPrices));

            var stages = progress.Items.Select(p => p.Stage).Distinct().ToList();
            Assert.Equal([RunStage.Preparing, RunStage.Task, RunStage.Report, RunStage.Saving], stages);
            var task = progress.Items.Where(p => p.Stage == RunStage.Task).ToList();
            Assert.All(task, p => Assert.Equal(nameof(ProductProcessingOptions.ShouldSyncPrices), p.TaskName));
            Assert.Contains(task, p => p.RowCount == 3 && p.Row == 3);
        }

        [Fact]
        public async Task StopDuringTask_NothingSavedAndNoReport()
        {
            var provider = Build(new FakePreview(confirm: true));
            AddPaths(provider);
            using var cancellation = new CancellationTokenSource();
            // Останавливаем, как только началась задача: следующая строка прервёт её.
            var progress = new RecordingProgress(p =>
            {
                if (p.Stage == RunStage.Task)
                    cancellation.Cancel();
            });

            await RunAsync(provider, progress, cancellation.Token, nameof(ProductProcessingOptions.ShouldSyncPrices));

            Assert.False(File.Exists(SavedPath));
            Assert.Empty(Directory.GetFiles(_dir, "*report*"));
            Assert.DoesNotContain(progress.Items, p => p.Stage == RunStage.Saving);
        }

        [Fact]
        public async Task FindMissing_HighlightsMissingArticleAndListsItInReport()
        {
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider);

            await RunAsync(provider, nameof(ProductProcessingOptions.ShouldFindMissingProducts));

            using (var package = new ExcelPackage(new FileInfo(SavedPath)))
            {
                var sheet = package.Workbook.Worksheets.First();
                Assert.Equal("FFFFC7CE", sheet.Cells[4, 1].Style.Fill.BackgroundColor.Rgb); // A3
                Assert.NotEqual("FFFFC7CE", sheet.Cells[2, 1].Style.Fill.BackgroundColor.Rgb); // A1
            }

            var missing = Assert.Single(preview.Seen!.Skipped);
            Assert.Equal("A3", missing.Article);
            Assert.Single(Directory.GetFiles(_dir, "shopNew report *.xlsx"));
        }

        [Fact]
        public async Task FindMissing_WithoutSource_ReportsErrorAndHighlightsNothing()
        {
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider, withSource: false);

            await RunAsync(provider, nameof(ProductProcessingOptions.ShouldFindMissingProducts));

            Assert.Empty(preview.Seen!.Skipped);
            Assert.Single(preview.Seen.Errors);
        }

        private const string HeaderAvailability = "Наявність";
        private const string HeaderQuantity = "Кількість";

        /// <summary>
        /// Магазин с колонками наличия и количества; все товары «в наличии» по 5 шт.
        /// <paramref name="outOfStock"/> — как в магазине пишется «нет в наличии» (null — не задано).
        /// </summary>
        private ServiceProvider BuildWithStock(IRunPreviewService? preview, string? outOfStock)
        {
            File.Delete(_targetPath);
            WriteWorkbook(
                _targetPath,
                [HeaderArticle, HeaderPrice, HeaderOldPrice, HeaderAvailability, HeaderQuantity],
                [
                    ["A1", 100m, null, "Є", 5m],
                    ["A2", 200m, null, "Є", 5m],
                    ["A3", 50m, null, "Є", 5m],
                ]
            );
            return Build(
                preview,
                shop =>
                {
                    shop.UnmappedHeaders = [.. shop.UnmappedHeaders, HeaderAvailability, HeaderQuantity];
                    shop.Availability = HeaderAvailability;
                    shop.Quantity = HeaderQuantity;
                    shop.AvailabilityMap[ConstAvailability.InStock] = "Є";
                    shop.AvailabilityMap[ConstAvailability.OutOfStock] = outOfStock;
                }
            );
        }

        [Fact]
        public async Task ZeroMissingStock_MarksOnlyArticlesMissingFromSource()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            AddPaths(provider);

            await RunAsync(provider, nameof(ProductProcessingOptions.ShouldZeroMissingStock));

            var availability = ReadText(SavedPath, 4);
            var quantity = ReadColumn(SavedPath, 5);
            Assert.Equal("Немає", availability["A3"]);
            Assert.Equal(0m, quantity["A3"]);
            Assert.Equal("Є", availability["A1"]);
            Assert.Equal(5m, quantity["A1"]);
            Assert.Equal("Є", availability["A2"]);
            Assert.Equal(5m, quantity["A2"]);
            Assert.Empty(preview.Seen!.Errors);
        }

        [Fact]
        public async Task ZeroMissingStock_WithoutSource_ChangesNothingAndReportsError()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            AddPaths(provider, withSource: false);

            await RunAsync(provider, nameof(ProductProcessingOptions.ShouldZeroMissingStock));

            Assert.Single(preview.Seen!.Errors);
            Assert.Empty(preview.Seen.Changes);
            Assert.All(ReadText(_targetPath, 4).Values, v => Assert.Equal("Є", v));
        }

        [Fact]
        public async Task ZeroMissingStock_NoOutOfStockValue_ZeroesQuantityOnlyAndReportsOnce()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: null);
            AddPaths(provider);

            await RunAsync(provider, nameof(ProductProcessingOptions.ShouldZeroMissingStock));

            Assert.Equal("Є", ReadText(SavedPath, 4)["A3"]);
            Assert.Equal(0m, ReadColumn(SavedPath, 5)["A3"]);
            Assert.Single(preview.Seen!.Errors);
        }

        /// <summary>Артикул (колонка 1) → текст колонки <paramref name="column"/>.</summary>
        private static Dictionary<string, string> ReadText(string path, int column)
        {
            using var package = new ExcelPackage(new FileInfo(path));
            var sheet = package.Workbook.Worksheets.First();
            var result = new Dictionary<string, string>();
            for (var row = 2; row <= sheet.Dimension.End.Row; row++)
                result[sheet.Cells[row, 1].Text] = sheet.Cells[row, column].Text;
            return result;
        }

        private sealed class RecordingProgress(Action<RunProgress>? onReport = null) : IProgress<RunProgress>
        {
            private readonly Lock _sync = new();
            public List<RunProgress> Items { get; } = [];

            public void Report(RunProgress value)
            {
                lock (_sync)
                    Items.Add(value);
                onReport?.Invoke(value);
            }
        }

        private static void WriteWorkbook(string path, string[] headers, object?[][] rows)
        {
            using var package = new ExcelPackage();
            var sheet = package.Workbook.Worksheets.Add("Sheet1");
            for (var c = 0; c < headers.Length; c++)
                sheet.Cells[1, c + 1].Value = headers[c];
            for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < rows[r].Length; c++)
                sheet.Cells[r + 2, c + 1].Value = rows[r][c];
            package.SaveAs(new FileInfo(path));
        }

        /// <summary>Артикул (колонка 1) → числовое значение колонки <paramref name="column"/>.</summary>
        private static Dictionary<string, decimal?> ReadColumn(string path, int column)
        {
            using var package = new ExcelPackage(new FileInfo(path));
            var sheet = package.Workbook.Worksheets.First();
            var result = new Dictionary<string, decimal?>();
            for (var row = 2; row <= sheet.Dimension.End.Row; row++)
            {
                var value = sheet.Cells[row, column].Value;
                result[sheet.Cells[row, 1].Text] = value == null ? null : Convert.ToDecimal(value);
            }
            return result;
        }

        public void Dispose()
        {
            _provider?.Dispose();
            _connection.Dispose();
            _paths.Dispose();
        }

        private sealed class FakePreview(bool confirm) : IRunPreviewService
        {
            public RunReport? Seen { get; private set; }

            public Task<bool> ConfirmSaveAsync(RunReport report)
            {
                Seen = report;
                return Task.FromResult(confirm);
            }
        }
    }
}
