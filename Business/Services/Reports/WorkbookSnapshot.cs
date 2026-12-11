using Business.Extensions;
using Core.Consts;
using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Services.Reports
{
    /// <summary>
    /// Значения сопоставленных колонок целевых файлов на момент до запуска операций.
    /// Сравнение со снимком даёт список изменений, не трогая код самих операций.
    /// </summary>
    public sealed class WorkbookSnapshot
    {
        private readonly Dictionary<CellKey, CellValue> _values = [];

        private readonly List<SheetColumns> _sheets = [];

        internal IReadOnlyList<SheetColumns> Sheets => _sheets;

        internal readonly record struct CellValue(string? Text, decimal? Number);

        internal readonly record struct CellKey(IExcelSheet Sheet, int Row, int Column);

        internal sealed record SheetColumns(IExcelFile File, IExcelSheet Sheet, List<(int Index, string Name)> Columns);

        /// <summary>Значение до запуска; у ячейки, которая была пустой, — пустое.</summary>
        internal CellValue GetOld(IExcelSheet sheet, int row, int column) =>
            _values.GetValueOrDefault(new CellKey(sheet, row, column));

        public static WorkbookSnapshot Capture(IEnumerable<IExcelFile> files)
        {
            var snapshot = new WorkbookSnapshot();
            foreach (var file in files)
            foreach (var sheet in file.SheetList ?? [])
            {
                if (sheet.MappedHeaders is not { Count: > 0 } headers)
                    continue;
                var worksheet = sheet.GetWorksheet();
                if (worksheet?.Dimension == null)
                    continue;

                var columns = headers
                    .Values.Where(c => c > 0)
                    .Distinct()
                    .Select(c => (Index: c, Name: RunReportBuilder.ColumnName(sheet, c)))
                    .ToList();
                snapshot._sheets.Add(new SheetColumns(file, sheet, columns));
                foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
                foreach (var (index, name) in columns)
                {
                    // Пустые не храним: в лист, оформленный до последней строки, их входят миллионы.
                    var value = Read(worksheet, row, index, name);
                    if (!string.IsNullOrEmpty(value.Text))
                        snapshot._values[new CellKey(sheet, row, index)] = value;
                }
            }
            return snapshot;
        }

        internal static CellValue Read(ExcelWorksheet worksheet, int row, int column, string name)
        {
            // Пустую ячейку видно и без разбора значения; у скрытой объединением оно лежит в другой.
            if (worksheet.GetValue(row, column) == null && worksheet.MergedCells[row, column] == null)
                return default;

            // Число читается так же, как при переносе: по показанному тексту «1200 грн» и «1 200» не сравнить.
            var number =
                !RunReportBuilder.NumericColumns.Contains(name) ? null
                : name == ConstColumn.Discount ? worksheet.GetDiscountNumber(row, column)
                : worksheet.GetNumber(row, column);
            // Настоящую дату EPPlus может отдать номером дня — пользователю он ничего не скажет.
            var date =
                name is ConstColumn.DiscountFrom or ConstColumn.DiscountTo ? worksheet.GetDate(row, column, null) : null;
            return new CellValue(date?.ToString("dd.MM.yyyy") ?? worksheet.GetString(row, column), number);
        }
    }
}
