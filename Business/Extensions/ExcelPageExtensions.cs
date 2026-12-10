using Business.Persistence.ShopData.Mappings;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using OfficeOpenXml;

namespace Business.Extensions
{
    public static class ExcelPageExtensions
    {
        /// <summary>
        /// Определяет магазин листа: шаблон с наибольшим числом общих заголовков. Пустая строка — ничего
        /// не подошло или одинаково подошли несколько шаблонов: угадывать нельзя, файл останется без изменений.
        /// Случайные совпадения («Артикул» есть и в прайс-листе) не считаются: см. <see cref="IsConvincing"/>.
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

                var common = pageKeys.Intersect(shopColumn).ToList();
                var score = common.Count;

                if (!IsConvincing(common, headerCount, shopColumn.Count))
                    continue;

                if (score > maxScore)
                {
                    maxScore = score;
                    bestShop = shopKey;
                }
                else if (score == maxScore)
                {
                    bestShop = string.Empty;
                }
            }
            return bestShop;
        }

        // Достаточно ли общих заголовков, чтобы считать лист файлом магазина, а не прайс-листом.
        private static bool IsConvincing(List<string> common, int pageCount, int shopCount)
        {
            // Найдена большая часть колонок магазина.
            if (common.Count * 2 > shopCount)
                return true;

            // У магазинов бывают десятки колонок, разных у разных категорий товаров, поэтому большинства
            // может и не набраться. Тогда смотрим на заголовки, которых в обычном прайс-листе нет.
            var distinctive = common.Count(header => !ColumnMappingPriceList.IsStandard(header));
            return distinctive >= 3 || (distinctive > 0 && common.Count == pageCount);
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
