using Business.Persistence.ShopData.Mappings;
using Core.Entity;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using OfficeOpenXml;

namespace Business.Extensions
{
    public static class ExcelPageExtensions
    {
        /// <summary>
        /// Магазины, шаблоны которых подходят листу, с числом общих заголовков.
        /// Случайные совпадения («Артикул» есть и в прайс-листе) не считаются: см. <see cref="IsConvincing"/>.
        /// </summary>
        public static IEnumerable<(string Shop, int Score)> GetMatchingShops(
            this IExcelSheet? page,
            IShopStorage shopStorage
        )
        {
            var headers = page?.UnmappedHeaders;
            if (headers == null || headers.Count == 0)
                yield break;

            foreach (var shopKey in shopStorage.GetShopNames())
            {
                var shopColumn = shopStorage.GetShopMapping(shopKey)?.UnmappedHeaders;
                if (shopColumn == null || shopColumn.Count == 0)
                    continue;

                var common = headers.Keys.Intersect(shopColumn).ToList();
                if (IsConvincing(common, headers.Count, shopColumn.Count))
                    yield return (shopKey, common.Count);
            }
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
            // У пустого листа нет Dimension.
            if (worksheet?.Dimension == null)
                return [];
            var start = skipFirstRow ? worksheet.GetHeaderRow() + 1 : worksheet.Dimension.Start.Row;
            var end = worksheet.Dimension.End.Row;
            var rows = end - start + 1;

            return RunContext.Track(Enumerable.Range(start, Math.Max(rows, 0)), Math.Max(rows, 0));
        }

        /// <summary>
        /// Первая заполненная строка непустого листа. Dimension для этого не годится: в него входят и пустые
        /// ячейки с оформлением.
        /// </summary>
        public static int GetHeaderRow(this ExcelWorksheet worksheet)
        {
            // Ячейки диапазона EPPlus перебирает по строкам, и только существующие.
            foreach (var cell in worksheet.Cells[worksheet.Dimension.Address])
                if (!string.IsNullOrWhiteSpace(cell.Value?.ToString()))
                    return cell.Start.Row;
            return worksheet.Dimension.Start.Row;
        }

        public static SheetGrid ToGrid(this IExcelSheet page)
        {
            var worksheet = page.GetWorksheet();
            var end = worksheet.Dimension?.End;
            return new SheetGrid(page.SheetName, end?.Row ?? 0, end?.Column ?? 0, worksheet.GetString);
        }

        /// <summary>Непустые значения строки слева направо.</summary>
        public static IEnumerable<(string Text, int Column)> GetRowTexts(this ExcelWorksheet worksheet, int row)
        {
            foreach (var cell in worksheet.Cells[row, 1, row, worksheet.Dimension.End.Column])
                if (cell.Value?.ToString() is { Length: > 0 } text)
                    yield return (text, cell.Start.Column);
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
                // Пробелы по краям в Excel не видны: из-за них колонка не находилась без всякого сообщения.
                .GroupBy(cell => cell.Value.ToString()!.Trim())
                .ToDictionary(g => g.Key, g => g.First().Start.Column);
        }
    }
}
