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

        internal IReadOnlyDictionary<CellKey, CellValue> Values => _values;

        internal readonly record struct CellValue(string? Text, decimal? Number);

        internal readonly record struct CellKey(IExcelFile File, IExcelSheet Sheet, int Row, int Column);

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
                foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
                foreach (var column in columns)
                    snapshot._values[new CellKey(file, sheet, row, column.Index)] =
                        Read(worksheet, row, column.Index, column.Name);
            }
            return snapshot;
        }

        internal static CellValue Read(ExcelWorksheet worksheet, int row, int column, string name)
        {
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
