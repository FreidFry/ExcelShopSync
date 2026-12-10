using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using OfficeOpenXml;

namespace Business.Extensions
{
    public static class ExcelPageExtensions
    {
        /// <summary>
        /// Определяет магазин листа по совпадению заголовков с шаблонами. Полное совпадение — сразу ответ,
        /// иначе шаблон с наибольшим числом общих заголовков; пустая строка — ничего не подошло.
        /// </summary>
        public static string GetShop(this IExcelSheet? page, IShopStorage shopStorage)
        {
            var headers = page?.UnmappedHeaders;
            if (headers == null || headers.Count == 0)
                return string.Empty;

            var pageKeys = headers.Keys;
            var headerCount = headers.Count;

            string bestShop = string.Empty;
            int maxScore = 0;

            foreach (var shopKey in shopStorage.GetShopNames())
            {
                var shopColumn = shopStorage.GetShopMapping(shopKey)?.UnmappedHeaders;
                if (shopColumn == null || shopColumn.Count == 0)
                    continue;

                var score = pageKeys.Intersect(shopColumn).Count();

                if (score == headerCount)
                    return shopKey;

                if (score > maxScore)
                {
                    maxScore = score;
                    bestShop = shopKey;
                }
            }
            return maxScore > 0 ? bestShop : string.Empty;
        }

        public static ExcelWorksheet GetWorksheet(this IExcelSheet page) =>
            ExcelTypedBridge.AsWorksheet(page);

        public static IEnumerable<int> GetFullRowRangeWithoutFirstRow(
            this ExcelWorksheet? worksheet
        ) => worksheet.GetFullRowRange(skipFirstRow: true);

        /// <summary>
        /// Номера строк листа. Обход идёт через <see cref="RunContext.Track"/>: там проверяется отмена
        /// и отправляется прогресс, поэтому операции должны перебирать строки только так.
        /// </summary>
        public static IEnumerable<int> GetFullRowRange(
            this ExcelWorksheet? worksheet,
            bool skipFirstRow = false
        )
        {
            if (worksheet == null)
                return [];
            var start = worksheet.Dimension.Start.Row + (skipFirstRow ? 1 : 0);
            var end = worksheet.Dimension.End.Row;
            var rows = end - start + 1;

            return RunContext.Track(Enumerable.Range(start, Math.Max(rows, 0)), Math.Max(rows, 0));
        }

        /// <summary>
        /// Значения строки → номер колонки (повторяющееся значение — первая колонка).
        /// <c>null</c> для пустой строки — так вызывающий отличает её от строки без подходящих заголовков.
        /// </summary>
        public static Dictionary<string, int>? GetRowValueColumnMap(
            this ExcelWorksheet worksheet,
            int fromRow
        )
        {
            var toColumn = worksheet.Dimension.End.Column;
            var range = worksheet.Cells[fromRow, 1, fromRow, toColumn];
            var hasEmpty = range.Any(cell => cell.Value != null);

            if (!hasEmpty)
                return null;
            return range
                .Where(cell => !string.IsNullOrWhiteSpace(cell.Value?.ToString()))
                .GroupBy(cell => cell.Value.ToString())
                .ToDictionary(g => g.Key, g => g.First().Start.Column)!;
        }
    }
}
