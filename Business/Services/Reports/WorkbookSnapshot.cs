using Business.Extensions;
using Core.Interfaces.Excel;

namespace Business.Services.Reports
{
    /// <summary>
    /// Значения сопоставленных колонок целевых файлов на момент до запуска операций.
    /// Сравнение со снимком даёт список изменений, не трогая код самих операций.
    /// </summary>
    public sealed class WorkbookSnapshot
    {
        private readonly Dictionary<CellKey, string?> _values = [];

        internal IReadOnlyDictionary<CellKey, string?> Values => _values;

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

                var columns = headers.Values.Where(c => c > 0).Distinct().ToList();
                foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
                foreach (var column in columns)
                    snapshot._values[new CellKey(file, sheet, row, column)] =
                        worksheet.GetString(row, column);
            }
            return snapshot;
        }
    }
}
