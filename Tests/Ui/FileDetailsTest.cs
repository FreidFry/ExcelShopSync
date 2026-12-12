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

        // «Цена» таблицы без артикула прицеплялась к артикулу другой таблицы ниже, а примером становился чужой текст.
        [Fact]
        public void PriceList_PriceOfUnknownTableAbove_IsNotShown()
        {
            var vm = ViewModel(Read(s => Write(s, ["Артикули", "Цена"], ["X1", 5], ["Артикул", null, "Наличие"], ["A1", "Хайтек", "В наличии"])));

            Assert.Equal(["A", "C"], vm.SelectedSheet!.Recognized.Where(c => c.IsFound).Select(c => c.Letter));
        }

        // Подпись единиц и название раздела — не данные: шапка над ними остаётся в силе.
        [Fact]
        public void PriceList_UnitsAndSectionTitle_DoNotBreakHeaders()
        {
            var details = Read(s =>
            {
                Write(s, [null, "Цена"], [null, "грн"], ["Артикул"], ["A1", 5], ["Раздел", null, "Цена"], ["A2", null, 6]);
            });

            Assert.Equal(
                [("A", "A1"), ("B", "5"), ("C", "6")],
                Assert.Single(ViewModel(details).Sheets).Recognized.Where(c => c.IsFound).Select(c => (c.Letter, c.Sample))
            );
        }

        // Найденное по заголовкам — догадка: окно говорит об этом, пока лист не размечен.
        [Fact]
        public void ColumnsHint_TellsWhereColumnsCameFrom()
        {
            var vm = ViewModel(Read(s => Write(s, ["Артикул", "Цена"], ["A1", 5])));
            var found = vm.ColumnsHint;
            Assert.NotNull(found);

            Mark(vm, MarkTool.Article, 2, 1);
            Mark(vm, MarkTool.Price, 2, 2);
            Assert.NotNull(vm.ColumnsHint);
            Assert.NotEqual(found, vm.ColumnsHint);

            Assert.Null(ViewModel(Read(s => Write(s, ["Код", "Колір", "Ціна"], ["A1", "red", 10]))).ColumnsHint);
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

        // Разметка действует и ниже показанных строк, поэтому об обрезанном листе нужно сказать.
        [Theory]
        [InlineData(20000, false)]
        [InlineData(20001, true)]
        public void LongSheet_IsReportedAsCut(int lastRow, bool isCut)
        {
            var details = Read(s =>
            {
                Write(s, ["Артикул", "Цена"], ["A1", 5]);
                s.Cells[lastRow, 1].Value = "A2";
                // Пустое оформление ниже данных — не строки листа.
                s.Cells[lastRow + 100, 1].Style.Font.Bold = true;
            });

            Assert.Equal(isCut, ViewModel(details).DataCutHint != null);
            Assert.Equal(isCut ? 2 : 20000, details.Sheets[0].Cells.Count);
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
            Mark(vm, MarkTool.Article, 1, 1);
            Mark(vm, MarkTool.Price, 1, 5);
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

            Mark(vm, MarkTool.Article, 4, 1);
            Mark(vm, MarkTool.Price, 4, 3); // цена общая с товаром выше, но блок начинается с третьей строки
            var block = Assert.Single(vm.Markup.Blocks).Block;
            Assert.Equal((3, 1, 2), (block.StartRow, block.Pairs[0].Article, block.Pairs[0].Price));
        }

        // Разметка сохраняется и находится снова.
        [Fact]
        public async Task Markup_IsSavedAndFoundAgain()
        {
            void Fill(ExcelWorksheet s) => Write(s, ["A1", null, 5], ["A2", null, 6], [null, "B1", null, 7]);
            var vm = ViewModel(Read(Fill));
            Assert.True(vm.CanMark);

            Mark(vm, MarkTool.Article, 1, 1);
            // Кнопка доступна сразу, но сохранять ещё нечего: у артикула нет цены.
            Assert.True(vm.Markup.CanSave);
            await vm.Markup.SaveAsync();
            Assert.True(vm.Markup.IsDirty);
            Assert.False(vm.Markup.HasSaved);
            Mark(vm, MarkTool.Price, 1, 3);
            Mark(vm, MarkTool.Article, 3, 2);
            Mark(vm, MarkTool.Price, 3, 4);
            await vm.Markup.SaveAsync();
            Assert.False(vm.Markup.IsDirty);

            var again = ViewModel(Read(Fill));
            Assert.Equal([1, 3], again.Markup.Blocks.Select(b => b.Block.StartRow));
            Assert.Equal(MarkTool.Price, again.Markup.RoleAt(3, 4));
            Assert.False(again.IsArticleMissing);
        }

        // Десять строк «A, B — артикулы, C — пусто, D, E — цены».
        private FileDetailsViewModel TwoProducts() =>
            ViewModel(Read(s => Write(s, [.. Enumerable.Range(1, 10).Select(i => new object?[] { $"A{i}", $"B{i}", null, i, i + 1 })])));

        private static IEnumerable<(int, string)> Describe(FileDetailsViewModel vm) =>
            vm.Markup.Blocks.Select(b => (b.Block.StartRow, string.Join(" ", b.Block.Pairs.Select(p => $"{p.Article}:{p.Price}"))));

        [Fact]
        public void CtrlDrag_MarksRowsAndIsUndone()
        {
            var vm = TwoProducts();
            Mark(vm, MarkTool.Article, 1, 1);
            Assert.Equal(MarkTool.Article, vm.Markup.SelectedTool!.Tool);
            Mark(vm, MarkTool.Price, 1, 4);

            vm.Markup.StartRange(6, 5);
            vm.Markup.MoveRange(3);
            Assert.True(vm.Markup.IsInRange(4, 5));
            Assert.False(vm.Markup.IsInRange(4, 4));
            vm.Markup.CancelRange();
            Assert.Equal([(1, "1:4")], Describe(vm));

            vm.Markup.StartRange(6, 5);
            vm.Markup.MoveRange(3);
            vm.Markup.FinishRange();
            Assert.Equal([(1, "1:4"), (3, "1:5"), (7, "1:4")], Describe(vm));

            vm.Markup.Undo();
            Assert.Equal([(1, "1:4")], Describe(vm));
            vm.Markup.Undo();
            vm.Markup.Undo();
            Assert.Empty(vm.Markup.Blocks);
            Assert.False(vm.Markup.IsDirty);
        }

        // До последней строки — значит, и дальше: в следующем прайс-листе строк больше.
        [Fact]
        public void ShiftInSameColumn_MarksRowsAndReplacesPreviousShift()
        {
            var vm = TwoProducts();
            Mark(vm, MarkTool.Article, 2, 1);
            vm.Markup.ClickTo(8, 1);
            Assert.Equal([(2, "1:")], Describe(vm));
            Assert.Null(vm.Markup.RoleAt(9, 1));
            vm.Markup.ClickTo(5, 1);
            Assert.Null(vm.Markup.RoleAt(6, 1));
            vm.Markup.ClickTo(10, 1);
            Assert.Equal(MarkTool.Article, vm.Markup.RoleAt(11, 1));
        }

        [Fact]
        public void ShiftInOtherColumn_SkipsEmptyAndTakenColumns()
        {
            var vm = TwoProducts();
            Mark(vm, MarkTool.Price, 1, 4); // артикула нет: отсчитывать Shift не от чего
            Assert.Empty(vm.Markup.Blocks);

            Mark(vm, MarkTool.Article, 1, 1);
            vm.Markup.ClickTo(7, 2);
            Assert.Equal([(1, "1: 2:")], Describe(vm));
            Mark(vm, MarkTool.Price, 1, 5);
            vm.Markup.ClickTo(1, 1); // справа налево, цены всё равно по порядку
            Assert.Equal([(1, "1:4 2:5")], Describe(vm));
        }

        [Fact]
        public void Shift_MoreColumnsThanArticles_TellsWhichAreLeft()
        {
            var vm = TwoProducts();
            Mark(vm, MarkTool.Article, 1, 1);
            Mark(vm, MarkTool.Price, 1, 4);
            vm.Markup.ClickTo(1, 5);
            Assert.Equal([(1, "1:4")], Describe(vm));
            Assert.Contains("E", vm.Markup.Status);
        }

        [Fact]
        public void HeaderClick_MarksAllBlocksButNotSkippedRows()
        {
            var vm = TwoProducts();
            Mark(vm, MarkTool.Article, 1, 1);
            Mark(vm, MarkTool.Article, 4, 2);
            vm.Markup.StartRange(9, 2, isErasing: true);
            vm.Markup.MoveRange(10);
            vm.Markup.FinishRange();

            vm.Markup.SelectedTool = vm.Markup.Tools.First(t => t.Tool == MarkTool.Price);
            vm.Markup.ClickHeader(4, isShift: false);
            Assert.Equal([(1, "1:4"), (4, "2:4")], Describe(vm));
            Assert.Null(vm.Markup.RoleAt(9, 4));

            vm.Markup.SelectedTool = vm.Markup.Tools.First(t => t.Tool == MarkTool.Article);
            vm.Markup.ClickHeader(1, isShift: false);
            Assert.Equal([(1, "1:4"), (4, "2:4 1:4")], Describe(vm));
            Assert.Null(vm.Markup.RoleAt(9, 1));
        }

        // «Убрать отметку» понимает те же щелчки, что и остальные инструменты, а Alt работает с любым.
        [Fact]
        public void Erase_WorksWithShiftHeaderAndAlt()
        {
            var vm = TwoProducts();
            Mark(vm, MarkTool.Article, 1, 1);
            Mark(vm, MarkTool.Article, 1, 2);
            Mark(vm, MarkTool.Price, 1, 4);
            Mark(vm, MarkTool.Price, 1, 5);
            Assert.Equal([(1, "1:4 2:5")], Describe(vm));

            Mark(vm, MarkTool.Erase, 3, 1);
            Assert.Equal([(1, "2:5")], Describe(vm));
            vm.Markup.ClickTo(6, 1); // не весь артикул, а строки 3–6
            Assert.Equal([(1, "1:4 2:5"), (3, "2:5"), (7, "1:4 2:5")], Describe(vm));
            vm.Markup.Undo();
            vm.Markup.Undo();

            vm.Markup.ClickHeader(4, isShift: false);
            Assert.Equal([(1, "1: 2:5")], Describe(vm));
            vm.Markup.ClickHeader(5, isShift: true);
            Assert.Equal([(1, "1: 2:")], Describe(vm));

            vm.Markup.StartRange(5, 1, isErasing: true, isRowsOnly: false);
            vm.Markup.FinishRange();
            Assert.Equal([(1, "2:")], Describe(vm));
            vm.Markup.StartRange(5, 2, isErasing: true, isRowsOnly: true);
            vm.Markup.FinishRange();
            Assert.Equal([(1, "2:"), (6, "2:")], Describe(vm));
        }

        // Меняться можно с любым артикулом строки, а не только с соседним.
        [Fact]
        public void Swap_WithChosenArticle()
        {
            var vm = ViewModel(Read(s => Write(s, ["A1", "B1", "C1", 1, 2, 3])));
            foreach (var column in new[] { 1, 2, 3 })
                Mark(vm, MarkTool.Article, 1, column);
            foreach (var column in new[] { 4, 5, 6 })
                Mark(vm, MarkTool.Price, 1, column);
            Assert.Equal([(1, "1:4 2:5 3:6")], Describe(vm));

            Run(vm.Markup.StartSwapCommand, vm.Markup.Blocks[0].Pairs[0]);
            Run(vm.Markup.SelectPairCommand, vm.Markup.Blocks[0].Pairs[2]);
            Assert.Equal([(1, "1:6 2:5 3:4")], Describe(vm));
            vm.Markup.Undo();
            Assert.Equal([(1, "1:4 2:5 3:6")], Describe(vm));
        }

        // Второй диапазон можно щёлкнуть и в таблице; щелчок при этом ничего не отмечает.
        [Fact]
        public void Swap_BetweenRanges_ByTableClick()
        {
            var vm = TwoProducts();
            Mark(vm, MarkTool.Article, 1, 1);
            Mark(vm, MarkTool.Price, 1, 4);
            Mark(vm, MarkTool.Article, 6, 2);
            Mark(vm, MarkTool.Price, 6, 5);
            Assert.Equal([(1, "1:4"), (6, "2:5")], Describe(vm));

            Run(vm.Markup.StartSwapCommand, vm.Markup.Blocks[0].Pairs[0]);
            vm.Markup.Click(8, 3); // пустая ячейка — ждём дальше
            vm.Markup.Click(8, 5);
            Assert.Equal([(1, "1:5"), (6, "2:4")], Describe(vm));

            // Отменённый обмен не мешает отмечать.
            Run(vm.Markup.StartSwapCommand, vm.Markup.Blocks[0].Pairs[0]);
            Assert.True(vm.Markup.CancelSwap());
            vm.Markup.Click(8, 5);
            Assert.Equal([(1, "1:5"), (6, "2:5")], Describe(vm));
        }

        // Цена одного диапазона — артикул другого: менять нельзя, разметка остаётся прежней.
        [Fact]
        public void Swap_TakenColumn_IsRefused()
        {
            var vm = TwoProducts();
            Mark(vm, MarkTool.Article, 1, 1);
            Mark(vm, MarkTool.Price, 1, 2);
            Mark(vm, MarkTool.Article, 6, 2);
            Mark(vm, MarkTool.Price, 6, 5);
            Run(vm.Markup.StartSwapCommand, vm.Markup.Blocks[0].Pairs[0]);
            Run(vm.Markup.SelectPairCommand, vm.Markup.Blocks[1].Pairs[0]);
            Assert.Equal([(1, "1:2"), (6, "2:5")], Describe(vm));
        }

        // Одна цена на несколько артикулов: программа спрашивает и показывает, что колонка общая.
        [Fact]
        public void SharedColumn_IsAskedAboutAndShown()
        {
            var vm = TwoProducts();
            Mark(vm, MarkTool.Article, 1, 1);
            Mark(vm, MarkTool.Article, 1, 2);
            Mark(vm, MarkTool.Price, 1, 4);
            vm.Markup.Click(3, 4); // цены нет только у второго
            Assert.Equal([(1, "1:4 2:")], Describe(vm));
            Assert.False(vm.Markup.Question!.CanSwap || vm.Markup.Question.CanShareAll);
            Run(vm.Markup.ShareCommand);
            Assert.Equal([(1, "1:4 2:4")], Describe(vm));
            Assert.Null(vm.Markup.Question);
            Assert.All(vm.Markup.Blocks[0].Pairs, p => Assert.NotNull(p.Values[0].Shared));

            // У обоих есть своя: можно и поменять.
            Mark(vm, MarkTool.Price, 1, 5);
            vm.Markup.Undo();
            Run(vm.Markup.SelectPairCommand, vm.Markup.Blocks[0].Pairs[1]);
            vm.Markup.Click(1, 5);
            Assert.Equal([(1, "1:4 2:5")], Describe(vm));
            Run(vm.Markup.SelectPairCommand, vm.Markup.Blocks[0].Pairs[0]);
            vm.Markup.Click(1, 5);
            Assert.True(vm.Markup.Question!.CanSwap);
            Assert.True(vm.Markup.CancelSwap());
            Assert.Equal([(1, "1:4 2:5")], Describe(vm));
            vm.Markup.Click(1, 5);
            Run(vm.Markup.ExchangeCommand);
            Assert.Equal([(1, "1:5 2:4")], Describe(vm));
        }

        [Fact]
        public void SharedColumn_ForAllArticles()
        {
            var vm = ViewModel(Read(s => Write(s, ["A1", "B1", "C1", 1])));
            foreach (var column in new[] { 1, 2, 3 })
                Mark(vm, MarkTool.Article, 1, column);
            Mark(vm, MarkTool.Price, 1, 4);
            vm.Markup.Click(1, 4);
            Assert.True(vm.Markup.Question!.CanShareAll);
            Run(vm.Markup.ShareAllCommand);
            Assert.Equal([(1, "1:4 2:4 3:4")], Describe(vm));
        }

        private static void Run(System.Windows.Input.ICommand command, PairLine? line = null) => command.Execute(line);

        // Сбросить можно один лист: разметка остальных остаётся и в файле, и в окне.
        [Fact]
        public async Task Clear_AsksWhetherSheetOrFile()
        {
            void Fill(ExcelWorksheet s)
            {
                Write(s, ["A1", 5]);
                Write(s.Workbook.Worksheets.Add("Второй"), ["B1", 7]);
            }
            var questions = new TestQuestionDialog(null, (0, false), (0, false), (1, false));
            var vm = ViewModel(Read(Fill), questions);
            foreach (var sheet in vm.Sheets)
            {
                vm.SelectedSheet = sheet;
                Mark(vm, MarkTool.Article, 1, 1);
                Mark(vm, MarkTool.Price, 1, 2);
            }
            await vm.Markup.SaveAsync();
            vm.SelectedSheet = vm.Sheets[0];

            await Clear(); // отмена
            Assert.Equal(2, questions.Asked[0].Options.Length);
            Assert.Contains("Лист", questions.Asked[0].Options[0]);
            Assert.True(vm.Markup.IsMarked("Лист"));

            await Clear(); // только лист
            Assert.False(vm.Markup.IsMarked("Лист"));
            Assert.True(vm.Markup.IsMarked("Второй") && vm.Markup.HasSaved);
            Assert.False(vm.Markup.IsDirty);
            Assert.Equal("Второй", Assert.Single(Read(Fill).PriceList!.Layout.Sheets).Sheet);

            vm.Markup.Undo();
            Assert.True(vm.Markup.IsMarked("Лист") && vm.Markup.IsDirty);
            await Clear();
            vm.SelectedSheet = vm.Sheets[1];
            await Clear(); // весь файл
            Assert.False(vm.Markup.IsMarked("Второй") || vm.Markup.HasSaved || vm.Markup.CanClear);
            Assert.Null(Read(Fill).PriceList);

            Task Clear() => vm.Markup.ClearAsync();
        }

        // После сохранения отмена снова делает разметку несохранённой.
        [Fact]
        public async Task Undo_AfterSave_IsDirty()
        {
            var vm = TwoProducts();
            Mark(vm, MarkTool.Article, 1, 1);
            Mark(vm, MarkTool.Price, 1, 4);
            await vm.Markup.SaveAsync();
            Assert.False(vm.Markup.IsDirty);
            vm.Markup.Undo();
            vm.Markup.Undo();
            Assert.True(vm.Markup.IsDirty);
        }

        private static void Mark(FileDetailsViewModel vm, MarkTool tool, int row, int column)
        {
            vm.Markup.SelectedTool = vm.Markup.Tools.First(t => t.Tool == tool);
            vm.Markup.Click(row, column);
        }

        // Артикул без цены не мешает сохранить остальные.
        [Fact]
        public async Task Markup_IsSavedWithoutUnfinishedArticles()
        {
            void Fill(ExcelWorksheet s) => Write(s, ["A1", "B1", 5], ["A2", "B2", 6]);
            var vm = ViewModel(Read(Fill));
            Mark(vm, MarkTool.Article, 1, 1);
            Mark(vm, MarkTool.Price, 1, 3);
            Mark(vm, MarkTool.Article, 1, 2);
            Assert.Equal([false, true], Assert.Single(vm.Markup.Blocks).Pairs.Select(p => p.HasProblem));

            await vm.Markup.SaveAsync();
            Assert.False(vm.Markup.IsDirty);
            var pair = Assert.Single(Assert.Single(ViewModel(Read(Fill)).Markup.Blocks).Pairs).Pair;
            Assert.Equal((1, 3), (pair.Article, pair.Price));
        }

        [Fact]
        public async Task Markup_FinishedOnOtherFile_NeedsCheckWhenRowsMoved()
        {
            var vm = ViewModel(Read(s => Write(s, ["A1", null, 5], [null, "B1", null, 7])));
            foreach (var (row, article, price) in new[] { (1, 1, 3), (2, 2, 4) })
            {
                Mark(vm, MarkTool.Article, row, article);
                Mark(vm, MarkTool.Price, row, price);
            }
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

        private FileDetailsViewModel ViewModel(FileDetails details, TestQuestionDialog? questions = null)
        {
            var localization = new LocalizationService();
            var markup = new PriceListMarkupViewModel(
                details,
                _provider.GetRequiredService<PriceListLayouts>(),
                _provider.GetRequiredService<KnownArticles>(),
                _provider.GetRequiredService<IDialogService>(),
                questions ?? new TestQuestionDialog(),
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
