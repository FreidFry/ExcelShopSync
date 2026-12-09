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

        private ServiceProvider Build(IRunPreviewService? preview = null)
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
            _provider.GetRequiredService<IShopStorage>().AddShop(shop);
            _provider.GetRequiredService<IColumnMappingStorage>().AddColumn(shop);
            return _provider;
        }

        private static async Task RunAsync(IServiceProvider provider, params string[] tasks)
        {
            var options = provider.GetRequiredService<ProductProcessingOptions>();
            foreach (var task in tasks)
                Assert.True(options.TrySetFlag(task, true), task);

            var files = provider.GetRequiredService<IFileManager>();
            files.InitializeAllFiles();
            try
            {
                await provider.GetRequiredService<IOperationTaskFactory>().ExecuteOperations([.. tasks]);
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
