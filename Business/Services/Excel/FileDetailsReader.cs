using Business.Extensions;
using Business.Persistence.ShopData.Mappings;
using Core.Consts;
using Core.Entity;
using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Services.Excel
{
    public class FileDetailsReader(IExcelFileFactory excelFileFactory) : IFileDetailsReader
    {
        /// <summary>Сколько строк листа показывать: для проверки колонок хватает, а большие файлы не тормозят.</summary>
        public const int PreviewRows = 50;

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
                    [.. file.SheetList.Select(Describe)]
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
                return new SheetDetails(sheet.SheetName, 0, 0, [], []);

            var firstRow = worksheet.Dimension.Start.Row;
            var headerRow = firstRow;
            var headers = sheet.UnmappedHeaders ?? [];
            var mapped = sheet.MappedHeaders ?? [];

            // У магазина заголовки в первой строке; без артикула в ней это прайс-лист —
            // его заголовки ищем так же, как при загрузке товаров.
            if (!mapped.ContainsKey(ConstColumn.Article) && FindPriceListHeaders(worksheet) is { } priceList)
                (headerRow, headers, mapped) = priceList;

            var logical = mapped
                .GroupBy(pair => pair.Value)
                .ToDictionary(g => g.Key, g => g.First().Key);
            var columns = headers.OrderBy(pair => pair.Value).ToList();

            var lastRow = worksheet.Dimension.End.Row;
            List<List<string>> preview = [];
            for (var row = headerRow + 1; row <= Math.Min(lastRow, headerRow + PreviewRows); row++)
                preview.Add([.. columns.Select(c => worksheet.Cells[row, c.Value].Value?.ToString()?.Trim() ?? "")]);

            return new SheetDetails(
                sheet.SheetName,
                headerRow,
                lastRow - headerRow,
                [
                    .. columns.Select(c => new ColumnDetails(
                        ExcelCellAddress.GetColumnLetter(c.Value),
                        c.Key,
                        logical.GetValueOrDefault(c.Value)
                    )),
                ],
                preview
            );
        }

        private static (int Row, Dictionary<string, int> Headers, Dictionary<string, int> Mapped)? FindPriceListHeaders(
            ExcelWorksheet worksheet
        )
        {
            var start = worksheet.Dimension.Start.Row;
            var end = Math.Min(worksheet.Dimension.End.Row, start + HeaderSearchRows);
            for (var row = start; row <= end; row++)
            {
                var headers = worksheet.GetRowValueColumnMap(row);
                if (headers == null)
                    continue;

                Dictionary<string, int> mapped = [];
                foreach (var (column, names) in ColumnMappingPriceList.Template)
                {
                    if (names.FirstOrDefault(headers.ContainsKey) is { } name)
                        mapped[column] = headers[name];
                }
                if (mapped.ContainsKey(ConstColumn.Article))
                    return (row, headers, mapped);
            }
            return null;
        }
    }
}
