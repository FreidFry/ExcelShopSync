using Business.Persistence.ShopData.Mappings;
using Business.Services.PriceLists;
using Core.Entity;
using Ui.ModelView.Models.PriceLists;

namespace Tests.PriceLists
{
    public class LayoutTest
    {
        private static SheetGrid Grid(params string?[][] rows) =>
            new("Лист", rows.Length, rows.Max(r => r.Length), (r, c) => c <= rows[r - 1].Length ? rows[r - 1][c - 1] : null);

        private static SheetLayout Layout(params (int Row, int Article, int Price)[] blocks) =>
            new()
            {
                Sheet = "Лист",
                Blocks =
                [
                    .. blocks.Select(b => new LayoutBlock
                    {
                        StartRow = b.Row,
                        Pairs = [new ColumnPair { Article = b.Article, Price = b.Price }],
                    }),
                ],
            };

        private static IEnumerable<(int, int?, int?)> Pairs(params (string, int)[] headers) =>
            ColumnMappingPriceList
                .BuildPairs(ColumnMappingPriceList.FindHeaders(headers))
                .Select(p => (p.Article, p.Price, p.Quantity));

        [Fact]
        public void Headers_AreSplitBetweenArticles()
        {
            Assert.Equal([(1, 2, null), (3, 4, 5)], Pairs(("Артикул", 1), ("Цена", 2), ("Артикул", 3), ("Цена", 4), ("Остаток", 5)));
            // Колонка левее артикула — его же.
            Assert.Equal([(2, 1, null)], Pairs(("Цена", 1), ("Артикул", 2)));
            // Пара без цены не опережает полную: при повторе артикула выигрывает первая.
            Assert.Equal([(2, 3, null), (1, null, null)], Pairs(("Артикул", 1), ("Article", 2), ("Цена", 3)));
            // Цены слева от артикулов, остатки справа.
            Assert.Equal(
                [(2, 1, 3), (5, 4, 6)],
                Pairs(("Цена", 1), ("Артикул", 2), ("Остаток", 3), ("Цена", 4), ("Артикул", 5), ("Остаток", 6))
            );
            // Две колонки количества у каждого товара: берётся предпочтительная.
            Assert.Equal(
                [(1, null, 4), (2, null, 6)],
                Pairs(("Артикул", 1), ("Артикул", 2), ("Остаток", 3), ("Количество", 4), ("Остаток", 5), ("Количество", 6))
            );
            // Две цены между артикулами: чья вторая, неизвестно, поэтому второму товару она не достаётся.
            Assert.Equal([(1, 2, null), (4, null, null)], Pairs(("Артикул", 1), ("Цена", 2), ("Цена", 3), ("Артикул", 4)));
        }

        // Десять товаров в строке: колонка артикула и цены товара i при каждом порядке колонок.
        public static TheoryData<int, int, int, int> TenProducts =>
            new()
            {
                { 1, 2, 2, 2 }, // артикул, цена, артикул, цена…
                { 2, 2, 1, 2 }, // цена, артикул, цена, артикул…
                { 1, 1, 11, 1 }, // все артикулы, потом все цены
                { 11, 1, 1, 1 }, // все цены, потом все артикулы
            };

        [Theory]
        [MemberData(nameof(TenProducts))]
        public void TenProducts_GetTheirOwnPrices(int article, int articleStep, int price, int priceStep)
        {
            List<(int Article, int Price)> expected =
            [
                .. Enumerable.Range(0, 10).Select(i => (article + i * articleStep, price + i * priceStep)),
            ];
            var headers = expected.SelectMany(p => new[] { ("Артикул", p.Article), ("Цена", p.Price) }).OrderBy(h => h.Item2);
            Assert.Equal(expected, Pairs([.. headers]).Select(p => (p.Item1, p.Item2!.Value)));

            // Отметка вручную: сначала все артикулы, потом все цены.
            var markup = new SheetMarkup("Лист", []);
            foreach (var pair in expected)
                markup.Click(MarkTool.Article, 1, pair.Article);
            foreach (var pair in expected)
                markup.Click(MarkTool.Price, 1, pair.Price);
            Assert.Equal(expected, Assert.Single(markup.Layout.Blocks).Pairs.Select(p => (p.Article, p.Price!.Value)));
        }

        [Fact]
        public void BlocksWithHeaders_FollowMovedRows()
        {
            var sheet = Layout((2, 1, 2), (5, 2, 3));
            LayoutLocator.Remember(sheet, Grid(["Код", "РРЦ"], ["a", "1"], ["b", "2"], [null, "Код", "Опт"], [null, "c", "3"]));

            var located = LayoutLocator.Locate(
                sheet,
                Grid(["Прайс"], ["Код", "РРЦ"], ["a", "1"], ["b", "2"], ["x", "9"], [null, "Код", "Опт"], [null, "c", "3"])
            );
            Assert.Equal([3, 7], located!.Blocks.Select(b => b.StartRow));
        }

        [Fact]
        public void ChangedHeader_IsNotLocated()
        {
            var sheet = Layout((2, 1, 2));
            LayoutLocator.Remember(sheet, Grid(["Код", "РРЦ"], ["a", "1"]));
            Assert.Null(LayoutLocator.Locate(sheet, Grid(["Код", "Вес", "РРЦ"], ["a", "1", "2"])));
        }

        // Артикул A12–A100, цена B12–B26, C27–C37, B38–B100.
        [Fact]
        public void Values_FollowArticleAndShift()
        {
            var markup = new SheetMarkup("Лист", []);
            markup.MarkRows(MarkTool.Article, 12, 100, 1);
            markup.Click(MarkTool.Price, 50, 2); // в любой строке диапазона
            Assert.Equal([(12, 2), (101, null)], Blocks(markup));

            markup.MarkRows(MarkTool.Price, 27, 37, 3);
            Assert.Equal([(12, 2), (27, 3), (38, 2), (101, null)], Blocks(markup));

            // Чего ещё нет, отмечается и в сдвинутом куске.
            markup.Click(MarkTool.Quantity, 30, 6);
            Assert.Equal(MarkTool.Quantity, markup.RoleAt(12, 6));
            Assert.Equal(MarkTool.Quantity, markup.RoleAt(100, 6));

            // Сняли отметку со сдвинутого — он вернулся в общую колонку, с общего — её не стало.
            var copy = markup.Clone();
            Assert.True(copy.Erase(30, 3));
            Assert.Equal([(12, 2), (101, null)], Blocks(copy));
            Assert.True(copy.Erase(60, 2));
            Assert.Equal([(12, null), (101, null)], Blocks(copy));
            Assert.False(copy.Erase(60, 2));

            // Обычный щелчок переносит цену целиком.
            markup.Click(MarkTool.Price, 90, 4);
            Assert.Equal([(12, 4), (101, null)], Blocks(markup));

            // Диапазон продлили — значения за ним.
            markup.MarkRows(MarkTool.Article, 90, 120, 1);
            Assert.Equal([(12, 4), (121, null)], Blocks(markup));
        }

        // Сдвинуто начало или всё до конца листа: общей остаётся колонка, отмеченная целиком.
        [Theory]
        [InlineData(12, 80)]
        [InlineData(27, int.MaxValue)]
        public void Erase_ReturnsShiftedRowsToCommonColumn(int first, int last)
        {
            var markup = new SheetMarkup("Лист", []);
            markup.Click(MarkTool.Article, 12, 1);
            markup.Click(MarkTool.Price, 12, 2);
            markup.MarkRows(MarkTool.Price, first, last, 3);
            Assert.Equal(2, markup.Layout.Blocks.Count);

            markup.Erase(first, 3);
            Assert.Equal([(12, 2)], Blocks(markup));

            // Разметка открыта заново.
            markup = new SheetMarkup("Лист", markup.Layout.Blocks);
            markup.MarkRows(MarkTool.Price, first, last, 3);
            markup.Erase(first, 3);
            Assert.Equal([(12, 2)], Blocks(markup));
        }

        // Строки 1–8 и 12–20 — разные диапазоны: цена, отмеченная одному, другому не достаётся.
        [Fact]
        public void Value_BelongsOnlyToItsRange()
        {
            var markup = new SheetMarkup("Лист", []);
            markup.MarkRows(MarkTool.Article, 1, 8, 1);
            markup.MarkRows(MarkTool.Article, 12, 20, 1);
            markup.Click(MarkTool.Price, 3, 3);
            Assert.Equal([(1, 3), (9, null), (12, null), (21, null)], Blocks(markup));

            // Даже если в списке выбран первый, щелчок в строках второго — про второй.
            markup.Select(markup.Layout.Blocks[0].Pairs[0]);
            markup.Click(MarkTool.Price, 15, 4);
            Assert.Equal([(1, 3), (9, null), (12, 4), (21, null)], Blocks(markup));
        }

        [Fact]
        public void Columns_AreSwapped()
        {
            var markup = new SheetMarkup("Лист", [new LayoutBlock { StartRow = 2, Pairs = [new() { Article = 1, Price = 3, Quantity = 5 }, new() { Article = 2, Price = 4 }] }]);
            markup.MarkRows(MarkTool.Price, 10, 12, 7); // сдвинутый кусок меняется вместе со всем
            var shifted = markup.Layout.Blocks[1].Pairs.FindIndex(p => p.Price == 7);

            markup.Swap(markup.Layout.Blocks[0].Pairs[0], markup.Layout.Blocks[0].Pairs[1]);
            Assert.Equal([(1, 4, null), (2, 3, 5)], markup.Layout.Blocks[0].Pairs.Select(p => (p.Article, p.Price, p.Quantity)));
            Assert.Equal(7, markup.Layout.Blocks[1].Pairs[1 - shifted].Price);
            markup.Erase(11, 7);
            Assert.Equal([(1, 4), (2, 3)], Prices(markup));

            // Щелчком: выбранный забирает колонку другого, а тот получает его прежнюю.
            markup.Select(markup.Layout.Blocks[0].Pairs[0]);
            markup.Click(MarkTool.Price, 2, 3);
            Assert.Equal([(1, 3), (2, 4)], Prices(markup));

            // Цена и количество одного артикула.
            markup.Select(markup.Layout.Blocks[0].Pairs[1]);
            markup.Click(MarkTool.Price, 2, 5);
            Assert.Equal((5, 4), (markup.Layout.Blocks[0].Pairs[1].Price, markup.Layout.Blocks[0].Pairs[1].Quantity));
        }

        [Fact]
        public void SelectedArticle_HighlightsItsColumnsInWholeRange()
        {
            var markup = new SheetMarkup("Лист", Layout((2, 1, 3), (5, 1, 4), (8, 2, 3), (12, 1, 3)).Blocks);
            Assert.False(markup.IsSelected(2, 1));
            markup.Select(markup.Layout.Blocks[0].Pairs[0]);
            Assert.True(markup.IsSelected(2, 1) && markup.IsSelected(4, 3) && markup.IsSelected(6, 4));
            Assert.False(markup.IsSelected(6, 3) || markup.IsSelected(9, 3) || markup.IsSelected(12, 1) || markup.IsSelected(1, 1));
        }

        [Fact]
        public void Erase_Article_LeavesOthers()
        {
            var markup = new SheetMarkup("Лист", [new LayoutBlock { StartRow = 2, Pairs = [new() { Article = 1, Price = 3 }, new() { Article = 2, Price = 4 }] }]);
            markup.EraseRows(5, 6, 2);
            Assert.Equal([2, 1, 2], markup.Layout.Blocks.Select(b => b.Pairs.Count));
            Assert.Null(markup.RoleAt(5, 4));
            markup.Erase(3, 1);
            Assert.Equal([(2, 4), (5, null), (7, 4)], Blocks(markup));
        }

        // Крестик у диапазона не отдаёт его строки чужому артикулу над ним.
        [Fact]
        public void RemovedRange_IsNotReadByOtherArticle()
        {
            var markup = new SheetMarkup("Лист", Layout((2, 1, 5), (10, 1, 6), (20, 2, 7)).Blocks);
            markup.Remove(markup.Layout.Blocks[2]);
            Assert.Equal([(2, 5), (10, 6), (20, null)], Blocks(markup));
            markup.Remove(markup.Layout.Blocks[1]);
            Assert.Equal([(2, 5), (20, null)], Blocks(markup));
        }

        // Артикул в той же колонке, меняется только цена: сдвиг строк всё равно должен быть виден.
        [Fact]
        public void BlocksWithSameArticle_DetectMovedRows()
        {
            string?[] first = ["a", "1"];
            string?[] second = ["b", null, "3"];
            var sheet = Layout((1, 1, 2), (3, 1, 3));
            LayoutLocator.Remember(sheet, Grid(first, first, second, second));

            Assert.NotNull(LayoutLocator.Locate(sheet, Grid(first, first, second, second)));
            Assert.Null(LayoutLocator.Locate(sheet, Grid(first, first, first, second)));
        }

        // Шапки нет: сдвиг виден по тому, что граница блока попала не туда.
        [Fact]
        public void BlocksWithoutHeaders_DetectMovedRows()
        {
            string?[] first = ["a", "1"];
            string?[] second = [null, null, "c", "3"];
            var sheet = Layout((1, 1, 2), (3, 3, 4));
            LayoutLocator.Remember(sheet, Grid(first, first, second, second));

            Assert.NotNull(LayoutLocator.Locate(sheet, Grid(first, first, second, second, second)));
            Assert.Null(LayoutLocator.Locate(sheet, Grid(first, first, first, second)));
            Assert.Null(LayoutLocator.Locate(sheet, Grid(first, second, second)));
        }

        // Дата в названии прайса меняется каждый раз — приметой она не служит.
        [Fact]
        public void TitleWithDate_IsNotHeader()
        {
            var sheet = Layout((2, 1, 2));
            LayoutLocator.Remember(sheet, Grid(["Прайс на 12.11"], ["a", "1"]));
            Assert.NotNull(LayoutLocator.Locate(sheet, Grid(["Прайс на 13.11"], ["a", "1"])));
        }

        [Fact]
        public void Suggest_FindsShiftAndSeveralProducts_WithoutGuessingPrice()
        {
            var grid = Grid(
                ["Код", "Имя", "Цена", "Код"],
                ["новый", "x", "5", "B1"],
                ["A1", "x", "6", "B2"],
                ["A2", "x", "7", "B3"],
                [null, null, "Раздел 2", null],
                [null, null, "C1", "8"],
                [null, null, "C2", "9"]
            );
            var blocks = LayoutSuggester.Suggest(grid, new HashSet<string> { "A1", "A2", "B1", "B2", "B3", "C1", "C2" }).Blocks;

            Assert.Equal([2, 6], blocks.Select(b => b.StartRow));
            // Цена узнана по заголовку; у второго товара и во втором блоке её укажет пользователь.
            Assert.Equal([(1, 3), (4, (int?)null)], blocks[0].Pairs.Select(p => (p.Article, p.Price)));
            Assert.Equal([(3, (int?)null)], blocks[1].Pairs.Select(p => (p.Article, p.Price)));
        }

        // Число из колонки цен случайно совпало с чьим-то артикулом.
        [Fact]
        public void Suggest_IgnoresChanceMatches()
        {
            var grid = Grid(["A1", "120"], ["A2", "130"], ["A3", "140"], ["A4", "150"]);
            var block = Assert.Single(LayoutSuggester.Suggest(grid, new HashSet<string> { "A1", "A2", "A3", "A4", "130" }).Blocks);
            Assert.Equal([1], block.Pairs.Select(p => p.Article));
        }

        [Fact]
        public void Suggest_WithoutKnownArticles_UsesHeaders()
        {
            var block = Assert.Single(LayoutSuggester.Suggest(Grid(["Фирма"], ["Артикул", "Цена"], ["A1", "5"]), new HashSet<string>()).Blocks);
            Assert.Equal((3, 1, 2), (block.StartRow, block.Pairs[0].Article, block.Pairs[0].Price));
        }

        [Fact]
        public void Clicks_BuildBlocksAndPairs()
        {
            var markup = new SheetMarkup("Лист", []);
            Assert.False(markup.Click(MarkTool.Price, 1, 4)); // артикула ещё нет

            markup.Click(MarkTool.Article, 1, 1);
            Assert.True(markup.HasProblems);
            markup.Click(MarkTool.Price, 1, 4);
            markup.Click(MarkTool.Article, 1, 6); // та же строка — ещё один товар
            markup.Click(MarkTool.Price, 1, 7);
            markup.Click(MarkTool.Article, 21, 3); // другая строка — новый блок
            markup.Click(MarkTool.Price, 21, 5);
            markup.EraseRows(40, int.MaxValue, 3);

            Assert.False(markup.HasProblems);
            Assert.Equal([1, 21, 40], markup.Layout.Blocks.Select(b => b.StartRow));
            Assert.Equal([(1, 4), (6, 7)], markup.Layout.Blocks[0].Pairs.Select(p => (p.Article, p.Price!.Value)));
            Assert.Equal(MarkTool.Price, markup.RoleAt(20, 4));
            Assert.Null(markup.RoleAt(21, 4));
            Assert.Equal(MarkTool.Price, markup.RoleAt(39, 5));
            Assert.Null(markup.RoleAt(41, 5));

            // Повторный клик по артикулу выбирает его, а не убирает вместе с ценой.
            markup.Click(MarkTool.Article, 21, 3);
            Assert.Equal(3, markup.Layout.Blocks.Count);

            markup.Remove(markup.Layout.Blocks[1].Pairs[0]);
            Assert.Equal([1, 21], markup.Layout.Blocks.Select(b => b.StartRow));
        }

        // Два варианта рядом, цены справа: вторая цена стирала первую, а не доставалась варианту без цены.
        [Fact]
        public void SecondPrice_GoesToArticleWithoutPrice()
        {
            var markup = new SheetMarkup("Лист", Layout((2, 1, 5)).Blocks);
            markup.Click(MarkTool.Article, 2, 2);
            markup.Click(MarkTool.Price, 2, 6);
            Assert.Equal([(1, 5), (2, 6)], Prices(markup));

            // Разметка открыта заново: что отмечали последним, неизвестно.
            markup = new SheetMarkup("Лист", [new LayoutBlock { StartRow = 2, Pairs = [new() { Article = 1 }, new() { Article = 2 }] }]);
            markup.Click(MarkTool.Price, 2, 5);
            markup.Click(MarkTool.Price, 2, 6);
            Assert.Equal([(1, 5), (2, 6)], Prices(markup));
        }

        [Fact]
        public void SelectedArticle_GetsPriceWhereverItIs()
        {
            var markup = new SheetMarkup("Лист", []);
            foreach (var article in new[] { 1, 2, 3 })
                markup.Click(MarkTool.Article, 2, article);
            var pairs = markup.Layout.Blocks[0].Pairs;

            // Порядок не важен: третьему — первая цена. Щёлкнуть можно в любой строке блока.
            markup.Select(pairs[2]);
            markup.Click(MarkTool.Price, 9, 5);
            Assert.Null(markup.GetTarget(MarkTool.Price)); // следующая цена — тем, у кого её нет
            markup.Select(pairs[0]);
            markup.Click(MarkTool.Price, 2, 7);
            // Щелчок по артикулу в таблице выбирает его так же.
            markup.Click(MarkTool.Article, 2, 2);
            markup.Click(MarkTool.Price, 2, 6);
            Assert.Equal([(1, 7), (2, 6), (3, 5)], Prices(markup));

            // Ошиблись: цена есть у всех, и щелчок исправляет её у выбранного.
            markup.Click(MarkTool.Price, 2, 8);
            Assert.Equal([(1, 7), (2, 8), (3, 5)], Prices(markup));

            // Одна цена на два варианта — с Ctrl: обычный щелчок поменял бы их местами.
            markup.Select(pairs[0]);
            markup.MarkRows(MarkTool.Price, 2, int.MaxValue, 8);
            Assert.Equal([(1, 8), (2, 8), (3, 5)], Prices(markup));
        }

        [Fact]
        public void Rows_AreMarkedWithoutTouchingOthers()
        {
            var markup = new SheetMarkup("Лист", []);
            Assert.False(markup.MarkRows(MarkTool.Price, 2, 4, 3));
            Assert.Empty(markup.Layout.Blocks);

            // Отдельные строки через одну, потом цена на всех сразу: пропущенные строки остаются непрочитанными.
            foreach (var row in new[] { 5, 7, 8 })
                markup.MarkRows(MarkTool.Article, row, row, 1);
            Assert.True(markup.MarkRows(MarkTool.Price, 5, 8, 3));
            Assert.Equal([(5, 3), (6, null), (7, 3), (9, null)], Blocks(markup));

            // Расширили диапазон: у строк, где артикул уже отмечен, цена остаётся.
            markup.MarkRows(MarkTool.Article, 5, 10, 1);
            Assert.Equal(MarkTool.Price, markup.RoleAt(8, 3));
            Assert.Equal(MarkTool.Price, markup.RoleAt(9, 3)); // у новых строк — та же
            Assert.Equal(MarkTool.Article, markup.RoleAt(10, 1));
            Assert.Null(markup.RoleAt(11, 1));
        }

        [Fact]
        public void ArticleRows_AddProductOrStartCleanBlock()
        {
            var markup = new SheetMarkup("Лист", Layout((2, 1, 5)).Blocks);
            markup.MarkRows(MarkTool.Article, 10, 20, 2);
            Assert.Equal([(2, 5), (10, null), (21, 5)], Blocks(markup));
            Assert.Single(markup.Layout.Blocks[1].Pairs);

            markup.MarkRows(MarkTool.Article, 2, 4, 3);
            Assert.Equal([2, 1, 1, 1], markup.Layout.Blocks.Select(b => b.Pairs.Count));

            markup.MarkRows(MarkTool.Erase, 12, 13, 2);
            Assert.Equal([2, 5, 10, 12, 14, 21], markup.Layout.Blocks.Select(b => b.StartRow));
        }

        // Цены есть у всех: новые колонки — всем заново, лишняя не отмечается.
        [Fact]
        public void PriceColumns_AreGivenToAllArticles()
        {
            var markup = new SheetMarkup("Лист", [new LayoutBlock { StartRow = 2, Pairs = [new() { Article = 1, Price = 3 }, new() { Article = 2, Price = 4 }] }]);
            Assert.Equal([7], markup.MarkColumns(MarkTool.Price, 10, null, [5, 6, 7], 5));
            Assert.Equal([(1, 5), (2, 6)], Prices(markup));
        }

        // Выбранный артикул остаётся выбранным, когда его блок разделился.
        [Fact]
        public void SelectedArticle_GetsPriceInRows()
        {
            var markup = new SheetMarkup("Лист", [new LayoutBlock { StartRow = 2, Pairs = [new() { Article = 1 }, new() { Article = 2 }] }]);
            markup.Select(markup.Layout.Blocks[0].Pairs[1]);
            var copy = markup.Clone();
            copy.MarkRows(MarkTool.Price, 4, 6, 5);
            Assert.Equal([(1, null), (2, 5)], copy.Layout.Blocks[1].Pairs.Select(p => (p.Article, p.Price)));
            Assert.Single(markup.Layout.Blocks);
            Assert.False(copy.IsSame(markup));
        }

        private static IEnumerable<(int, int?)> Blocks(SheetMarkup markup) =>
            markup.Layout.Blocks.Select(b => (b.StartRow, b.Pairs.FirstOrDefault()?.Price));

        private static IEnumerable<(int, int?)> Prices(SheetMarkup markup) =>
            Assert.Single(markup.Layout.Blocks).Pairs.Select(p => (p.Article, p.Price));
    }
}
