using Business.Persistence.ShopData.Mappings;
using Core.Entity;

namespace Business.Services.PriceLists
{
    /// <summary>
    /// Приметы разметки и поиск её места в новом файле. Блок с шапкой находится по её тексту, даже если строки
    /// сдвинулись; блок без шапки — только если граница осталась на прежней строке.
    /// </summary>
    public static class LayoutLocator
    {
        // Выше шапку не ищем: там уже название фирмы и контакты.
        private const int HeaderSearchRows = 3;

        /// <summary>Запоминает приметы блоков листа, по которому сделана разметка.</summary>
        public static void Remember(SheetLayout sheet, SheetGrid grid)
        {
            var columns = BoundaryColumns(sheet);
            LayoutBlock? previous = null;
            foreach (var block in sheet.Blocks)
            {
                (block.HeaderRow, block.Header) = FindHeader(block, previous, grid);
                block.FilledAbove = Filled(columns, grid, block.StartRow - 1);
                block.FilledAt = Filled(columns, grid, block.StartRow);
                previous = block;
            }
        }

        /// <returns>Разметка с номерами строк этого файла или <c>null</c>, если она к нему не подходит.</returns>
        public static SheetLayout? Locate(SheetLayout sheet, SheetGrid grid)
        {
            var located = new SheetLayout { Sheet = sheet.Sheet };
            var columns = BoundaryColumns(sheet);
            var firstRow = 1;
            foreach (var block in sheet.Blocks)
            {
                if (FindStart(block, columns, grid, firstRow) is not { } start)
                    return null;
                located.Blocks.Add(
                    new LayoutBlock
                    {
                        StartRow = start,
                        Pairs = block.Pairs,
                        HeaderRow = block.HeaderRow == 0 ? 0 : block.HeaderRow + start - block.StartRow,
                        Header = block.Header,
                        FilledAbove = block.FilledAbove,
                        FilledAt = block.FilledAt,
                    }
                );
                firstRow = start + 1;
            }
            return located;
        }

        private static int? FindStart(LayoutBlock block, List<int> columns, SheetGrid grid, int firstRow)
        {
            if (block.Header.Count == 0)
                return
                    block.StartRow >= firstRow
                    && Filled(columns, grid, block.StartRow - 1).SequenceEqual(block.FilledAbove)
                    && Filled(columns, grid, block.StartRow).SequenceEqual(block.FilledAt)
                    ? block.StartRow
                    : null;

            var offset = block.StartRow - block.HeaderRow;
            if (block.StartRow >= firstRow && IsHeader(block.HeaderRow))
                return block.StartRow;

            // Две одинаковые шапки — неизвестно, какая из них нужна.
            List<int> found = [];
            for (var row = Math.Max(1, firstRow - offset); row <= grid.LastRow && found.Count < 2; row++)
                if (IsHeader(row))
                    found.Add(row);
            return found.Count == 1 ? found[0] + offset : null;

            bool IsHeader(int row) =>
                block.Header.All(h => grid.Text(row, h.Key).Equals(h.Value, StringComparison.OrdinalIgnoreCase));
        }

        private static (int Row, Dictionary<int, string> Texts) FindHeader(
            LayoutBlock block,
            LayoutBlock? previous,
            SheetGrid grid
        )
        {
            // У строк, которые не читаются, своих колонок нет: примета — текст самой строки («Контакты»).
            if (block.Pairs.Count == 0)
            {
                var texts = HeaderTexts(Enumerable.Range(1, Math.Min(grid.LastColumn, 20)), block.StartRow);
                return (texts.Count == 0 ? 0 : block.StartRow, texts);
            }

            var columns = block
                .Pairs.SelectMany(p => new[] { p.Article, p.Price ?? 0, p.Quantity ?? 0, p.Availability ?? 0 })
                .Where(c => c > 0)
                .Distinct()
                .ToList();

            // Первой могли отметить саму шапку.
            var first = block.Pairs.Any(p => ColumnMappingPriceList.IsStandard(grid.Text(block.StartRow, p.Article)))
                ? block.StartRow
                : block.StartRow - 1;
            for (var row = first; row >= Math.Max(1, block.StartRow - HeaderSearchRows); row--)
            {
                // Начались товары предыдущего блока: их значения меняются и приметой быть не могут.
                if (previous != null && row >= previous.StartRow && IsProduct(previous, row))
                    break;
                var texts = HeaderTexts(columns, row);
                if (texts.Count > 0)
                    return (row, texts);
            }
            return (0, []);

            // Текст с цифрами («Прайс на 12.11») в следующем файле будет другим.
            Dictionary<int, string> HeaderTexts(IEnumerable<int> from, int row) =>
                from.Select(c => (Column: c, Text: grid.Text(row, c)))
                    .Where(x => x.Text.Length > 0 && !x.Text.Any(char.IsDigit))
                    .ToDictionary(x => x.Column, x => x.Text);

            bool IsProduct(LayoutBlock owner, int row) =>
                owner.Pairs.Any(p =>
                    grid.Text(row, p.Article) is { Length: > 0 } text && !ColumnMappingPriceList.IsStandard(text)
                );
        }

        /// <summary>
        /// Колонки, по заполненности которых видна граница блоков: артикулы, а если у соседних блоков они те же,
        /// то и те значения, которые отличаются.
        /// </summary>
        private static List<int> BoundaryColumns(SheetLayout sheet)
        {
            var columns = sheet.Blocks.SelectMany(b => b.Pairs).Select(p => p.Article).ToHashSet();
            foreach (var (before, after) in sheet.Blocks.Zip(sheet.Blocks.Skip(1)))
            {
                var isSame = before.Pairs.Select(p => p.Article).ToHashSet().SetEquals(after.Pairs.Select(p => p.Article));
                if (!isSame)
                    continue;
                var values = Values(before).ToHashSet();
                values.SymmetricExceptWith(Values(after));
                columns.UnionWith(values);
            }
            return [.. columns.Order()];

            static IEnumerable<int> Values(LayoutBlock block) =>
                block.Pairs.SelectMany(p => new[] { p.Price ?? 0, p.Quantity ?? 0, p.Availability ?? 0 }).Where(c => c > 0);
        }

        private static List<int> Filled(List<int> columns, SheetGrid grid, int row) =>
            columns.FindAll(c => grid.IsFilled(row, c));
    }
}
