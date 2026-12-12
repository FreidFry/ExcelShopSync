using Business.Extensions;
using Business.Pipeline;
using Business.Services.PriceLists;
using Core.Consts;
using Core.Entity;
using Core.Enums;
using Core.Exceptions;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Operations;
using Core.Properties;
using Core.Reports;
using Microsoft.Extensions.DependencyInjection;
using OfficeOpenXml;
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
        private readonly string _dir;
        private readonly string _targetPath;
        private readonly string _sourcePath;
        private ServiceProvider? _provider;

        public OperationsEndToEndTest()
        {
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

        private ServiceProvider Build(
            IRunPreviewService? preview = null,
            Action<ShopTemplate>? configure = null,
            IDialogService? dialogs = null,
            Action<IServiceCollection>? register = null
        )
        {
            var services = new ServiceCollection();
            services.AddDependencyInjection();
            services.AddSingleton<IAppPathsProvider>(_paths);
            services.AddSingleton<ILogger>(new NullLogger());
            if (preview != null)
                services.AddSingleton(preview);
            if (dialogs != null)
                services.AddSingleton(dialogs);
            register?.Invoke(services);
            _provider = services.BuildServiceProvider();
            _provider.GetRequiredService<IDataBaseInitializer>().InitializeDatabase();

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
                options.SetSelected(task, true);

            var files = provider.GetRequiredService<IFileManager>();
            files.OpenFiles();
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

            await RunAsync(provider, OperationIds.SyncPrices);

            var prices = ReadColumn(SavedPath, 2);
            Assert.Equal(110m, prices["A1"]);
            Assert.Equal(180m, prices["A2"]);
            Assert.Equal(50m, prices["A3"]);
        }

        [Fact]
        public async Task EmptySheetInPriceList_IsSkipped()
        {
            using (var package = new ExcelPackage(new FileInfo(_sourcePath)))
            {
                package.Workbook.Worksheets.Add("Empty");
                package.Save();
            }
            var provider = Build();
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(110m, ReadColumn(SavedPath, 2)["A1"]);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task UnreadableFile_StopsRunAndNamesFile(bool isTarget)
        {
            var path = isTarget ? _targetPath : _sourcePath;
            File.WriteAllText(path, "not an Excel file");
            var provider = Build();
            AddPaths(provider);

            var error = await Assert.ThrowsAsync<AppException>(() => RunAsync(provider, OperationIds.SyncPrices));

            Assert.Contains(Path.GetFileName(path), error.Message);
            Assert.NotNull(error.InnerException);
            Assert.False(File.Exists(SavedPath));
        }

        // Вместо пропавшего файла EPPlus создаёт пустую книгу, и раньше запуск шёл дальше без его товаров.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task MissingFile_StopsRunAndNamesFile(bool isTarget)
        {
            var path = isTarget ? _targetPath : _sourcePath;
            File.Delete(path);
            var provider = Build();
            AddPaths(provider);

            var error = await Assert.ThrowsAsync<AppException>(() => RunAsync(provider, OperationIds.SyncPrices));

            Assert.Contains(Path.GetFileName(path), error.Message);
            Assert.IsType<FileNotFoundException>(error.InnerException);
            Assert.False(File.Exists(path));
            Assert.False(File.Exists(SavedPath));
        }

        [Fact]
        public async Task IncreasePrices_WritesMarkedUpPriceToOldPriceColumn()
        {
            var provider = Build();
            AddPaths(provider, withSource: false);
            provider.GetRequiredService<ProductProcessingOptions>().PriceIncreaseMultiplier = 1.5m;

            await RunAsync(provider, OperationIds.IncreasePrices);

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

            // Порядок флажков обратный: порядок выполнения задают зависимости.
            await RunAsync(
                provider,
                OperationIds.IncreasePrices,
                OperationIds.SyncPrices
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

            await RunAsync(provider, OperationIds.SyncPrices);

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

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(110m, ReadColumn(SavedPath, 2)["A1"]);
            var reportPath = Assert.Single(Directory.GetFiles(_dir, "shopNew report *.xlsx"));
            using var package = new ExcelPackage(new FileInfo(reportPath));
            Assert.Equal(3, package.Workbook.Worksheets.Count);
        }

        [Fact]
        public async Task Progress_ReportsStagesFileAndRows()
        {
            var provider = Build();
            AddPaths(provider);
            var progress = new RecordingProgress();

            await RunAsync(provider, progress, CancellationToken.None, OperationIds.SyncPrices);

            var stages = progress.Items.Select(p => p.Stage).Distinct().ToList();
            Assert.Equal([RunStage.Preparing, RunStage.Processing, RunStage.Report, RunStage.Saving], stages);
            var task = progress.Items.Where(p => p.Stage == RunStage.Processing).ToList();
            Assert.All(task, p => Assert.Equal(("shop.xlsx", 1, 1), (p.FileName, p.FileIndex, p.FileCount)));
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
                if (p.Stage == RunStage.Processing)
                    cancellation.Cancel();
            });

            await RunAsync(provider, progress, cancellation.Token, OperationIds.SyncPrices);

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

            await RunAsync(provider, OperationIds.FindMissingProducts);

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

            await RunAsync(provider, OperationIds.FindMissingProducts);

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

            await RunAsync(provider, OperationIds.ZeroMissingStock);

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

            await RunAsync(provider, OperationIds.ZeroMissingStock);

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

            await RunAsync(provider, OperationIds.ZeroMissingStock);

            Assert.Equal("Є", ReadText(SavedPath, 4)["A3"]);
            Assert.Equal(0m, ReadColumn(SavedPath, 5)["A3"]);
            Assert.Single(preview.Seen!.Errors);
        }

        // Раньше обнулялся весь магазин, если заголовки источника не узнаны. Хороший второй источник не спасает.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ZeroMissingStock_UnreadableSource_ChangesNothingAndReportsError(bool withGoodSource)
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            AddPaths(provider, withSource: withGoodSource);
            var unreadable = Path.Combine(_dir, "unreadable.xlsx");
            WriteWorkbook(unreadable, ["SKU", "Кол-во"], [["A3", 7m]]);
            provider.GetRequiredService<IFileManager>().SourcePaths.Add(unreadable);

            await RunAsync(provider, OperationIds.ZeroMissingStock);

            Assert.Contains("unreadable", Assert.Single(preview.Seen!.Errors));
            Assert.Empty(preview.Seen.Changes);
        }

        // Раньше колонка бралась из шаблона первого магазина, где встретился такой заголовок.
        [Fact]
        public async Task Columns_AreTakenFromTemplateOfFilesOwnShop()
        {
            var provider = Build();
            AddPaths(provider);
            // Чужой шаблон должен стоять первым: добавляем магазин файла заново после него.
            var shops = provider.GetRequiredService<IShopStorage>();
            var own = shops.GetShopMapping(ShopName)!;
            Directory.CreateDirectory(_paths.ShopDirectoryPath);
            shops.RemoveShop(ShopName);
            shops.AddShop(
                new ShopTemplate
                {
                    Name = "OTHER",
                    UnmappedHeaders = [HeaderArticle, HeaderOldPrice, "Бренд", "Вага"],
                    Article = HeaderArticle,
                    Price = HeaderOldPrice,
                }
            );
            shops.AddShop(own);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(110m, ReadColumn(SavedPath, 2)["A1"]);
            Assert.Null(ReadColumn(SavedPath, 3)["A1"]);
        }

        // Подошли два магазина: колонки берутся из того, который указал пользователь, пусть он подходит и хуже.
        [Theory]
        [InlineData(ShopName, 2)]
        [InlineData("OTHER", 3)]
        public async Task SeveralMatchingShops_ChosenOneIsUsed(string chosen, int writtenColumn)
        {
            var provider = Build();
            AddPaths(provider);
            provider.GetRequiredService<IShopStorage>().AddShop(
                new ShopTemplate
                {
                    Name = "OTHER",
                    UnmappedHeaders = [HeaderArticle, HeaderOldPrice],
                    Article = HeaderArticle,
                    Price = HeaderOldPrice,
                }
            );
            var files = provider.GetRequiredService<IFileManager>();
            files.OpenFiles();
            var target = Assert.Single(provider.GetRequiredService<IFileStorage>().Target);
            Assert.Equal(string.Empty, target.ShopName);
            Assert.Equal([ShopName, "OTHER"], target.ShopCandidates);

            provider.GetRequiredService<Core.Interfaces.Excel.IExcelFileFactory>().AssignShop(target, chosen);
            Assert.Empty(target.ShopCandidates);
            await provider.GetRequiredService<IOperationTaskFactory>().ExecuteOperations([OperationIds.SyncPrices]);
            files.ClearAfterComplete();

            Assert.Equal(110m, ReadColumn(SavedPath, writtenColumn)["A1"]);
        }

        // Раньше прайс с «Артикул» и «Наличие» принимался за магазин с такими же колонками,
        // и «Нет в наличии» превращалось в «под заказ».
        [Theory]
        [InlineData("Фото", "Бренд", "Вага")]
        // Колонок у магазина мало: прайс всё же принят за магазин, но статус понят верно.
        [InlineData("Фото")]
        public async Task PriceList_IsNotMistakenForShop(params string[] otherHeaders)
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            var other = new ShopTemplate
            {
                Name = "OTHER",
                UnmappedHeaders = ["Артикул", "Наличие", .. otherHeaders],
                Article = "Артикул",
                Availability = "Наличие",
            };
            other.AvailabilityMap[ConstAvailability.OutOfStock] = "-";
            provider.GetRequiredService<IShopStorage>().AddShop(other);
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Наличие"], [["A1", "Нет в наличии"]]);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncAvailability);

            Assert.Equal("Немає", ReadText(SavedPath, 4)["A1"]);
            Assert.Empty(preview.Seen!.Errors);
        }

        // Раньше текст вместо количества записывался в магазин как 0.
        [Fact]
        public async Task SyncQuantity_TextInSource_LeavesQuantityUnchanged()
        {
            var provider = BuildWithStock(null, outOfStock: "Немає");
            File.Delete(_sourcePath);
            WriteWorkbook(
                _sourcePath,
                [HeaderArticle, HeaderPrice, HeaderOldPrice, HeaderAvailability, HeaderQuantity],
                [
                    ["A1", null, null, null, "много"],
                    ["A2", null, null, null, 9m],
                    ["A3", null, null, null, 0m],
                ]
            );
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncQuantities);

            var quantity = ReadColumn(SavedPath, 5);
            Assert.Equal(5m, quantity["A1"]);
            Assert.Equal(9m, quantity["A2"]);
            Assert.Equal(0m, quantity["A3"]);
        }

        // Раньше ячейка стиралась, если в шаблоне не задано, как магазин пишет этот статус.
        [Fact]
        public async Task SyncAvailability_StatusNotInTemplate_KeepsCellAndReportsOnce()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            File.Delete(_sourcePath);
            WriteWorkbook(
                _sourcePath,
                ["Артикул", "Наличие"],
                [
                    ["A1", "Под заказ"],
                    ["A2", "Под заказ"],
                    ["A3", "Нет в наличии"],
                ]
            );
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncAvailability);

            var availability = ReadText(SavedPath, 4);
            Assert.Equal("Є", availability["A1"]);
            Assert.Equal("Є", availability["A2"]);
            Assert.Equal("Немає", availability["A3"]);
            // Название статуса подставлено из строк окна шаблонов, а не «[OnOrder]».
            Assert.DoesNotContain("[", Assert.Single(preview.Seen!.Errors));
        }

        // Колонки «Код товару» и «Ціна продажу» программе знакомы, но магазин файла не узнан: файл не трогаем.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task UnknownShop_FileIsNotProcessedNorSaved(bool withKnownFile)
        {
            var preview = new FakePreview(confirm: true);
            var provider = Build(
                preview,
                shop => shop.UnmappedHeaders = [.. shop.UnmappedHeaders, "Бренд", "Вага", "Колір"]
            );
            var unknown = Path.Combine(_dir, "unknown.xlsx");
            WriteWorkbook(unknown, [HeaderArticle, HeaderPrice, "Щось", "Ще"], [["A1", 100m, null, null]]);
            var files = provider.GetRequiredService<IFileManager>();
            files.TargetPaths.Add(unknown);
            files.SourcePaths.Add(_sourcePath);
            if (withKnownFile)
            {
                File.Delete(_targetPath);
                WriteWorkbook(
                    _targetPath,
                    [HeaderArticle, HeaderPrice, HeaderOldPrice, "Бренд", "Вага", "Колір"],
                    [["A1", 100m]]
                );
                files.TargetPaths.Add(_targetPath);
            }

            await RunAsync(provider, OperationIds.SyncPrices, OperationIds.IncreasePrices);

            Assert.False(File.Exists(Path.Combine(_dir, "unknownNew.xlsx")));
            Assert.Equal(withKnownFile, File.Exists(SavedPath));
            if (withKnownFile)
                Assert.Contains("unknown", Assert.Single(preview.Seen!.Errors));
            else
                Assert.Null(preview.Seen);
        }

        private static readonly string[] StockHeaders =
        [
            HeaderArticle, HeaderPrice, HeaderOldPrice, HeaderAvailability, HeaderQuantity,
        ];

        // Раньше любое незнакомое слово становилось «под заказ», и отсутствующий товар попадал в продажу.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task SyncAvailability_UnknownStatus_KeepsCellAndIsListedAsSkipped(bool fromShop)
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            var shop = provider.GetRequiredService<IShopStorage>().GetShopMapping(ShopName)!;
            shop.AvailabilityMap[ConstAvailability.OnOrder] = "Замовити";
            File.Delete(_sourcePath);
            if (fromShop)
                WriteWorkbook(_sourcePath, StockHeaders, [["A1", null, null, "нету", null]]);
            else
                WriteWorkbook(_sourcePath, ["Артикул", "Наличие"], [["A1", "нету"]]);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncAvailability);

            Assert.Empty(preview.Seen!.Changes);
            var skipped = Assert.Single(preview.Seen.Skipped, s => s.Reason == SkipReason.UnknownAvailability);
            Assert.Equal("A1", skipped.Article);
            Assert.Equal("нету", skipped.Value);
            Assert.Equal(_sourcePath, skipped.FilePath);

            // Запись об источнике попадает и в отчёт рядом с сохранённым файлом.
            using var report = new ExcelPackage(new FileInfo(Assert.Single(Directory.GetFiles(_dir, "*report*"))));
            Assert.Contains(report.Workbook.Worksheets.SelectMany(s => s.Cells), c => c.Text == "нету");
        }

        [Fact]
        public async Task SyncQuantity_Negative_IsNotTransferred()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, StockHeaders, [["A1", null, null, null, -5m], ["A2", null, null, null, 7m]]);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncQuantities);

            Assert.Equal(5m, ReadColumn(SavedPath, 5)["A1"]);
            Assert.Equal(7m, ReadColumn(SavedPath, 5)["A2"]);
            Assert.Single(preview.Seen!.Skipped, s => s.Reason == SkipReason.BadSourceNumber && s.Article == "A1");
        }

        [Fact]
        public async Task SyncPrices_Negative_IsNotTransferred()
        {
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", -5m], ["A2", 7m]]);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(100m, ReadColumn(SavedPath, 2)["A1"]);
            Assert.Equal(7m, ReadColumn(SavedPath, 2)["A2"]);
            Assert.Single(preview.Seen!.Skipped, s => s.Reason == SkipReason.BadSourceNumber && s.Article == "A1");
        }

        // «1,200» текстом раньше читалось как 1.2; настоящее число 1.234 неоднозначным не считается.
        [Fact]
        public async Task SyncPrices_AmbiguousText_IsNotTransferred()
        {
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", "1,200"], ["A2", 1.234]]);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(100m, ReadColumn(SavedPath, 2)["A1"]);
            Assert.Equal(1.23m, ReadColumn(SavedPath, 2)["A2"]);
            Assert.Single(preview.Seen!.Skipped, s => s.Reason == SkipReason.BadSourceNumber && s.Value == "1,200");
        }

        // Раньше файл сохранялся без предпросмотра.
        [Fact]
        public async Task PreviewCannotBePrepared_NothingSaved()
        {
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider);
            var files = provider.GetRequiredService<IFileManager>();
            files.OpenFiles();
            var target = Assert.Single(provider.GetRequiredService<IFileStorage>().Target);
            target.SheetList.First().MappedHeaders![ConstColumn.Discount] = 99999; // такой колонки в Excel нет

            await Assert.ThrowsAsync<AppException>(() =>
                provider.GetRequiredService<IOperationTaskFactory>().ExecuteOperations([OperationIds.SyncPrices])
            );
            files.ClearAfterComplete();

            Assert.Null(preview.Seen);
            Assert.False(File.Exists(SavedPath));
        }

        [Fact]
        public async Task Overwrite_KeepsPreviousVersionAsBackup()
        {
            var provider = Build();
            provider.GetRequiredService<IAppSettings>().CreateNewFileWhileSave = false;
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", 120m]]);
            await RunAsync(provider, OperationIds.SyncPrices);
            // Без изменений файл не пишется, и копия остаётся от последнего сохранения.
            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(120m, ReadColumn(_targetPath, 2)["A1"]);
            Assert.Empty(Directory.GetFiles(_dir, "*.tmp*"));
            var backup = Path.Combine(_dir, "backup.xlsx");
            File.Copy(_targetPath + ".bak", backup);
            // Второй запуск заменил копию: она всегда от последнего сохранения.
            Assert.Equal(110m, ReadColumn(backup, 2)["A1"]);
        }

        // Файл открыт в Excel: после закрытия и «Повторить» он сохраняется, лишних файлов не остаётся.
        [Fact]
        public async Task Overwrite_FileIsBusy_RetrySaves()
        {
            var busy = File.Open(_targetPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var dialogs = new ReleasingDialogs(busy);
            var provider = Build(dialogs: dialogs);
            provider.GetRequiredService<IAppSettings>().CreateNewFileWhileSave = false;
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.True(dialogs.Asked);
            Assert.Equal(110m, ReadColumn(_targetPath, 2)["A1"]);
            Assert.Empty(Directory.GetFiles(_dir, "*.tmp*"));
        }

        private void MergePrices()
        {
            using var package = new ExcelPackage(new FileInfo(_targetPath));
            package.Workbook.Worksheets.First().Cells["B2:B3"].Merge = true;
            package.Save();
        }

        // Значение объединения задаёт первая строка, остальные — не ошибка, даже если в источнике у них другая цена.
        [Fact]
        public async Task MergedPrice_FirstRowIsUsed_OthersAreNotReported()
        {
            MergePrices();
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            var prices = ReadColumn(SavedPath, 2);
            Assert.Equal(110m, prices["A1"]);
            Assert.NotEqual(180m, prices["A2"]);
            Assert.DoesNotContain(preview.Seen!.Skipped, s => s.Article == "A2");
        }

        [Fact]
        public async Task MergedPrice_MarkupIsAppliedOnce()
        {
            MergePrices();
            var provider = Build(null, shop => shop.OldPrice = null);
            AddPaths(provider, withSource: false);
            provider.GetRequiredService<ProductProcessingOptions>().PriceIncreaseMultiplier = 1.5m;

            await RunAsync(provider, OperationIds.IncreasePrices);

            Assert.Equal(150m, ReadColumn(SavedPath, 2)["A1"]);
        }

        // Наценка первой строки не должна случиться раньше переноса цены второй: иначе одинаковые цены
        // объединённых строк выглядели бы разными и вторая попала бы в отчёт.
        [Fact]
        public async Task MergedPrice_SyncAndMarkup_SamePriceIsNotSkipped()
        {
            MergePrices();
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", 110m], ["A2", 110m]]);
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview, shop => shop.OldPrice = null);
            AddPaths(provider);
            provider.GetRequiredService<ProductProcessingOptions>().PriceIncreaseMultiplier = 1.5m;

            await RunAsync(provider, OperationIds.SyncPrices, OperationIds.IncreasePrices);

            Assert.Equal(165m, ReadColumn(SavedPath, 2)["A1"]);
            Assert.DoesNotContain(preview.Seen!.Skipped, s => s.Article == "A2");
        }

        // Ради этого всё и сделано: новая операция работает на общем проходе без правок в других местах.
        [Fact]
        public async Task CustomOperation_WorksWithinPass_AndItsFailureDoesNotStopOthers()
        {
            var preview = new FakePreview(confirm: true);
            var provider = Build(
                preview,
                register: services =>
                    services.AddOperation<FailingOperation>(new(FailingOperation.Id, "MainWindow.FindMissing"))
            );
            AddPaths(provider);

            await RunAsync(provider, FailingOperation.Id, OperationIds.SyncPrices);

            Assert.Equal(1m, ReadColumn(SavedPath, 3)["A1"]);
            Assert.Null(ReadColumn(SavedPath, 3)["A2"]);
            Assert.Equal(180m, ReadColumn(SavedPath, 2)["A2"]);
            Assert.Equal("[shop.xlsx] boom", Assert.Single(preview.Seen!.Errors));
        }

        [Fact]
        public async Task HardDependency_NotSelected_StopsRunWithBothTitles()
        {
            var preview = new FakePreview(confirm: true);
            var provider = Build(
                preview,
                register: services =>
                    services.AddOperation<FailingOperation>(
                        new(FailingOperation.Id, "MainWindow.FindMissing") { DependsOn = [OperationIds.SyncPrices] }
                    )
            );
            AddPaths(provider);

            var error = await Assert.ThrowsAsync<Core.Exceptions.AppException>(() => RunAsync(provider, FailingOperation.Id));

            var localization = provider.GetRequiredService<ILocalizationService>();
            Assert.Contains(localization.GetString("MainWindow", "FindMissing"), error.Message);
            Assert.Contains(localization.GetString("MainWindow", "SyncPrice"), error.Message);
            Assert.Null(preview.Seen);
        }

        /// <summary>Пишет 1 в «старую цену» первой строки, на второй падает.</summary>
        private sealed class FailingOperation : ISyncOperation
        {
            public const string Id = "Failing";

            public List<string> Errors { get; } = [];

            public Action<RowContext>? OpenSheet(SheetContext sheet) =>
                row =>
                {
                    if (row.Number > 2)
                        throw new InvalidOperationException("boom");
                    sheet.Page.WriteCell(row.Number, sheet.Column(ConstColumn.PriceOld), 1m);
                };
        }

        [Fact]
        public async Task RepeatedPrice_UserChoosesWhichToUse()
        {
            // A1 — меньшая, A2 — большая и так же для всех остальных: об A3 уже не спрашиваем.
            var questions = new TestQuestionDialog((0, false), (1, true));
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithRepeatedPrices(questions, preview);

            await RunAsync(provider, OperationIds.SyncPrices);

            // A1 стоит в файле дважды, но вопрос о нём один; о «нет в файле» не спрашиваем вовсе.
            Assert.Equal(2, questions.Asked.Count);
            Assert.Contains("A1", questions.Asked[0].Text);
            Assert.Contains("90; 100; 110", questions.Asked[0].Text);
            Assert.Contains("A2", questions.Asked[1].Text);
            Assert.True(questions.Asked[0].CanApplyToAll);
            // У каждого варианта видно, какая это цена и откуда она: меньшая, большая, первая.
            Assert.Equal(3, questions.Asked[0].Options.Length);
            var expected = new[] { ("90", "6"), ("110", "2"), ("110", "2") };
            foreach (var (option, (price, row)) in questions.Asked[0].Options.Zip(expected))
            {
                Assert.Contains($" {price} — {Path.GetFileName(_sourcePath)}", option);
                Assert.EndsWith($" {row}", option);
            }

            var prices = ReadColumn(SavedPath, 2);
            Assert.Equal((90m, 180m, 300m), (prices["A1"], prices["A2"], prices["A3"]));

            // В «Пропущено» — цены, которые не взяты, в том числе первая.
            var skipped = preview.Seen!.Skipped.Where(s => s.Reason == SkipReason.DuplicateArticle && s.Article != "нет в файле");
            Assert.Equal([("A1", 2), ("A1", 9), ("A2", 7), ("A3", 4)], skipped.Select(s => (s.Article!, s.Row)).Order());
        }

        [Fact]
        public async Task RepeatedPrice_FirstCanBeKeptForAll()
        {
            var questions = new TestQuestionDialog((2, true));
            var provider = BuildWithRepeatedPrices(questions, new FakePreview(confirm: true));

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Single(questions.Asked);
            var prices = ReadColumn(SavedPath, 2);
            Assert.Equal((110m, 180m, 250m), (prices["A1"], prices["A2"], prices["A3"]));
        }

        [Fact]
        public async Task Question_Cancelled_StopsRunAndSavesNothing()
        {
            var questions = new TestQuestionDialog((0, false), null);
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithRepeatedPrices(questions, preview);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(2, questions.Asked.Count);
            Assert.Null(preview.Seen);
            Assert.False(File.Exists(SavedPath));
        }

        private ServiceProvider BuildWithRepeatedPrices(TestQuestionDialog questions, FakePreview preview)
        {
            File.Delete(_targetPath);
            WriteWorkbook(
                _targetPath,
                [HeaderArticle, HeaderPrice, HeaderOldPrice],
                [["A1", 1m, null], ["A2", 1m, null], ["A3", 1m, null], ["A1", 1m, null]]
            );
            File.Delete(_sourcePath);
            WriteWorkbook(
                _sourcePath,
                ["Артикул", "Цена"],
                [
                    ["A1", 110m],
                    ["A2", 180m],
                    ["A3", 250m],
                    ["нет в файле", 1m],
                    ["A1", 90m],
                    ["A2", 170m],
                    ["A3", 300m],
                    ["A1", 100m],
                    ["нет в файле", 2m],
                ]
            );
            var provider = Build(
                preview,
                shop => shop.OldPrice = null,
                register: services => services.AddSingleton<IQuestionDialog>(questions)
            );
            AddPaths(provider);
            return provider;
        }

        // Листы без товаров (инструкция, справочник) не мешают узнать магазин.
        [Fact]
        public void Shop_IsDetectedDespiteExtraSheets()
        {
            var provider = Build();
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                package.Workbook.Worksheets.Add("Info1").Cells[1, 1].Value = "Інструкція";
                package.Workbook.Worksheets.Add("Info2").Cells[1, 1].Value = "Довідник";
                package.Save();
            }

            var file = provider.GetRequiredService<Core.Interfaces.Excel.IExcelFileFactory>().Create(_targetPath);
            Assert.Equal(ShopName, file.ShopName);
            (file as IDisposable)?.Dispose();
        }

        /// <summary>Артикул (колонка 1) → текст колонки <paramref name="column"/>.</summary>
        private const string HeaderDiscountFrom = "Дата початку знижки";

        private ServiceProvider BuildWithDates(IRunPreviewService preview, string? format, object sourceDate)
        {
            File.Delete(_targetPath);
            File.Delete(_sourcePath);
            string[] headers = [HeaderArticle, HeaderPrice, HeaderOldPrice, HeaderDiscountFrom];
            WriteWorkbook(_targetPath, headers, [["A1", 100m, null, "старое"]]);
            WriteWorkbook(_sourcePath, headers, [["A1", 100m, null, sourceDate]]);
            var provider = Build(
                preview,
                shop =>
                {
                    shop.UnmappedHeaders = [.. headers];
                    shop.DiscountDateStart = HeaderDiscountFrom;
                    shop.DataFormat = format;
                }
            );
            AddPaths(provider);
            return provider;
        }

        // Разделители берутся из формата магазина, а не из языка программы: «05/03/2026», а не «05.03.2026».
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task SyncDiscountDate_WritesDateInShopFormat(bool realDate)
        {
            object source = realDate ? new DateTime(2026, 3, 5) : "05/03/2026";
            var provider = BuildWithDates(new FakePreview(confirm: true), "dd/MM/yyyy", source);
            var culture = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = new("ru-RU");
            try
            {
                await RunAsync(provider, OperationIds.SyncDiscountDate);
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = culture;
            }

            Assert.Equal("05/03/2026", ReadText(SavedPath, 4)["A1"]);
        }

        [Fact]
        public async Task SyncDiscountDate_WithoutFormat_KeepsCellAndReportsError()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithDates(preview, null, new DateTime(2026, 3, 5));

            await RunAsync(provider, OperationIds.SyncDiscountDate);

            Assert.Empty(preview.Seen!.Changes);
            Assert.Single(preview.Seen.Errors);
        }

        // На дополнительном листе есть дата, но нет артикула: раньше запуск кончался ошибкой «Column out of range».
        [Fact]
        public async Task SyncDiscountDate_SheetWithoutArticle_IsIgnored()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithDates(preview, "dd.MM.yyyy", new DateTime(2026, 3, 5));
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                var sheet = package.Workbook.Worksheets.Add("Extra");
                sheet.Cells[1, 1].Value = HeaderDiscountFrom;
                sheet.Cells[2, 1].Value = "x";
                package.Save();
            }

            await RunAsync(provider, OperationIds.SyncDiscountDate);

            Assert.Empty(preview.Seen!.Errors);
            Assert.Single(preview.Seen.Changes);
        }

        [Fact]
        public async Task SyncDiscountDate_UnreadableDate_IsListedAsSkipped()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithDates(preview, "dd/MM/yyyy", "завтра");

            await RunAsync(provider, OperationIds.SyncDiscountDate);

            Assert.Empty(preview.Seen!.Changes);
            var skipped = Assert.Single(preview.Seen!.Skipped, s => s.Reason == SkipReason.BadSourceDate);
            Assert.Equal("завтра", skipped.Value);
        }

        // Раньше каждый лист давал ошибку, а файл всё равно сохранялся.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task BrokenLinksDatabase_StopsRun(bool withSource)
        {
            var provider = Build();
            AddPaths(provider, withSource);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            await File.WriteAllTextAsync(
                Path.Combine(_paths.AppStorageRootPath, "Products.db"),
                "broken",
                TestContext.Current.CancellationToken
            );

            await Assert.ThrowsAsync<AppException>(() => RunAsync(provider, OperationIds.SyncPrices));

            Assert.False(File.Exists(SavedPath));
        }

        [Fact]
        public async Task HeaderWithSpaces_IsFound()
        {
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                package.Workbook.Worksheets.First().Cells[1, 2].Value = $" {HeaderPrice} ";
                package.Save();
            }
            var provider = Build();
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(110m, ReadColumn(SavedPath, 2)["A1"]);
        }

        [Fact]
        public async Task RepeatedArticle_FirstValueIsUsedAndOthersAreListed()
        {
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", 110m], ["A1", 120m], ["A2", 180m], ["A2", 180m]]);
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(110m, ReadColumn(SavedPath, 2)["A1"]);
            var skipped = Assert.Single(preview.Seen!.Skipped, s => s.Reason == SkipReason.DuplicateArticle);
            Assert.Equal(("A1", 3), (skipped.Article, skipped.Row));
        }

        [Fact]
        public async Task FoundArticleWithoutPrice_IsListed()
        {
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", 110m], ["A2", null]]);
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            var skipped = Assert.Single(preview.Seen!.Skipped, s => s.Reason == SkipReason.NoValueInSource);
            Assert.Equal("A2", skipped.Article);
        }

        // Нет самой колонки — одно сообщение, а не строка на каждый товар.
        [Fact]
        public async Task SourceWithoutNeededColumn_IsReportedOnce()
        {
            _ = typeof(global::Ui.App); // строки окон лежат в сборке Ui
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncQuantities);

            Assert.DoesNotContain(preview.Seen!.Skipped, s => s.Reason == SkipReason.NoValueInSource);
            Assert.Single(preview.Seen.Errors);
        }

        [Fact]
        public async Task PriceList_InformalHeadersAndNumbers_AreRead()
        {
            File.Delete(_sourcePath);
            WriteWorkbook(
                _sourcePath,
                ["АРТИКУЛ:", "Цена,\nгрн", "Остаток"],
                [["A1", "1 200,50 грн", 7m], ["A2", "1 300", "3 шт"], ["A3", "$30", 1m]]
            );
            var provider = BuildWithStock(new FakePreview(confirm: true), outOfStock: "Немає");
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices, OperationIds.SyncQuantities);

            var prices = ReadColumn(SavedPath, 2);
            Assert.Equal(1200.5m, prices["A1"]);
            Assert.Equal(1300m, prices["A2"]);
            Assert.Equal(50m, prices["A3"]); // другая валюта — не та цена
            var quantities = ReadColumn(SavedPath, 5);
            Assert.Equal(7m, quantities["A1"]);
            Assert.Equal(3m, quantities["A2"]);
        }

        [Fact]
        public async Task PriceList_SeveralProductsInRow_AreRead()
        {
            File.Delete(_sourcePath);
            WriteWorkbook(
                _sourcePath,
                ["Артикул", "Артикул", "Количество", "Количество"],
                [["A1", "A2", 7m, 2m]]
            );
            var provider = BuildWithStock(new FakePreview(confirm: true), outOfStock: "Немає");
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncQuantities);

            var quantities = ReadColumn(SavedPath, 5);
            Assert.Equal(7m, quantities["A1"]);
            Assert.Equal(2m, quantities["A2"]);
        }

        // Без заголовков, цена объединена, со сдвигом колонок и двумя товарами в строке; второй лист — по своим правилам.
        private void WriteMarkedPriceList(int extraRows = 0)
        {
            File.Delete(_sourcePath);
            using var package = new ExcelPackage();
            var sheet = package.Workbook.Worksheets.Add("Основной");
            sheet.Cells["A1"].Value = "A1";
            sheet.Cells["D1"].Value = 111m;
            sheet.Cells["D1:E1"].Merge = true;
            for (var i = 0; i < extraRows; i++)
                sheet.Cells[2 + i, 1].Value = "новый";
            var row = 2 + extraRows;
            sheet.Cells[row, 3].Value = "A2";
            sheet.Cells[row, 5].Value = 222m;
            sheet.Cells[row, 7].Value = "A3";
            sheet.Cells[row, 8].Value = 333m;
            package.Workbook.Worksheets.Add("Другой").Cells["G57"].Value = "A1";
            package.SaveAs(new FileInfo(_sourcePath));
        }

        private List<SheetGrid> ReadGrids(IServiceProvider provider) =>
            [.. provider.GetRequiredService<Core.Interfaces.Excel.IFileDetailsReader>().Read(_sourcePath).Sheets.Select(s => s.ToGrid())];

        private static PriceListLayout MarkedLayout() =>
            new()
            {
                Sheets =
                [
                    new SheetLayout
                    {
                        Sheet = "Основной",
                        Blocks =
                        [
                            new LayoutBlock { StartRow = 1, Pairs = [new ColumnPair { Article = 1, Price = 4 }] },
                            new LayoutBlock
                            {
                                StartRow = 2,
                                Pairs = [new ColumnPair { Article = 3, Price = 5 }, new ColumnPair { Article = 7, Price = 8 }],
                            },
                        ],
                    },
                ],
            };

        [Fact]
        public async Task MarkedPriceList_IsReadByMarks()
        {
            WriteMarkedPriceList();
            var provider = Build();
            provider.GetRequiredService<PriceListLayouts>().Save("price.xlsx", MarkedLayout(), ReadGrids(provider));
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            var prices = ReadColumn(SavedPath, 2);
            Assert.Equal((111m, 222m, 333m), (prices["A1"], prices["A2"], prices["A3"]));
        }

        // Строки сдвинулись: по старой разметке часть товаров потерялась бы, и их сняли бы с наличия.
        [Fact]
        public async Task MarkedPriceList_WithMovedRows_StopsRun()
        {
            var layout = MarkedLayout();
            WriteMarkedPriceList();
            var provider = Build();
            provider.GetRequiredService<PriceListLayouts>().Save("price.xlsx", layout, ReadGrids(provider));
            WriteMarkedPriceList(extraRows: 1);
            AddPaths(provider);

            var error = await Assert.ThrowsAsync<AppException>(() => RunAsync(provider, OperationIds.SyncPrices));

            Assert.Contains("price.xlsx", error.Message);
            Assert.False(File.Exists(SavedPath));
        }

        // Раньше цена второго блока бралась из колонки, где она была в первом.
        [Fact]
        public async Task PriceList_NextBlockWithoutPrice_DoesNotUsePreviousColumn()
        {
            File.Delete(_sourcePath);
            WriteWorkbook(
                _sourcePath,
                ["Артикул", "Цена"],
                [["A1", 110m], ["Артикул", "Вес"], ["A2", 7m]]
            );
            var provider = Build();
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            var prices = ReadColumn(SavedPath, 2);
            Assert.Equal(110m, prices["A1"]);
            Assert.Equal(200m, prices["A2"]);
        }

        // Раньше колонка с двумя заголовками становилась и артикулом, и наличием, и чтение прайс-листа падало.
        [Theory]
        [InlineData("Артикул", "Наличие")]
        [InlineData("Наличие", "Артикул")]
        public async Task PriceList_TwoHeadersInArticleColumn_ReadsArticles(string first, string second)
        {
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, [first, "Цена"], [[second, null], ["A1", 110m], ["A2", 220m]]);
            var provider = Build();
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            var prices = ReadColumn(SavedPath, 2);
            Assert.Equal(110m, prices["A1"]);
            Assert.Equal(220m, prices["A2"]);
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public async Task BlankArticle_IsNotProduct(string blank)
        {
            File.Delete(_targetPath);
            File.Delete(_sourcePath);
            WriteWorkbook(_targetPath, [HeaderArticle, HeaderPrice, HeaderOldPrice], [["A1", 100m, null], [blank, 200m, null]]);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", 110m], [blank, 999m]]);
            var provider = Build();
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            var prices = ReadColumn(SavedPath, 2);
            Assert.Equal(110m, prices["A1"]);
            Assert.Equal(200m, prices[blank]);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("Нет такой колонки")]
        public async Task TargetWithoutNeededColumn_IsReported(string? templateHeader)
        {
            _ = typeof(global::Ui.App); // строки окон лежат в сборке Ui
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview, shop => shop.Price = templateHeader);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            var error = Assert.Single(preview.Seen!.Errors);
            Assert.Contains("shop.xlsx", error);
            if (templateHeader != null)
                Assert.Contains(templateHeader, error);
        }

        [Fact]
        public async Task DiscountFromPriceList_IsReported()
        {
            _ = typeof(global::Ui.App);
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview, shop => shop.Discount = HeaderOldPrice);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncDiscounts);

            Assert.Single(preview.Seen!.Errors);
        }

        // Ни один артикул не совпал: без сообщения это выглядело бы как успешный запуск.
        [Fact]
        public async Task NoArticleFound_IsReported()
        {
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["X1", 110m]]);
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Contains("shop.xlsx", Assert.Single(preview.Seen!.Errors));
        }

        // 14,5 × 1,5 = 21,75 → 22. Округление до наценки дало бы 15 × 1,5 → 23.
        [Fact]
        public async Task IncreasePrices_RoundsOnlyResult()
        {
            File.Delete(_targetPath);
            WriteWorkbook(_targetPath, [HeaderArticle, HeaderPrice, HeaderOldPrice], [["A1", 14.5m, null]]);
            var provider = Build();
            AddPaths(provider, withSource: false);
            var options = provider.GetRequiredService<ProductProcessingOptions>();
            options.PriceIncreaseMultiplier = 1.5m;

            await RunAsync(provider, OperationIds.IncreasePrices, OperationIds.RoundPrices);

            Assert.Equal(22m, ReadColumn(SavedPath, 3)["A1"]);
        }

        // То же при переносе: в «Цену» идёт целое 15, но наценка считается от 14,5.
        [Fact]
        public async Task SyncThenIncrease_RoundsOnlyResult()
        {
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", 14.5m]]);
            var provider = Build();
            AddPaths(provider);
            var options = provider.GetRequiredService<ProductProcessingOptions>();
            options.PriceIncreaseMultiplier = 1.5m;

            await RunAsync(provider, OperationIds.RoundPrices, OperationIds.SyncPrices, OperationIds.IncreasePrices);

            Assert.Equal((15m, 22m), (ReadColumn(SavedPath, 2)["A1"], ReadColumn(SavedPath, 3)["A1"]));
        }

        // 10,5 × 1,5 = 15,75 → 16 у обеих строк: цена у них общая. От округлённой 11 вторая получила бы 17.
        [Fact]
        public async Task MergedPrice_SyncThenIncrease_RoundsOnlyResult()
        {
            MergePrices();
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", 10.5m], ["A2", 10.5m]]);
            var provider = Build();
            AddPaths(provider);
            provider.GetRequiredService<ProductProcessingOptions>().PriceIncreaseMultiplier = 1.5m;

            await RunAsync(provider, OperationIds.SyncPrices, OperationIds.IncreasePrices, OperationIds.RoundPrices);

            Assert.Equal(11m, ReadColumn(SavedPath, 2)["A1"]);
            var oldPrices = ReadColumn(SavedPath, 3);
            Assert.Equal((16m, 16m), (oldPrices["A1"], oldPrices["A2"]));
        }

        // Промежуточную цену с копейками пользователь видеть не должен: ячейка меняется один раз или совсем не меняется.
        [Theory]
        [InlineData(110.4, 110, "FFFFFF00", false)]
        [InlineData(100.4, 100, "", false)]
        [InlineData(110.4, 110, "FFFFFF00", true)]
        [InlineData(100.4, 100, "FFFFFF00", true)] // Формула заменена числом — это тоже изменение.
        public async Task RoundPrices_CellLooksChangedOnce(double source, double expected, string color, bool isFormula)
        {
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                if (isFormula)
                    package.Workbook.Worksheets.First().Cells["B2"].Formula = "50*2";
                package.Workbook.Calculate();
                package.Save();
            }
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", (decimal)source], ["A2", 180m]]);
            var provider = Build();
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices, OperationIds.RoundPrices);

            using var saved = new ExcelPackage(new FileInfo(SavedPath));
            var cell = saved.Workbook.Worksheets.First().Cells["B2"];
            Assert.Equal((expected, color), (Convert.ToDouble(cell.Value), cell.Style.Fill.BackgroundColor.Rgb ?? ""));
        }

        // Наценка пишет только в «Старую цену»: «Цену», которую никто не менял, округлять нельзя.
        [Fact]
        public async Task RoundPrices_KeepsPricesOtherTasksDidNotWrite()
        {
            File.Delete(_targetPath);
            WriteWorkbook(_targetPath, [HeaderArticle, HeaderPrice, HeaderOldPrice], [["A1", 14.5m, null]]);
            var provider = Build();
            AddPaths(provider, withSource: false);
            provider.GetRequiredService<ProductProcessingOptions>().PriceIncreaseMultiplier = 1.5m;

            await RunAsync(provider, OperationIds.IncreasePrices, OperationIds.RoundPrices);

            Assert.Equal((14.5m, 22m), (ReadColumn(SavedPath, 2)["A1"], ReadColumn(SavedPath, 3)["A1"]));
        }

        [Fact]
        public async Task SkippedOperation_DoesNotRun()
        {
            var provider = Build(
                register: services =>
                    services.AddOperation<FailingOperation>(
                        new(FailingOperation.Id, "MainWindow.FindMissing") { SkipWhen = [OperationIds.SyncPrices] }
                    )
            );
            AddPaths(provider);

            await RunAsync(provider, FailingOperation.Id, OperationIds.SyncPrices);

            // FailingOperation записала бы сюда 1.
            Assert.Null(ReadColumn(SavedPath, 3)["A1"]);
            Assert.Equal(110m, ReadColumn(SavedPath, 2)["A1"]);
        }

        // Формулы программа не пересчитывает: до пересохранения в Excel в них прежний результат.
        [Theory]
        [InlineData(110, 1)]
        [InlineData(100, 0)] // Цена прежняя — файл не меняется, предупреждать не о чем.
        public async Task Formula_InChangedFile_IsWarnedAboutOncePerSheet(int newPrice, int expected)
        {
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                var sheet = package.Workbook.Worksheets.First();
                sheet.Cells[1, 4].Value = "Со скидкой";
                sheet.Cells["D2:D4"].Formula = "B2*0.9";
                package.Save();
            }
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", (decimal)newPrice]]);
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(expected, preview.Seen!.Warnings.Count);
            if (expected == 0)
                return;
            var warning = preview.Seen.Warnings[0];
            Assert.Equal(("A1", "Со скидкой", "D2: =B2*0.9"), (warning.Article, warning.Column, warning.Value));
            Assert.Equal(SkipReason.FormulaNotRecalculated, warning.Reason);
        }

        // Раньше после создания шаблона запуск молча завершался.
        [Fact]
        public async Task TemplateCreatedDuringRun_RunContinues()
        {
            var provider = Build(configure: shop => shop.UnmappedHeaders = ["Другой магазин"]);
            AddPaths(provider);
            var prompt = new TemplatePrompt(provider.GetRequiredService<IShopStorage>());
            var options = provider.GetRequiredService<ProductProcessingOptions>();
            var main = new global::Ui.ModelView.View.MainViewModel(
                provider.GetRequiredService<IFileManager>(),
                provider.GetRequiredService<IOperationTaskFactory>(),
                null!,
                null!,
                provider.GetRequiredService<ILocalizationService>(),
                provider.GetRequiredService<IDialogService>(),
                null!,
                new NullLogger(),
                TestTasks.Create(options),
                new global::Ui.AppConfigs.SessionStateStore(_paths, new NullLogger()),
                provider.GetRequiredService<IFileStorage>(),
                prompt,
                prompt
            );
            main.Tasks.Check(OperationIds.SyncPrices);

            await main.ExecuteTasks();

            Assert.Equal(110m, ReadColumn(SavedPath, 2)["A1"]);
        }

        // Пользователь по вопросу программы создаёт шаблон и указывает в нём колонки.
        private sealed class TemplatePrompt(IShopStorage shops)
            : global::Ui.Interfaces.IUnknownShopPrompt,
                global::Ui.Interfaces.IPriceListPrompt
        {
            public Task CheckPathsAsync(IReadOnlyCollection<string> paths) => Task.CompletedTask;

            public Task<bool> CheckFilesAsync(IEnumerable<Core.Interfaces.Excel.IExcelFile> files)
            {
                Assert.All(files, f => Assert.Equal("", f.ShopName));
                shops.AddShop(
                    new ShopTemplate
                    {
                        Name = "NEWSHOP",
                        UnmappedHeaders = [HeaderArticle, HeaderPrice, HeaderOldPrice],
                        Article = HeaderArticle,
                        Price = HeaderPrice,
                    }
                );
                return Task.FromResult(true);
            }

            public Task<bool> ChooseShopsAsync(
                IEnumerable<Core.Interfaces.Excel.IExcelFile> targets,
                IEnumerable<Core.Interfaces.Excel.IExcelFile> sources
            ) => Task.FromResult(true);

            public Task<bool> CheckAsync(IEnumerable<Core.Interfaces.Excel.IExcelFile> sources) => Task.FromResult(true);
        }

        [Fact]
        public async Task UnchangedFile_IsNotSaved()
        {
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A1", 100m], ["A2", 200m]]);
            var provider = Build(new FakePreview(confirm: true));
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.False(File.Exists(SavedPath));
            // Пропущенное (A3) в отчёте всё равно видно — рядом с исходным файлом.
            Assert.Single(Directory.GetFiles(_dir, "shop report *.xlsx"));
        }

        // Розовая заливка — тоже изменение, хотя значения прежние.
        [Fact]
        public async Task HighlightedFile_IsSaved()
        {
            var provider = Build(new FakePreview(confirm: true));
            AddPaths(provider);

            await RunAsync(provider, OperationIds.FindMissingProducts);

            Assert.True(File.Exists(SavedPath));
        }

        [Fact]
        public async Task SourceFile_IsNeverWritten()
        {
            var provider = Build();
            provider.GetRequiredService<IAppSettings>().CreateNewFileWhileSave = false;
            AddPaths(provider);
            var before = File.ReadAllBytes(_sourcePath);

            await RunAsync(provider, OperationIds.SyncPrices, OperationIds.FindMissingProducts);

            Assert.Equal(before, File.ReadAllBytes(_sourcePath));
            Assert.False(File.Exists(_sourcePath + ".bak"));
        }

        [Fact]
        public async Task NewFile_DoesNotOverwriteExistingOne()
        {
            File.WriteAllText(SavedPath, "чужой файл");
            var provider = Build();
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal("чужой файл", File.ReadAllText(SavedPath));
            Assert.Equal(110m, ReadColumn(Path.Combine(_dir, "shopNew (2).xlsx"), 2)["A1"]);
        }

        // Плохая цена и незнакомый статус не мешают, когда переносится только количество.
        [Fact]
        public async Task OnlyFieldsOfSelectedOperations_AreRead()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена", "Наличие", "Количество"], [["A1", "дорого", "непонятно", 7m]]);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncQuantities);

            Assert.Equal((100m, 7m), (ReadColumn(SavedPath, 2)["A1"], ReadColumn(SavedPath, 5)["A1"]));
            Assert.All(preview.Seen!.Skipped, s => Assert.Equal(SkipReason.NotFoundInSource, s.Reason));
        }

        [Fact]
        public async Task NumericStatus_StaysNumber()
        {
            var provider = BuildWithStock(new FakePreview(confirm: true), outOfStock: "0");
            File.Delete(_targetPath);
            WriteWorkbook(
                _targetPath,
                [HeaderArticle, HeaderPrice, HeaderOldPrice, HeaderAvailability, HeaderQuantity],
                [["A1", 100m, null, 1, 5m], ["A3", 50m, null, 1, 5m]]
            );
            AddPaths(provider);

            await RunAsync(provider, OperationIds.ZeroMissingStock);

            using var package = new ExcelPackage(new FileInfo(SavedPath));
            Assert.Equal(0d, Assert.IsType<double>(package.Workbook.Worksheets.First().Cells[3, 4].Value));
        }

        // Пустая строка с заливкой над заголовками в Excel не видна как содержимое.
        [Fact]
        public async Task EmptyStyledRowAboveHeaders_IsIgnored()
        {
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                var sheet = package.Workbook.Worksheets.First();
                sheet.InsertRow(1, 1);
                sheet.Cells[1, 1].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                sheet.Cells[1, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Red);
                package.Save();
            }
            var provider = Build();
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            using var saved = new ExcelPackage(new FileInfo(SavedPath));
            Assert.Equal(110d, saved.Workbook.Worksheets.First().Cells[3, 2].Value);
        }

        [Fact]
        public async Task SourceWithoutProducts_IsReported()
        {
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Код", "Сумма"], [["A1", 110m]]);
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Contains("price.xlsx", Assert.Single(preview.Seen!.Errors));
        }

        // Общая ячейка двух товаров: отсутствие первого не должно снимать с продажи второй.
        [Fact]
        public async Task ZeroMissingStock_CellSharedWithFoundArticle_IsKept()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                package.Workbook.Worksheets.First().Cells["E2:E3"].Merge = true;
                package.Save();
            }
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["A2", 180m]]);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.ZeroMissingStock);

            Assert.Equal(5m, ReadColumn(SavedPath, 5)["A1"]);
            Assert.Equal(0m, ReadColumn(SavedPath, 5)["A3"]);
        }

        private const string HeaderDiscount = "Знижка";
        private const string HeaderDiscountTo = "Кінець знижки";

        private static readonly string[] DiscountHeaders =
        [
            HeaderArticle,
            HeaderPrice,
            HeaderOldPrice,
            HeaderDiscount,
            HeaderDiscountFrom,
            HeaderDiscountTo,
        ];

        private ServiceProvider BuildWithDiscounts(
            IRunPreviewService preview,
            object?[][] target,
            object?[][] source,
            string? dateFormat = "dd.MM.yyyy"
        )
        {
            File.Delete(_targetPath);
            File.Delete(_sourcePath);
            WriteWorkbook(_targetPath, DiscountHeaders, target);
            WriteWorkbook(_sourcePath, DiscountHeaders, source);
            var provider = Build(
                preview,
                shop =>
                {
                    shop.UnmappedHeaders = [.. DiscountHeaders];
                    shop.Discount = HeaderDiscount;
                    shop.DiscountDateStart = HeaderDiscountFrom;
                    shop.DiscountDateEnd = HeaderDiscountTo;
                    shop.DataFormat = dateFormat;
                }
            );
            AddPaths(provider);
            return provider;
        }

        private static void FormatDiscountAsPercent(string path)
        {
            using var package = new ExcelPackage(new FileInfo(path));
            package.Workbook.Worksheets.First().Column(4).Style.Numberformat.Format = "0%";
            package.Workbook.Worksheets.First().Cells["D2:D4"].Style.Numberformat.Format = "0%";
            package.Save();
        }

        // Раньше 15% в процентном формате (0.15) переносилось как 0. Пишется всегда число, даже вместо текста «10%».
        [Theory]
        [InlineData(false, 15)]
        [InlineData(true, 0.15)]
        public async Task SyncDiscount_PercentCells_AreUnderstood(bool targetIsPercent, double expected)
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithDiscounts(
                preview,
                [["A1", 100m, null, 0m], ["A2", 100m, null, "10%"], ["A3", 100m, null, 0m]],
                [["A1", 100m, null, 0.15], ["A2", 100m, null, "15%"], ["A3", 100m, null, "15"]]
            );
            FormatDiscountAsPercent(_sourcePath);
            if (targetIsPercent)
                FormatDiscountAsPercent(_targetPath);

            await RunAsync(provider, OperationIds.SyncDiscounts);

            Assert.All(ReadColumn(SavedPath, 4).Values, v => Assert.Equal((decimal)expected, v));
            Assert.Empty(preview.Seen!.Skipped);
        }

        // Законченная акция снова включила бы скидку; идущая с давней даты — переносится.
        [Fact]
        public async Task SyncDiscount_Ended_IsNotTransferred()
        {
            var preview = new FakePreview(confirm: true);
            var (past, future) = (DateTime.Today.AddDays(-1), DateTime.Today.AddDays(10));
            var provider = BuildWithDiscounts(
                preview,
                [["A1", 100m, null, 1m], ["A2", 100m, null, 1m], ["A3", 100m, null, 1m]],
                [
                    ["A1", 100m, null, 20m, new DateTime(2020, 1, 1), past],
                    ["A2", 100m, null, 20m, new DateTime(2020, 1, 1), future],
                    ["A3", 100m, null, 20m, new DateTime(2020, 1, 1), DateTime.Today],
                ]
            );

            await RunAsync(provider, OperationIds.SyncDiscounts, OperationIds.SyncDiscountDate);

            var discounts = ReadColumn(SavedPath, 4);
            Assert.Equal((1m, 20m, 20m), (discounts["A1"], discounts["A2"], discounts["A3"]));
            Assert.Equal("", ReadText(SavedPath, 5)["A1"]);
            Assert.Equal("01.01.2020", ReadText(SavedPath, 5)["A2"]);
            Assert.Equal("A1", Assert.Single(preview.Seen!.Skipped).Article);
            Assert.Equal(SkipReason.ExpiredDiscount, preview.Seen.Skipped[0].Reason);
            Assert.Empty(preview.Seen.Errors);
        }

        // Срок скидки не прочитать — об этом видно и без переноса дат.
        [Theory]
        [InlineData("dd.MM.yyyy", "скоро")]
        [InlineData(null, "01.01.2020")]
        public async Task SyncDiscount_UnreadableEnd_IsReported(string? format, string end)
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithDiscounts(
                preview,
                [["A1", 100m, null, 1m]],
                [["A1", 100m, null, 20m, null, end]],
                format
            );

            await RunAsync(provider, OperationIds.SyncDiscounts);

            Assert.Equal(SkipReason.BadSourceDate, Assert.Single(preview.Seen!.Skipped).Reason);
        }

        [Fact]
        public async Task SyncDiscount_TargetEndHasPassed_IsWarnedAbout()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithDiscounts(
                preview,
                [["A1", 100m, null, 1m, null, DateTime.Today.AddDays(-5)]],
                [["A1", 100m, null, 20m]]
            );

            await RunAsync(provider, OperationIds.SyncDiscounts);

            Assert.Equal(SkipReason.TargetDiscountEnded, Assert.Single(preview.Seen!.Warnings).Reason);
        }

        // Настоящая дата Excel с тем же значением не превращается в текст.
        [Fact]
        public async Task SyncDiscountDate_SameDate_IsNotRewritten()
        {
            var preview = new FakePreview(confirm: true);
            var date = DateTime.Today.AddDays(5);
            var provider = BuildWithDiscounts(
                preview,
                [["A1", 100m, null, 1m, date, date]],
                [["A1", 100m, null, 1m, date.ToString("dd.MM.yyyy"), date]]
            );

            await RunAsync(provider, OperationIds.SyncDiscountDate);

            Assert.Empty(preview.Seen!.Changes);
            Assert.False(File.Exists(SavedPath));
        }

        // По журналу видно, что сколько заняло: открытие, чтение, каждая задача и сохранение.
        [Fact]
        public async Task Run_LogsTimeOfEveryStage()
        {
            var logger = new RecordingLogger();
            var preview = new FakePreview(confirm: true);
            var provider = Build(
                preview,
                register: services => services.AddSingleton<ILogger>(logger)
            );
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            var times = logger.Messages.Where(m => m.StartsWith("TIME ")).ToList();
            foreach (
                var stage in (string[])
                    [
                        "Open \"shop.xlsx\"", "Open \"price.xlsx\"", "Detect shop", "Read products from \"price.xlsx\"",
                        "Process \"shop.xlsx\"", "SyncPrice", "product search", "Preview", "Save \"shop.xlsx\"", "Write reports",
                    ]
            )
                Assert.Contains(times, t => t.Contains(stage));

            // То же показывает предпросмотр: оба файла открыты, прочитан только источник.
            var report = preview.Seen!;
            Assert.Equal(2, report.Times.Count(t => t.Name.Contains("price.xlsx") && t.Time > TimeSpan.Zero));
            Assert.Single(report.Times, t => t.Name.Contains("shop.xlsx") && t.Time > TimeSpan.Zero);
            Assert.True(report.WorkTime > TimeSpan.Zero);
        }

        // Дата лежит в ячейке номером дня (46086): пользователь видит дату, в файл пишется формат магазина.
        [Fact]
        public async Task SyncDiscountDate_DateStoredAsNumber_IsShownAsDate()
        {
            var preview = new FakePreview(confirm: true);
            var (old, source) = (new DateTime(2026, 3, 5).ToOADate(), new DateTime(2026, 3, 10).ToOADate());
            Assert.Equal((46086d, 46091d), (old, source));
            var provider = BuildWithDiscounts(
                preview,
                [["A1", 100m, null, 1m, old, null]],
                [["A1", 100m, null, 1m, source, null]],
                "yyyy-MM-dd"
            );

            await RunAsync(provider, OperationIds.SyncDiscountDate);

            var change = Assert.Single(preview.Seen!.Changes);
            Assert.Equal(("05.03.2026", "2026-03-10"), (change.OldValue, change.NewValue));
            Assert.Equal("2026-03-10", ReadText(SavedPath, 5)["A1"]);
        }

        // Раньше в ячейку с типом «Дата» попадал текст, и Excel переставал сортировать её как дату.
        [Theory]
        [InlineData("mm-dd-yy", 46086d, true)] // так Excel хранит обычный «Краткий формат даты»
        [InlineData("[$-419]d mmmm yyyy\" г.\"", 46086d, true)]
        [InlineData("dd.mm.yyyy", null, true)]
        [InlineData("dd.mm.yyyy", "05.03.2026", false)]
        [InlineData("[Red]0.00", 46086d, false)]
        public async Task SyncDiscountDate_DateCell_StaysDate(string cellFormat, object? old, bool isDate)
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithDiscounts(
                preview,
                [["A1", 100m, null, 1m, old, null]],
                [["A1", 100m, null, 1m, new DateTime(2026, 3, 10), null]]
            );
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                package.Workbook.Worksheets.First().Cells["E2"].Style.Numberformat.Format = cellFormat;
                package.Save();
            }

            await RunAsync(provider, OperationIds.SyncDiscountDate);

            var change = Assert.Single(preview.Seen!.Changes);
            Assert.Equal((old == null ? null : "05.03.2026", "10.03.2026"), (change.OldValue, change.NewValue));
            using var saved = new ExcelPackage(new FileInfo(SavedPath));
            var cell = saved.Workbook.Worksheets.First().Cells["E2"];
            Assert.Equal(cellFormat, cell.Style.Numberformat.Format);
            if (isDate)
                Assert.Equal(new DateTime(2026, 3, 10), cell.GetValue<DateTime>());
            Assert.Equal(!isDate, cell.Value is string);
        }

        // В предпросмотре сравнивались только дни: файл, где поменялось одно время, не сохранялся.
        [Fact]
        public async Task SyncDiscountDate_OnlyTimeDiffers_IsSaved()
        {
            var preview = new FakePreview(confirm: true);
            var day = new DateTime(2026, 3, 10);
            var provider = BuildWithDiscounts(
                preview,
                [["A1", 100m, null, 1m, day.AddHours(10), null]],
                [["A1", 100m, null, 1m, day.AddHours(18), null]],
                "yyyy-MM-dd HH:mm"
            );
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                package.Workbook.Worksheets.First().Cells["E2"].Style.Numberformat.Format = "dd.mm.yyyy hh:mm";
                package.Save();
            }

            await RunAsync(provider, OperationIds.SyncDiscountDate);

            Assert.Equal("10.03.2026 18:00:00", Assert.Single(preview.Seen!.Changes).NewValue);
            Assert.True(File.Exists(SavedPath));
        }

        // Настоящий прайс: выше — таблица с незнакомой колонкой «Артикули», справа — таблица со своим «Наявність».
        // Цена бралась из первой, наличие — из второй, а товар рядом с её заголовком терялся.
        [Fact]
        public async Task PriceList_NeighbourTables_DoNotGiveTheirColumns()
        {
            File.Delete(_sourcePath);
            WriteWorkbook(
                _sourcePath,
                ["Артикули", null!, null!, "Ціна"],
                [
                    ["X1", null, null, 999m],
                    ["Артикул", "РРЦ", "Наличие"],
                    ["A1", 5m, "Нет в наличии", 777m],
                    ["A2", 5m, "Нет в наличии", "Наявність"],
                    ["A3", 5m, "Нет в наличии", "В наличии"],
                ]
            );
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices, OperationIds.SyncAvailability);

            Assert.DoesNotContain(preview.Seen!.Changes, c => c.Column == ConstColumn.Price);
            var availability = ReadText(SavedPath, 4);
            Assert.Equal(("Немає", "Немає", "Немає"), (availability["A1"], availability["A2"], availability["A3"]));
        }

        [Fact]
        public async Task OddValues_AreWarnedAbout()
        {
            var preview = new FakePreview(confirm: true);
            var start = DateTime.Today.AddDays(20);
            var provider = BuildWithDiscounts(
                preview,
                [["A1", 100m, 90m, 1m], ["A2", 100m, null, 1m], ["A3", 100m, null, 150m]],
                [
                    ["A1", 0m, null, 120m, start, start.AddDays(-5)],
                    ["A2", 95m, null, 10m, start, start.AddDays(5)],
                    // Значение не меняется: о том, что уже было в файле, не предупреждаем.
                    ["A3", 100m, null, 150m],
                ]
            );

            await RunAsync(provider, OperationIds.SyncPrices, OperationIds.SyncDiscounts, OperationIds.SyncDiscountDate);

            Assert.Equal(
                [SkipReason.ZeroPrice, SkipReason.DiscountOver100, SkipReason.DiscountDatesSwapped],
                preview.Seen!.Warnings.Select(w => w.Reason).Order()
            );
            Assert.All(preview.Seen.Warnings, w => Assert.Equal("A1", w.Article));
        }

        [Fact]
        public async Task OldPriceBelowNewPrice_IsWarnedAbout()
        {
            File.Delete(_targetPath);
            WriteWorkbook(_targetPath, [HeaderArticle, HeaderPrice, HeaderOldPrice], [["A1", 100m, 105m], ["A2", 100m, 500m]]);
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            var warning = Assert.Single(preview.Seen!.Warnings);
            Assert.Equal(("A1", SkipReason.OldPriceBelowPrice), (warning.Article, warning.Reason));
        }

        // Совпадение остаётся строгим: похожий артикул только подсказывается.
        [Fact]
        public async Task SimilarArticle_IsHintedButNotUsed()
        {
            File.Delete(_targetPath);
            File.Delete(_sourcePath);
            WriteWorkbook(
                _targetPath,
                [HeaderArticle, HeaderPrice, HeaderOldPrice],
                [["К-100", 1m], ["b 2", 1m], ["00123", 1m], ["X", 1m], [777, 1m]]
            );
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                package.Workbook.Worksheets.First().Cells[6, 1].Style.Numberformat.Format = "00000";
                package.Save();
            }
            WriteWorkbook(_sourcePath, ["Артикул", "Цена"], [["K-100", 2m], ["B2", 2m], ["123", 2m]]);
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Empty(preview.Seen!.Changes);
            Assert.Equal(
                [
                    ("К-100", "K-100", SkipReason.SimilarArticle),
                    ("b 2", "B2", SkipReason.SimilarArticle),
                    ("00123", "123", SkipReason.SimilarArticle),
                    ("777", "00777", SkipReason.LeadingZeros),
                ],
                preview.Seen.Warnings.Select(w => (w.Article, w.Value, w.Reason))
            );
        }

        // Связь в базе записана латиницей, а в файлах — кириллица: связь не срабатывала без всякого объяснения.
        [Fact]
        public async Task ArticleSimilarToLink_IsHintedButNotUsed()
        {
            var preview = new FakePreview(confirm: true);
            var provider = Build(preview);
            provider.GetRequiredService<IShopStorage>().AddShop(
                new ShopTemplate { Name = "OTHER", UnmappedHeaders = ["Код", "Сума", "Фото"], Article = "Код", Price = "Сума" }
            );
            using (var scope = provider.CreateScope())
            {
                var links = scope.ServiceProvider.GetRequiredService<IProductLinkStore>();
                links.Add("M1", new Dictionary<string, string?> { [ShopName] = "K-1" });
                links.Add("M2", new Dictionary<string, string?> { ["OTHER"] = "B-2" });
                links.Add("M3", new Dictionary<string, string?> { [ShopName] = "C3", ["OTHER"] = "D3" });
            }
            File.Delete(_targetPath);
            File.Delete(_sourcePath);
            WriteWorkbook(_targetPath, [HeaderArticle, HeaderPrice, HeaderOldPrice], [["К-1", 1m], ["M2", 1m], ["C3", 1m]]);
            WriteWorkbook(_sourcePath, ["Код", "Сума", "Фото"], [["M1", 2m], ["В-2", 2m], ["D3", 2m]]);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncPrices);

            Assert.Equal(["C3"], preview.Seen!.Changes.Select(c => c.Article).Distinct());
            Assert.Equal(
                [
                    (_sourcePath, "В-2", "B-2", SkipReason.SimilarLink),
                    (_targetPath, "К-1", "K-1", SkipReason.SimilarLink),
                ],
                preview.Seen.Warnings.Select(w => (w.FilePath, w.Article, w.Value, w.Reason))
            );
        }

        // Пробел в конце слова в Excel не виден. Слово двух статусов читается как первый, но об этом сказано.
        [Fact]
        public async Task SyncAvailability_SpacesAndAmbiguousWord()
        {
            var preview = new FakePreview(confirm: true);
            var provider = BuildWithStock(preview, outOfStock: "Немає");
            var other = new ShopTemplate
            {
                Name = "OTHER",
                UnmappedHeaders = ["Код", "Склад", "Фото"],
                Article = "Код",
                Availability = "Склад",
            };
            other.AvailabilityMap[ConstAvailability.OutOfStock] = "-";
            other.AvailabilityMap[ConstAvailability.InStock] = "+";
            other.AvailabilityMap[ConstAvailability.ReadyToGo] = "+ ";
            provider.GetRequiredService<IShopStorage>().AddShop(other);
            File.Delete(_sourcePath);
            WriteWorkbook(_sourcePath, ["Код", "Склад", "Фото"], [["A1", "- "], ["A2", "+"], ["A3", "+"]]);
            AddPaths(provider);

            await RunAsync(provider, OperationIds.SyncAvailability);

            Assert.Equal("Немає", ReadText(SavedPath, 4)["A1"]);
            Assert.Equal("Є", ReadText(SavedPath, 4)["A2"]);
            Assert.Equal(("A2", SkipReason.AmbiguousStatus), preview.Seen!.Warnings.Select(w => (w.Article, w.Reason)).Single());
        }

        [Theory]
        [InlineData(20, true)]
        [InlineData(9, false)]
        public async Task ZeroMissingStock_ManyArticles_AsksFirst(int missing, bool asks)
        {
            var questions = new TestQuestionDialog([null]);
            File.Delete(_targetPath);
            WriteWorkbook(
                _targetPath,
                [HeaderArticle, HeaderPrice, HeaderOldPrice, HeaderQuantity],
                [["A1", 1m, null, 5m], .. Enumerable.Range(0, missing).Select(i => new object?[] { $"M{i}", 1m, null, 5m })]
            );
            var provider = Build(
                new FakePreview(confirm: true),
                shop =>
                {
                    shop.UnmappedHeaders = [.. shop.UnmappedHeaders, HeaderQuantity];
                    shop.Quantity = HeaderQuantity;
                },
                register: services => services.AddSingleton<IQuestionDialog>(questions)
            );
            AddPaths(provider);

            await RunAsync(provider, OperationIds.ZeroMissingStock);

            Assert.Equal(asks ? 1 : 0, questions.Asked.Count);
            // Отказ — ничего не сохранено.
            Assert.Equal(!asks, File.Exists(SavedPath));
        }

        // Файл поправили в Excel, пока шёл запуск: без вопроса эти правки пропали бы.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Overwrite_FileChangedDuringRun_Asks(bool agree)
        {
            var dialogs = new AnsweringDialogs(agree);
            var provider = Build(dialogs: dialogs);
            provider.GetRequiredService<IAppSettings>().CreateNewFileWhileSave = false;
            AddPaths(provider);
            var progress = new RecordingProgress(p =>
            {
                if (p.Stage == RunStage.Saving)
                    File.SetLastWriteTimeUtc(_targetPath, DateTime.UtcNow.AddMinutes(1));
            });

            await RunAsync(provider, progress, CancellationToken.None, OperationIds.SyncPrices);

            Assert.Equal(1, dialogs.Asked);
            Assert.Equal(agree ? 110m : 100m, ReadColumn(_targetPath, 2)["A1"]);
        }

        // Лист-диаграмма ронял открытие всей книги.
        [Fact]
        public void ChartSheet_DoesNotPreventOpening()
        {
            var provider = Build();
            using (var package = new ExcelPackage(new FileInfo(_targetPath)))
            {
                package.Workbook.Worksheets.AddChart("Chart", OfficeOpenXml.Drawing.Chart.eChartType.Line);
                package.Save();
            }

            var file = provider.GetRequiredService<Core.Interfaces.Excel.IExcelFileFactory>().Create(_targetPath);
            Assert.Equal((ShopName, 1), (file.ShopName, file.SheetList.Count()));
            (file as IDisposable)?.Dispose();
        }

        [Fact]
        public void OpeningFiles_CanBeStopped()
        {
            var provider = Build();
            AddPaths(provider);
            using var context = Business.Extensions.RunContext.Begin(new CancellationToken(canceled: true));

            Assert.Throws<OperationCanceledException>(() => provider.GetRequiredService<IFileManager>().OpenFiles());
        }

        // Раньше первая же новая разметка затирала все остальные.
        [Fact]
        public void BrokenPriceListLayouts_AreKept()
        {
            var path = Path.Combine(_paths.AppStorageRootPath, "price-list-layouts.json");
            File.WriteAllText(path, "[ broken");
            var provider = Build();
            WriteMarkedPriceList();

            provider.GetRequiredService<PriceListLayouts>().Save("price.xlsx", MarkedLayout(), ReadGrids(provider));

            Assert.Equal("[ broken", File.ReadAllText(path + ".bad"));
            Assert.Contains("Sheets", File.ReadAllText(path));
        }

        private sealed class AnsweringDialogs(bool answer) : DialogTest, IDialogService
        {
            public int Asked { get; private set; }

            Task<bool> IDialogService.OkCancelDialogAsync(string title, string message, MyIcon icon) => Answer();

            Task<bool> IDialogService.QuestionDialogAsync(string title, string message, MyIcon icon) => Answer();

            private Task<bool> Answer()
            {
                Asked++;
                return Task.FromResult(answer);
            }
        }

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

        /// <summary>На вопрос «повторить?» освобождает занятый файл и соглашается.</summary>
        private sealed class ReleasingDialogs(IDisposable busy) : DialogTest, IDialogService
        {
            public bool Asked { get; private set; }

            Task<bool> IDialogService.OkCancelDialogAsync(string title, string message, MyIcon icon)
            {
                Asked = true;
                busy.Dispose();
                return Task.FromResult(true);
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
