using Business.Extensions;
using Business.Persistence.ShopData.Mappings;
using Business.Services.Operations;
using Business.Services.PriceLists;
using Core.Consts;
using Core.Entity;
using Core.Interfaces.Excel;
using Core.Objects;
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

        public FileDetails Read(string path)
        {
            var file = excelFileFactory.Create(path);
            try
            {
                var layout = priceLists.Find(file);
                // Размеченный файл магазина запуск тоже читает как прайс-лист.
                var isPriceList = string.IsNullOrEmpty(file.ShopName) || layout != null;
                return new FileDetails(
                    path,
                    Path.GetFileName(path),
                    string.IsNullOrEmpty(file.ShopName) ? null : file.ShopName,
                    file.ShopCandidates,
                    [.. file.SheetList.Select(sheet => Describe(sheet, isPriceList))],
                    layout
                );
            }
            finally
            {
                (file as IDisposable)?.Dispose();
            }
        }

        private static SheetDetails Describe(IExcelSheet sheet, bool isPriceList)
        {
            var worksheet = sheet.GetWorksheet();
            if (worksheet.Dimension == null)
                return new SheetDetails(sheet.SheetName, 0, 0, [], [], new Dictionary<Cell, (Cell, Cell)>());

            var mapped = sheet.MappedHeaders ?? [];
            var headerRow = worksheet.GetHeaderRow();
            var logical = mapped
                .GroupBy(pair => pair.Value)
                .ToDictionary(g => g.Key, g => g.First().Key);
            List<ColumnDetails> columns =
            [
                .. (sheet.UnmappedHeaders ?? [])
                    .OrderBy(h => h.Value)
                    .Select(h => new ColumnDetails(
                        h.Value,
                        ExcelCellAddress.GetColumnLetter(h.Value),
                        h.Key,
                        logical.GetValueOrDefault(h.Value),
                        headerRow
                    )),
            ];

            // Лист магазина без артикула запуск пропускает, а не читает как прайс-лист.
            if (
                isPriceList
                && !mapped.ContainsKey(ConstColumn.Article)
                && FindPriceListColumns(worksheet) is { Count: > 0 } priceList
            )
                (headerRow, columns) = (priceList[0].HeaderRow, priceList);

            var (cells, merges) = ReadCells(worksheet);
            return new SheetDetails(
                sheet.SheetName,
                headerRow,
                worksheet.Dimension.End.Row - headerRow,
                columns,
                cells,
                merges,
                HasRowsBelowPreview(worksheet)
            );
        }

        // По последней строке листа судить нельзя: ниже данных часто тянется пустое оформление.
        private static bool HasRowsBelowPreview(ExcelWorksheet worksheet) =>
            worksheet.Dimension.End is { Row: > PreviewRows } end
            && worksheet.Cells[PreviewRows + 1, 1, end.Row, end.Column].Any(cell => cell.Value != null);

        private static (List<List<string>> Cells, Dictionary<Cell, (Cell First, Cell Last)> Merges) ReadCells(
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

            Dictionary<Cell, (Cell First, Cell Last)> merges = [];
            if (values.Count == 0)
                return ([], merges);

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
                        merges[new (row, column)] = (new (start.Row, start.Column), new (end.Row, end.Column));
                    }
            }
            return (cells, merges);
        }

        /// <summary>Колонки всех блоков прайс-листа; пусто, если артикул по заголовкам не найден.</summary>
        private static List<ColumnDetails> FindPriceListColumns(ExcelWorksheet worksheet)
        {
            List<ColumnDetails> columns = [];
            foreach (var (headerRows, pairs) in FindHeaderBlocks(worksheet))
            {
                var logical = GetLogicalColumns(pairs);
                var headers = headerRows
                    .SelectMany(worksheet.GetRowTexts)
                    .Select(h => (Text: h.Text.Trim(), h.Column))
                    .Where(h => h.Text.Length > 0)
                    .GroupBy(h => h.Column)
                    .OrderBy(g => g.Key);

                var isFirst = columns.Count == 0;
                foreach (var header in headers)
                {
                    var name = logical.GetValueOrDefault(header.Key);
                    // Шапка обычно повторяется перед каждым блоком: ниже первой важны только новые места колонок.
                    if (!isFirst && (name == null || columns.Exists(c => c.Number == header.Key && c.LogicalColumn == name)))
                        continue;

                    // В шапке из нескольких строк показываем тот заголовок, по которому колонка узнана.
                    var text = header.LastOrDefault(h => ColumnMappingPriceList.FindHeaders([h]).Exists(f => f.Name == name)).Text;
                    columns.Add(
                        new ColumnDetails(
                            header.Key,
                            ExcelCellAddress.GetColumnLetter(header.Key),
                            text ?? header.First().Text,
                            name,
                            headerRows[^1]
                        )
                    );
                }
            }
            return columns;
        }

        /// <summary>Шапки прайс-листа: строки заголовков, между которыми нет данных, — одна шапка.</summary>
        private static List<(List<int> Rows, IReadOnlyList<ColumnPair> Pairs)> FindHeaderBlocks(ExcelWorksheet worksheet)
        {
            List<(List<int> Rows, IReadOnlyList<ColumnPair> Pairs)> blocks = [];
            foreach (var row in FetchProductPriceList.ReadRows(worksheet).Where(r => r.IsHeader))
            {
                if (row.StartsBlock)
                    blocks.Add(([], []));
                blocks[^1].Rows.Add(row.Row);
                blocks[^1] = (blocks[^1].Rows, row.Pairs);
            }
            // Без артикула колонки ничего не значат.
            blocks.RemoveAll(b => b.Pairs.Count == 0);
            return blocks;
        }

        private static Dictionary<int, string> GetLogicalColumns(IReadOnlyList<ColumnPair> pairs)
        {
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
            return logical;
        }
    }
}
