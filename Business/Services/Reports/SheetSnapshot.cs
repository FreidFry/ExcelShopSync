using System.Globalization;
using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using OfficeOpenXml;

namespace Business.Services.Reports
{
    /// <summary>
    /// Значения сопоставленных колонок до того, как строку изменили задачи. Сравнение с ними даёт список
    /// изменений, не трогая код самих задач. Хранятся только строки, которые сейчас обрабатываются.
    /// </summary>
    internal sealed class SheetSnapshot(SheetContext sheet)
    {
        private readonly Dictionary<(int Row, int Column), CellValue> _values = [];

        internal readonly record struct CellValue(string? Text, decimal? Number);

        public List<(int Index, string Name)> Columns { get; } =
            [
                .. (sheet.Page.MappedHeaders ?? [])
                    .Values.Where(c => c > 0)
                    .Distinct()
                    .Select(c => (c, RunReportBuilder.ColumnName(sheet.Page, c))),
            ];

        public void Capture(IReadOnlyList<RowContext> rows)
        {
            _values.Clear();
            foreach (var row in rows)
            foreach (var (index, name) in Columns)
            {
                // Пустые не храним: объединение на весь лист делает одной группой и миллион оформленных строк.
                var value = Read(sheet.Worksheet, row.Number, index, name);
                if (!string.IsNullOrEmpty(value.Text))
                    _values[(row.Number, index)] = value;
            }
        }

        /// <summary>Значение до изменений; у ячейки, которая была пустой, — пустое.</summary>
        public CellValue GetOld(int row, int column) => _values.GetValueOrDefault((row, column));

        public CellValue GetNew(int row, int column, string name) => Read(sheet.Worksheet, row, column, name);

        private static CellValue Read(ExcelWorksheet worksheet, int row, int column, string name)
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
            // Без времени замена 10:00 на 18:00 того же дня не считалась бы изменением, и файл не сохранился бы.
            var dateFormat = date?.TimeOfDay == TimeSpan.Zero ? "dd.MM.yyyy" : "dd.MM.yyyy HH:mm:ss";
            return new CellValue(
                date?.ToString(dateFormat, CultureInfo.InvariantCulture) ?? worksheet.GetString(row, column),
                number
            );
        }
    }
}
