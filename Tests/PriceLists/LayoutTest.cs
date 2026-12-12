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

        // Щелчок посреди блока не должен менять то, как читаются строки выше.
        [Fact]
        public void ClicksInsideBlock_KeepRowsAbove()
        {
            var markup = new SheetMarkup("Лист", []);
            markup.Click(MarkTool.Article, 2, 1);
            markup.Click(MarkTool.Price, 2, 4);

            markup.Click(MarkTool.Article, 5, 1);
            markup.Click(MarkTool.Price, 5, 4);
            Assert.Equal((2, 4), (Assert.Single(markup.Layout.Blocks).StartRow, markup.Layout.Blocks[0].Pairs[0].Price));

            markup.Click(MarkTool.Price, 21, 5);
            Assert.Equal([(2, 4), (21, 5)], markup.Layout.Blocks.Select(b => (b.StartRow, b.Pairs[0].Price!.Value)));
            Assert.Equal(MarkTool.Article, markup.RoleAt(21, 1));
            Assert.False(markup.HasProblems);

            // Значения, которого ещё нет, хватает одного щелчка в любой строке.
            markup.Click(MarkTool.Quantity, 30, 6);
            Assert.Equal(2, markup.Layout.Blocks.Count);
            Assert.Equal(MarkTool.Quantity, markup.RoleAt(21, 6));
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
            markup.Click(MarkTool.Stop, 40, 1);

            Assert.False(markup.HasProblems);
            Assert.Equal([1, 21, 40], markup.Layout.Blocks.Select(b => b.StartRow));
            Assert.Equal([(1, 4), (6, 7)], markup.Layout.Blocks[0].Pairs.Select(p => (p.Article, p.Price!.Value)));
            Assert.Equal(MarkTool.Price, markup.RoleAt(20, 4));
            Assert.Null(markup.RoleAt(21, 4));
            Assert.Equal(MarkTool.Price, markup.RoleAt(39, 5));
            Assert.Equal(MarkTool.Stop, markup.RoleAt(41, 5));

            // Повторный клик снимает отметку.
            markup.Click(MarkTool.Article, 21, 3);
            markup.Click(MarkTool.Stop, 40, 1);
            Assert.Single(markup.Layout.Blocks);
        }
    }
}
