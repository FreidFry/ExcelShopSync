using Business.Services.PriceLists;
using Core.Consts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Objects;
using Localization;
using Microsoft.Extensions.DependencyInjection;
using OfficeOpenXml;
using Tests.Settings;
using global::Ui.ModelView.Models.PriceLists;
using global::Ui.ModelView.View;

namespace Tests.Ui
{
    public class FileDetailsTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();
        private readonly ServiceProvider _provider;

        public FileDetailsTest()
        {
            var services = new ServiceCollection();
            services.AddDependencyInjection();
            services.AddSingleton<IAppPathsProvider>(_paths);
            services.AddSingleton<ILogger>(new NullLogger());
            _provider = services.BuildServiceProvider();

            var shop = new ShopTemplate { Name = "SHOP", Article = "Код", Price = "Ціна", UnmappedHeaders = ["Код", "Ціна", "Колір"] };
            _provider.GetRequiredService<IShopStorage>().AddShop(shop);
        }

        private FileDetails Read(Action<ExcelWorksheet> fill)
        {
            var path = Path.Combine(_paths.AppStorageRootPath, "file.xlsx");
            using (var package = new ExcelPackage(new FileInfo(path)))
            {
                fill(package.Workbook.Worksheets.Add("Лист"));
                package.Save();
            }
            var details = _provider.GetRequiredService<IFileDetailsReader>().Read(path);
            // Книга закрыта: файл можно удалить.
            File.Delete(path);
            return details;
        }

        private static void Write(ExcelWorksheet sheet, params object?[][] rows)
        {
            for (var r = 0; r < rows.Length; r++)
                for (var c = 0; c < rows[r].Length; c++)
                    sheet.Cells[r + 1, c + 1].Value = rows[r][c];
        }

        [Fact]
        public void ShopFile_ColumnsAndDataAreRecognized()
        {
            var details = Read(s => Write(s, ["Код", "Колір", "Ціна"], ["A1", "red", 10], ["A2", null, 20]));

            var sheet = Assert.Single(details.Sheets);
            Assert.Equal(("SHOP", 1, 2), (details.ShopName, sheet.HeaderRow, sheet.RowCount));
            Assert.Equal([ConstColumn.Article, null, ConstColumn.Price], sheet.Columns.Select(c => c.LogicalColumn));
            Assert.Equal(["A", "B", "C"], sheet.Columns.Select(c => c.Letter));
            Assert.Equal(["A2", "", "20"], sheet.Cells[2]);
        }

        // Раньше правка шаблона действовала только после перезапуска программы.
        [Fact]
        public async Task ChangedTemplate_WorksWithoutRestart()
        {
            var shops = _provider.GetRequiredService<IShopStorage>();
            var shop = shops.GetShopMapping("SHOP")!;
            shop.Price = "Опт";
            shop.Quantity = "Ціна";
            await shops.UpdateShopAsync(shop);

            var details = Read(s => Write(s, ["Код", "Опт", "Ціна"], ["A1", 10, 3]));

            Assert.Equal(
                [ConstColumn.Article, ConstColumn.Price, ConstColumn.Quantity],
                Assert.Single(details.Sheets).Columns.Select(c => c.LogicalColumn)
            );

            Directory.CreateDirectory(_paths.ShopDirectoryPath);
            shops.RemoveShop("SHOP");
            details = Read(s => Write(s, ["Код", "Опт", "Ціна"], ["A1", 10, 3]));
            Assert.Null(details.ShopName);
            Assert.All(Assert.Single(details.Sheets).Columns, c => Assert.Null(c.LogicalColumn));
        }

        // Два шаблона подходят одинаково: угадывать магазин нельзя.
        [Fact]
        public void TwoEquallyMatchingTemplates_ShopIsUnknown()
        {
            _provider.GetRequiredService<IShopStorage>().AddShop(
                new ShopTemplate { Name = "TWIN", Article = "Код", Price = "Колір", UnmappedHeaders = ["Код", "Ціна", "Колір"] }
            );

            var details = Read(s => Write(s, ["Код", "Ціна", "Колір"], ["A1", 10, "red"]));
            Assert.Null(details.ShopName);
            Assert.Equal(["SHOP", "TWIN"], details.ShopCandidates.Order());
            Assert.Contains("TWIN", ViewModel(details).ShopText);
        }

        // Новый магазин: сначала появляется пустой шаблон, колонки в нём указывают и сохраняют потом.
        [Fact]
        public async Task NewTemplate_WorksWithoutRestart()
        {
            var shops = _provider.GetRequiredService<IShopStorage>();
            Directory.CreateDirectory(_paths.ShopDirectoryPath);
            var shop = new ShopTemplate { Name = "NEW", UnmappedHeaders = ["Ключ", "Сума"] };
            shops.SaveShopTemplate(shop);
            shops.AddShop("NEW");

            shop.Article = "Ключ";
            shop.Price = "Сума";
            await shops.UpdateShopAsync(shop);

            var details = Read(s => Write(s, ["Ключ", "Сума"], ["A1", 10]));
            Assert.Equal("NEW", details.ShopName);
            Assert.Equal(
                [ConstColumn.Article, ConstColumn.Price],
                Assert.Single(details.Sheets).Columns.Select(c => c.LogicalColumn)
            );
        }

        [Fact]
        public void PriceList_HeadersAreFoundBelowTitle()
        {
            var details = Read(s => Write(s, ["Прайс фирмы"], [null], [null, "Артикул", "Цена"], [null, "A1", 5]));

            var sheet = Assert.Single(details.Sheets);
            Assert.Null(details.ShopName);
            Assert.Equal((3, 1), (sheet.HeaderRow, sheet.RowCount));
            Assert.Equal([ConstColumn.Article, ConstColumn.Price], sheet.Columns.Select(c => c.LogicalColumn));
        }

        // Запуск собирает шапку из всех строк, а окно видело только строку с артикулом.
        [Fact]
        public void PriceList_HeadersInSeveralRows_AreAllRecognized()
        {
            var details = Read(s => Write(s, ["Артикул", "Условия"], [null, "Цена", "Цвет"], ["A1", 5, "red"]));

            var sheet = Assert.Single(details.Sheets);
            Assert.Equal((2, 1), (sheet.HeaderRow, sheet.RowCount));
            Assert.Equal(
                [("Артикул", ConstColumn.Article), ("Цена", ConstColumn.Price), ("Цвет", null)],
                sheet.Columns.Select(c => (c.Header, c.LogicalColumn))
            );
        }

        // Второй блок с другими колонками и далеко внизу: запуск его читает, значит, и окно показывает.
        [Fact]
        public void PriceList_LaterBlockWithOtherColumns_IsShown()
        {
            var details = Read(s =>
            {
                Write(s, ["Артикул", "Цена", "Цвет"], ["A1", 5, "red"]);
                s.Cells["A80"].Value = "Цена";
                s.Cells["B80"].Value = "Артикул";
                s.Cells["A81"].Value = 7;
                s.Cells["B81"].Value = "B1";
            });

            var sheet = Assert.Single(ViewModel(details).Sheets);
            Assert.Equal(
                [("A", "A1"), ("B", "B1"), ("B", "5"), ("A", "7")],
                sheet.Recognized.Where(c => c.IsFound).Select(c => (c.Letter, c.Sample))
            );
            Assert.Equal(["Цвет"], sheet.Others);
        }

        // Лист магазина без колонки артикула запуск пропускает: заголовок прайс-листа его не заменяет.
        [Fact]
        public void ShopSheetWithoutArticle_IsNotShownAsPriceList()
        {
            var details = Read(s => Write(s, ["Артикул", "Ціна", "Колір"], ["A1", 10, "red"]));

            Assert.Equal("SHOP", details.ShopName);
            Assert.True(Assert.Single(ViewModel(details).Sheets).IsArticleMissing);
        }

        [Fact]
        public void EmptySheet_IsDescribed()
        {
            var details = Read(_ => { });
            Assert.Empty(Assert.Single(details.Sheets).Columns);

            var view = Assert.Single(ViewModel(details).Sheets);
            Assert.True(view is { IsEmpty: true, IsArticleMissing: true });
        }

        [Fact]
        public void ViewModel_SplitsUsedAndOtherColumns()
        {
            var vm = ViewModel(Read(s => Write(s, ["Код", "Колір", "Ціна"], [null, "red", 10], ["A2", "", 20])));

            var sheet = vm.SelectedSheet!;
            Assert.True(vm.HasShop);
            Assert.False(sheet.IsArticleMissing);
            Assert.Equal(["Колір"], sheet.Others);
            // Пример — первое непустое значение.
            Assert.Equal(("Код", "A", "A2"), (sheet.Recognized[0].Header, sheet.Recognized[0].Letter, sheet.Recognized[0].Sample));
            Assert.Equal(2, sheet.Recognized.Count(c => c.IsFound));
        }

        // Строка заголовков с двумя товарами: видны обе пары, а не только первая.
        [Fact]
        public void PriceList_SeveralProductsInRow_AreAllRecognized()
        {
            var details = Read(s => Write(s, ["Артикул", "Цена", "Артикул", "Цена"], ["A1", 5, "B1", 6]));

            var sheet = Assert.Single(ViewModel(details).Sheets);
            Assert.Equal(["A", "C"], sheet.Recognized.Where(c => c.Header == "Артикул").Select(c => c.Letter));
        }

        [Fact]
        public void MergedCells_ClickMarksFirstCell()
        {
            var details = Read(s =>
            {
                Write(s, ["A1", null, null, 5]);
                s.Cells["D1:E1"].Merge = true;
                s.Cells["F2"].Value = "x";
            });
            var vm = ViewModel(details);

            Assert.Equal("5", vm.SelectedSheet!.Rows[0].Cells[4]);
            Assert.Equal((new Cell(1, 4), new Cell(1, 5)), vm.SelectedSheet.Merges[new Cell(1, 5)]);
            vm.Markup.Click(1, 1);
            vm.Markup.Click(1, 5);
            Assert.Equal(MarkTool.Price, vm.Markup.RoleAt(1, 4));
            Assert.Null(vm.Markup.RoleAt(1, 5));
        }

        // Объединение выглядит одной ячейкой: щелчок по его нижней части начинал блок с середины.
        [Fact]
        public void RowsMergedCell_ClickMarksFirstRowButNotPreviousBlock()
        {
            var vm = ViewModel(Read(s =>
            {
                Write(s, ["A1", 5], [null, null], ["B1", null], [null, null]);
                s.Cells["A1:A2"].Merge = true;
                s.Cells["A3:A4"].Merge = true;
                s.Cells["B1:C4"].Merge = true;
                s.Cells["D4"].Value = "x";
            }));

            vm.Markup.Click(4, 1);
            vm.Markup.Click(4, 3); // цена общая с товаром выше, но блок начинается с третьей строки
            var block = Assert.Single(vm.Markup.Blocks).Block;
            Assert.Equal((3, 1, 2), (block.StartRow, block.Pairs[0].Article, block.Pairs[0].Price));
        }

        // Артикул → цена → артикул: инструмент переключается сам, разметка сохраняется и находится снова.
        [Fact]
        public async Task Markup_IsSavedAndFoundAgain()
        {
            void Fill(ExcelWorksheet s) => Write(s, ["A1", null, 5], ["A2", null, 6], [null, "B1", null, 7]);
            var vm = ViewModel(Read(Fill));
            Assert.True(vm.CanMark);

            vm.Markup.Click(1, 1);
            Assert.False(vm.Markup.CanSave); // у артикула ещё нет цены
            vm.Markup.Click(1, 3);
            vm.Markup.Click(3, 2);
            vm.Markup.Click(3, 4);
            await vm.Markup.SaveAsync();
            Assert.False(vm.Markup.IsDirty);

            var again = ViewModel(Read(Fill));
            Assert.Equal([1, 3], again.Markup.Blocks.Select(b => b.Block.StartRow));
            Assert.Equal(MarkTool.Price, again.Markup.RoleAt(3, 4));
            Assert.False(again.IsArticleMissing);
        }

        [Fact]
        public async Task Markup_FinishedOnOtherFile_NeedsCheckWhenRowsMoved()
        {
            var vm = ViewModel(Read(s => Write(s, ["A1", null, 5], [null, "B1", null, 7])));
            foreach (var (row, column) in new[] { (1, 1), (1, 3), (2, 2), (2, 4) })
                vm.Markup.Click(row, column);
            await vm.Markup.SaveAsync();

            var moved = Read(s => Write(s, ["A1", null, 5], ["A2", null, 6], [null, "B1", null, 7]));
            Assert.True(moved.PriceList!.NeedsCheck);
            Assert.True(ViewModel(moved).Markup.NeedsCheck);
        }

        // Шапка и лист совпали с размеченным прайсом поставщика: магазин терял шаблон и связи.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ForeignMarkup_DoesNotReplaceShop(bool severalShops)
        {
            if (severalShops)
                _provider.GetRequiredService<IShopStorage>().AddShop(
                    new ShopTemplate { Name = "TWIN", Article = "Код", UnmappedHeaders = ["Код", "Ціна", "Колір"] }
                );
            void Fill(ExcelWorksheet s) => Write(s, ["Код", "Колір", "Ціна"], ["A1", "red", 10]);
            var layout = new PriceListLayout
            {
                Sheets =
                [
                    new SheetLayout
                    {
                        Sheet = "Лист",
                        Blocks = [new LayoutBlock { StartRow = 2, Pairs = [new ColumnPair { Article = 1, Price = 3 }] }],
                    },
                ],
            };
            _provider.GetRequiredService<PriceListLayouts>()
                .Save("supplier.xlsx", layout, [.. Read(Fill).Sheets.Select(s => s.ToGrid())]);
            // Иначе тест ничего не проверяет: без шапки чужая разметка не подошла бы и так.
            Assert.NotEmpty(layout.Sheets[0].Blocks[0].Header);

            var details = Read(Fill);

            Assert.Null(details.PriceList);
            Assert.Equal(severalShops ? null : "SHOP", details.ShopName);
            Assert.Equal(severalShops ? 2 : 0, details.ShopCandidates.Count);
        }

        // Просмотр показывает первые 100 колонок, а у выгрузок маркетплейсов их бывает больше.
        [Fact]
        public void ColumnBeyondPreview_DoesNotBreakWindow()
        {
            var details = Read(s =>
            {
                Write(s, ["Код", "Колір"], ["A1", "red"]);
                s.Cells[1, 150].Value = "Ціна";
                s.Cells[2, 150].Value = 10;
            });

            var price = Assert.Single(Assert.Single(ViewModel(details).Sheets).Recognized, c => c.Header == "Ціна");
            Assert.Null(price.Sample);
        }

        private FileDetailsViewModel ViewModel(FileDetails details)
        {
            var localization = new LocalizationService();
            var markup = new PriceListMarkupViewModel(
                details,
                _provider.GetRequiredService<PriceListLayouts>(),
                _provider.GetRequiredService<KnownArticles>(),
                _provider.GetRequiredService<IDialogService>(),
                localization
            );
            return new(details, localization, _ => Task.FromResult<FileDetails?>(null), markup);
        }

        public void Dispose()
        {
            _provider.Dispose();
            _paths.Dispose();
        }
    }
}
