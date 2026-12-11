using Business.Persistence.ShopData.Mappings;
using Core.Consts;
using Core.Entity;

namespace Business.Services.PriceLists
{
    /// <summary>
    /// Предлагает разметку листа: колонки артикулов — по знакомым артикулам, остальные — только по известным
    /// заголовкам. Цену по одним числам не угадываем: оптовую легко принять за розничную.
    /// </summary>
    public static class LayoutSuggester
    {
        // Столько строк подряд с артикулами в других колонках — значит, в этой колонке блок кончился.
        private const int RowsToSplit = 3;

        // Доля случайных совпадений: цена «120» может оказаться чьим-то артикулом.
        private const double NoiseShare = 0.3;

        private const int HeaderSearchRows = 5;

        /// <summary>Отрезок колонки, в котором встречаются знакомые артикулы.</summary>
        private sealed record Segment(int Column, int First)
        {
            public int Last { get; set; } = First;
            public int Hits { get; set; } = 1;
            public int RowIndex { get; set; }
        }

        public static SheetLayout Suggest(SheetGrid grid, IReadOnlySet<string> articles)
        {
            var layout = new SheetLayout { Sheet = grid.Name, Blocks = ByArticles(grid, articles) };
            if (layout.Blocks.Count == 0)
                layout.Blocks = ByHeaders(grid);
            return layout;
        }

        private static List<LayoutBlock> ByArticles(SheetGrid grid, IReadOnlySet<string> articles)
        {
            List<LayoutBlock> blocks = [];
            var previousEnd = 0;
            foreach (var group in GroupOverlapping(FindSegments(grid, articles)))
            {
                var columns = group.Select(s => s.Column).Distinct().ToList();
                var start = group.Min(s => s.First);
                // Выше могут быть товары, которых в магазине ещё нет.
                while (start - 1 > previousEnd && IsProduct(grid, start - 1, columns))
                    start--;

                List<HeaderCell> headers = [.. columns.Select(c => new HeaderCell(c, ConstColumn.Article, false, 0))];
                for (var row = start - 1; row > Math.Max(previousEnd, start - 1 - HeaderSearchRows); row--)
                {
                    var found = FindHeaders(grid, row).FindAll(h => h.Name != ConstColumn.Article && !columns.Contains(h.Column));
                    if (found.Count == 0)
                        continue;
                    headers.AddRange(found.Select(h => h with { IsSet = false }));
                    break;
                }

                blocks.Add(new LayoutBlock { StartRow = start, Pairs = ColumnMappingPriceList.BuildPairs(headers) });
                previousEnd = Math.Max(start, group.Max(s => s.Last));
            }
            return blocks;
        }

        private static List<Segment> FindSegments(SheetGrid grid, IReadOnlySet<string> articles)
        {
            List<Segment> segments = [];
            Dictionary<int, Segment> open = [];
            var hitRows = 0;
            for (var row = 1; row <= grid.LastRow; row++)
            {
                var hits = Enumerable
                    .Range(1, grid.LastColumn)
                    .Where(c => grid.Cell(row, c) is { Length: > 0 } text && articles.Contains(text))
                    .ToList();
                if (hits.Count == 0)
                    continue;
                hitRows++;
                foreach (var column in hits)
                {
                    if (open.TryGetValue(column, out var segment) && hitRows - segment.RowIndex <= RowsToSplit)
                    {
                        segment.Last = row;
                        segment.Hits++;
                    }
                    else
                    {
                        segment = open[column] = new Segment(column, row);
                        segments.Add(segment);
                    }
                    segment.RowIndex = hitRows;
                }
            }
            // Единственное совпадение при наличии настоящих колонок — случайность.
            var best = segments.Count == 0 ? 0 : segments.Max(s => s.Hits);
            return segments.FindAll(s => s.Hits > 1 || best == 1);
        }

        private static IEnumerable<List<Segment>> GroupOverlapping(List<Segment> segments)
        {
            List<Segment> group = [];
            foreach (var segment in segments.OrderBy(s => s.First))
            {
                if (group.Count > 0 && segment.First > group.Max(s => s.Last))
                {
                    yield return WithoutNoise(group);
                    group = [];
                }
                group.Add(segment);
            }
            if (group.Count > 0)
                yield return WithoutNoise(group);
        }

        private static List<Segment> WithoutNoise(List<Segment> group)
        {
            var best = group.Max(s => s.Hits);
            return group.FindAll(s => s.Hits >= best * NoiseShare);
        }

        // Строка товара: артикул на месте, и есть хоть одно число.
        private static bool IsProduct(SheetGrid grid, int row, List<int> columns) =>
            columns.Exists(c => grid.IsFilled(row, c))
            && Enumerable.Range(1, grid.LastColumn).Any(c => !columns.Contains(c) && double.TryParse(grid.Text(row, c), out _));

        private static List<LayoutBlock> ByHeaders(SheetGrid grid)
        {
            List<LayoutBlock> blocks = [];
            string? last = null;
            for (var row = 1; row < grid.LastRow; row++)
            {
                var pairs = ColumnMappingPriceList.BuildPairs(FindHeaders(grid, row));
                if (pairs.Count == 0)
                    continue;
                // Та же шапка ещё раз — тот же блок.
                var key = string.Join(';', pairs.Select(p => (p.Article, p.Price, p.Quantity, p.Availability)));
                if (key == last)
                    continue;
                last = key;
                blocks.Add(new LayoutBlock { StartRow = row + 1, Pairs = pairs });
            }
            return blocks;
        }

        private static List<HeaderCell> FindHeaders(SheetGrid grid, int row) =>
            ColumnMappingPriceList.FindHeaders(
                Enumerable.Range(1, grid.LastColumn).Select(c => (grid.Text(row, c), c)).Where(x => x.Item1.Length > 0)
            );
    }
}
