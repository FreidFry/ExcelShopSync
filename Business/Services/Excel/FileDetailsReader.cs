using Business.Extensions;
using Business.Persistence.ShopData.Mappings;
using Business.Services.PriceLists;
using Core.Consts;
using Core.Entity;
using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Services.Excel
{
    public class FileDetailsReader(IExcelFileFactory excelFileFactory, PriceListLayouts priceLists) : IFileDetailsReader
    {
        /// <summary>
        /// Сколько строк листа показывать: блоки прайс-листа бывают и далеко внизу, но на огромных листах окно
        /// не должно тормозить.
        /// </summary>
        public const int PreviewRows = 20000;

        private const int PreviewColumns = 100;

        // В прайс-листе над заголовками бывает «шапка»; дальше искать нет смысла — там уже товары.
        private const int HeaderSearchRows = 50;

        public FileDetails Read(string path)
        {
            var file = excelFileFactory.Create(path);
            try
            {
                return new FileDetails(
                    path,
                    Path.GetFileName(path),
                    string.IsNullOrEmpty(file.ShopName) ? null : file.ShopName,
                    file.ShopCandidates,
                    [.. file.SheetList.Select(Describe)],
                    priceLists.Find(file)
                );
            }
            finally
            {
                (file as IDisposable)?.Dispose();
            }
        }

        private static SheetDetails Describe(IExcelSheet sheet)
        {
            var worksheet = sheet.GetWorksheet();
            if (worksheet.Dimension == null)
                return new SheetDetails(sheet.SheetName, 0, 0, [], [], new Dictionary<(int, int), int>());

            var mapped = sheet.MappedHeaders ?? [];
            var headerRow = worksheet.Dimension.Start.Row;
            var logical = mapped
                .GroupBy(pair => pair.Value)
                .ToDictionary(g => g.Key, g => g.First().Key);
            var headers = (sheet.UnmappedHeaders ?? []).Select(pair => (pair.Key, pair.Value)).ToList();

            // У магазина заголовки в первой строке; без артикула в ней это прайс-лист —
            // его заголовки ищем так же, как при загрузке товаров.
            if (!mapped.ContainsKey(ConstColumn.Article) && FindPriceListHeaders(worksheet) is { } priceList)
                (headerRow, headers, logical) = priceList;

            var (cells, mergedInto) = ReadCells(worksheet);
            return new SheetDetails(
                sheet.SheetName,
                headerRow,
                worksheet.Dimension.End.Row - headerRow,
                [
                    .. headers
                        .OrderBy(h => h.Item2)
                        .Select(h => new ColumnDetails(
                            h.Item2,
                            ExcelCellAddress.GetColumnLetter(h.Item2),
                            h.Item1,
                            logical.GetValueOrDefault(h.Item2)
                        )),
                ],
                cells,
                mergedInto
            );
        }

        private static (List<List<string>> Cells, Dictionary<(int Row, int Column), int> MergedInto) ReadCells(
            ExcelWorksheet worksheet
        )
        {
            var lastRow = Math.Min(worksheet.Dimension.End.Row, PreviewRows);
            var lastColumn = Math.Min(worksheet.Dimension.End.Column, PreviewColumns);

            // Перебор диапазона отдаёт только существующие ячейки — пустые строки с оформлением ничего не стоят.
            List<(int Row, int Column, string Text)> values = [];
            foreach (var cell in worksheet.Cells[1, 1, lastRow, lastColumn])
                if (cell.Value?.ToString()?.Trim() is { Length: > 0 } text)
                    values.Add((cell.Start.Row, cell.Start.Column, text));

            Dictionary<(int, int), int> mergedInto = [];
            if (values.Count == 0)
                return ([], mergedInto);

            lastRow = values.Max(v => v.Row);
            lastColumn = values.Max(v => v.Column);
            List<List<string>> cells = [];
            for (var row = 0; row < lastRow; row++)
                cells.Add([.. Enumerable.Repeat(string.Empty, lastColumn)]);
            foreach (var (row, column, text) in values)
                cells[row - 1][column - 1] = text;

            foreach (var address in worksheet.MergedCells)
            {
                // Снятое объединение EPPlus оставляет в списке пустым.
                if (address == null)
                    continue;
                var (start, end) = (new ExcelAddress(address).Start, new ExcelAddress(address).End);
                for (var row = start.Row; row <= Math.Min(end.Row, lastRow); row++)
                    for (var column = start.Column; column <= Math.Min(end.Column, lastColumn); column++)
                    {
                        cells[row - 1][column - 1] = cells[start.Row - 1][start.Column - 1];
                        if (column > start.Column)
                            mergedInto[(row, column)] = start.Column;
                    }
            }
            return (cells, mergedInto);
        }

        private static (int Row, List<(string, int)> Headers, Dictionary<int, string> Logical)? FindPriceListHeaders(
            ExcelWorksheet worksheet
        )
        {
            var start = worksheet.Dimension.Start.Row;
            var end = Math.Min(worksheet.Dimension.End.Row, start + HeaderSearchRows);
            for (var row = start; row <= end; row++)
            {
                var headers = worksheet.GetRowTexts(row).Select(h => (h.Text.Trim(), h.Column)).ToList();
                var pairs = ColumnMappingPriceList.BuildPairs(ColumnMappingPriceList.FindHeaders(headers));
                if (pairs.Count == 0)
                    continue;

                Dictionary<int, string> logical = [];
                foreach (var pair in pairs)
                {
                    logical[pair.Article] = ConstColumn.Article;
                    if (pair.Price is { } price)
                        logical[price] = ConstColumn.Price;
                    if (pair.Quantity is { } quantity)
                        logical[quantity] = ConstColumn.Quantity;
                    if (pair.Availability is { } availability)
                        logical[availability] = ConstColumn.Availability;
                }
                return (row, headers, logical);
            }
            return null;
        }
    }
}
