using System.Globalization;
using Business.Extensions;
using Core.Consts;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Storage;
using Core.Reports;

namespace Business.Services.Reports
{
    /// <summary>
    /// Собирает <see cref="RunReport"/>: сравнивает целевые файлы со снимком до запуска,
    /// ищет артикулы, которых нет в источниках, и ячейки с нечисловыми значениями.
    /// </summary>
    public class RunReportBuilder(
        IFileStorage fileStorage,
        IProductStorage productStorage,
        IDatabaseSearcher databaseSearcher
    )
    {
        private static readonly string[] NumericColumns =
        [
            ConstColumn.Price,
            ConstColumn.PriceOld,
            ConstColumn.Quantity,
            ConstColumn.Discount,
        ];

        public WorkbookSnapshot Capture() => WorkbookSnapshot.Capture(fileStorage.Target);

        /// <param name="before">Снимок до запуска операций.</param>
        /// <param name="checkSource">Проверять ли наличие артикулов в источниках
        /// (имеет смысл, только если запускались задачи, берущие данные из источников).</param>
        /// <param name="errors">Ошибки, собранные операциями.</param>
        public RunReport Build(WorkbookSnapshot before, bool checkSource, IEnumerable<string> errors)
        {
            var report = new RunReport();
            report.Errors.AddRange(errors);

            AddChanges(report, before);

            foreach (var file in fileStorage.Target)
            foreach (var sheet in file.SheetList ?? [])
                AddSkipped(report, file, sheet, checkSource && fileStorage.Source.Count > 0);

            return report;
        }

        private static void AddChanges(RunReport report, WorkbookSnapshot before)
        {
            foreach (var (key, oldValue) in before.Values)
            {
                var worksheet = key.Sheet.GetWorksheet();
                var newValue = worksheet.GetString(key.Row, key.Column);
                if (string.Equals(oldValue ?? string.Empty, newValue ?? string.Empty, StringComparison.Ordinal))
                    continue;

                var columnName = ColumnName(key.Sheet, key.Column);
                var articleColumn = key.Sheet.InitialHeadersTuple();
                var article = articleColumn > 0 ? worksheet.GetArticle(key.Row, articleColumn) : null;

                report.Changes.Add(
                    new CellChange(
                        key.File.FileLocation,
                        key.File.FileName,
                        key.Sheet.SheetName,
                        key.Row,
                        article,
                        columnName,
                        oldValue,
                        newValue,
                        PercentChange(oldValue, newValue)
                    )
                );
            }

            report.Changes.Sort(
                (a, b) =>
                    string.CompareOrdinal(a.FileName, b.FileName) is var f and not 0 ? f
                    : string.CompareOrdinal(a.SheetName, b.SheetName) is var s and not 0 ? s
                    : a.Row != b.Row ? a.Row.CompareTo(b.Row)
                    : string.CompareOrdinal(a.Column, b.Column)
            );
        }

        private void AddSkipped(RunReport report, IExcelFile file, IExcelSheet sheet, bool checkSource)
        {
            if (sheet.MappedHeaders is not { Count: > 0 } headers)
                return;
            var worksheet = sheet.GetWorksheet();
            if (worksheet?.Dimension == null)
                return;

            var articleColumn = sheet.InitialHeadersTuple();
            var numeric = NumericColumns
                .Where(headers.ContainsKey)
                .Select(name => (name, column: headers[name]))
                .Where(c => c.column > 0)
                .ToList();

            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var localArticle = articleColumn > 0 ? worksheet.GetArticle(row, articleColumn) : null;

                if (
                    checkSource
                    && articleColumn > 0
                    && string.IsNullOrWhiteSpace(localArticle)
                    && headers.Values.Any(c => c > 0 && c != articleColumn && !string.IsNullOrWhiteSpace(worksheet.GetString(row, c)))
                )
                    report.Skipped.Add(
                        new SkippedRow(
                            file.FileLocation,
                            file.FileName,
                            sheet.SheetName,
                            row,
                            null,
                            null,
                            null,
                            SkipReason.EmptyArticle
                        )
                    );

                if (checkSource && !string.IsNullOrWhiteSpace(localArticle) && file.ShopName != null)
                {
                    var article = databaseSearcher.SearchProduct(file.ShopName, localArticle);
                    if (productStorage.FindProduct(article) == null)
                        report.Skipped.Add(
                            new SkippedRow(
                                file.FileLocation,
                                file.FileName,
                                sheet.SheetName,
                                row,
                                localArticle,
                                null,
                                null,
                                SkipReason.NotFoundInSource
                            )
                        );
                }

                foreach (var (name, column) in numeric)
                {
                    var value = worksheet.GetString(row, column);
                    if (string.IsNullOrWhiteSpace(value) || TryParseNumber(value, out _))
                        continue;
                    report.Skipped.Add(
                        new SkippedRow(
                            file.FileLocation,
                            file.FileName,
                            sheet.SheetName,
                            row,
                            localArticle,
                            name,
                            value,
                            SkipReason.NotANumber
                        )
                    );
                }
            }
        }

        private static string ColumnName(IExcelSheet sheet, int column) =>
            sheet.MappedHeaders?.FirstOrDefault(h => h.Value == column).Key ?? column.ToString();

        internal static decimal? PercentChange(string? oldValue, string? newValue)
        {
            if (!TryParseNumber(oldValue, out var oldNumber) || !TryParseNumber(newValue, out var newNumber))
                return null;
            if (oldNumber == 0)
                return null;
            return Math.Round((newNumber - oldNumber) / oldNumber * 100, 1);
        }

        internal static bool TryParseNumber(string? value, out decimal number)
        {
            number = 0;
            if (string.IsNullOrWhiteSpace(value))
                return false;
            return decimal.TryParse(
                value.Trim().Replace(',', '.'),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out number
            );
        }
    }
}
