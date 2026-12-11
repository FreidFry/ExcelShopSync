using System.Globalization;
using Business.Extensions;
using Core.Consts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Operations;
using Core.Properties;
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
        IDatabaseSearcher databaseSearcher,
        IShopStorage shopStorage,
        ProductProcessingOptions options,
        ILocalizationService localization
    )
    {
        private static readonly string[] NumericColumns =
        [
            ConstColumn.Price,
            ConstColumn.PriceOld,
            ConstColumn.Quantity,
            ConstColumn.Discount,
        ];

        private static readonly (string Operation, string Column, Func<Product, bool> HasValue)[] SourceValues =
        [
            (OperationIds.SyncPrices, ConstColumn.Price, p => p.Price != null),
            (OperationIds.SyncAvailability, ConstColumn.Availability, p => p.Availability != null),
            (OperationIds.SyncQuantities, ConstColumn.Quantity, p => p.Quantity != null),
            (OperationIds.SyncDiscounts, ConstColumn.Discount, p => p.Discount != null),
            (OperationIds.SyncDiscountDate, ConstColumn.DiscountFrom, p => p.DiscountFrom != null),
            (OperationIds.SyncDiscountDate, ConstColumn.DiscountTo, p => p.DiscountTo != null),
        ];

        // Товар без скидки — обычное дело, по строкам о нём не сообщаем. Но если скидок нет совсем, говорим об этом.
        private static readonly string[] DiscountColumns =
        [
            ConstColumn.Discount,
            ConstColumn.DiscountFrom,
            ConstColumn.DiscountTo,
        ];

        // Что задача меняет в целевом файле: кроме артикула нужна хотя бы одна из колонок (пусто — только артикул).
        private static readonly Dictionary<string, string[]> TaskColumns = new()
        {
            [OperationIds.SyncPrices] = [ConstColumn.Price],
            [OperationIds.IncreasePrices] = [ConstColumn.Price],
            [OperationIds.SyncAvailability] = [ConstColumn.Availability],
            [OperationIds.SyncQuantities] = [ConstColumn.Quantity],
            [OperationIds.SyncDiscounts] = [ConstColumn.Discount],
            [OperationIds.SyncDiscountDate] = [ConstColumn.DiscountFrom, ConstColumn.DiscountTo],
            [OperationIds.FindMissingProducts] = [],
            [OperationIds.ZeroMissingStock] = [ConstColumn.Availability, ConstColumn.Quantity],
        };

        public WorkbookSnapshot Capture() => WorkbookSnapshot.Capture(fileStorage.Target);

        /// <param name="before">Снимок до запуска операций.</param>
        /// <param name="checkSource">Проверять ли наличие артикулов в источниках
        /// (имеет смысл, только если запускались задачи, берущие данные из источников).</param>
        /// <param name="errors">Ошибки, собранные операциями.</param>
        /// <param name="operations">Запущенные задачи: о тех, которым нечего было менять, сообщается в ошибках.</param>
        public RunReport Build(
            WorkbookSnapshot before,
            bool checkSource,
            IEnumerable<string> errors,
            IReadOnlyList<OperationInfo>? operations = null
        )
        {
            var report = new RunReport();
            report.Errors.AddRange(errors);

            AddChanges(report, before);
            report.Skipped.AddRange(productStorage.Skipped);
            _unread.UnionWith(productStorage.Skipped.Select(s => (s.Article, s.Column)));

            foreach (var file in fileStorage.Target)
            {
                foreach (var operation in operations ?? [])
                    CheckTaskColumns(report, file, operation);
                foreach (var sheet in file.SheetList ?? [])
                    AddSkipped(report, file, sheet, checkSource && fileStorage.Source.Count > 0);
            }
            AddWithoutValue(report);
            AddNothingFound(report);

            return report;
        }

        // Задача без нужной колонки молча ничего не делает: объясняем, чего не хватило.
        private void CheckTaskColumns(RunReport report, IExcelFile file, OperationInfo operation)
        {
            if (!TaskColumns.TryGetValue(operation.Id, out var columns))
                return;

            var sheets = (file.SheetList ?? []).Select(s => s.MappedHeaders ?? []).ToList();
            var withArticle = sheets.Where(h => h.ContainsKey(ConstColumn.Article)).ToList();
            if (withArticle.Any(h => columns.Length == 0 || columns.Any(h.ContainsKey)))
                return;

            string[] missing = withArticle.Count == 0 ? [ConstColumn.Article] : columns;
            var template = shopStorage.GetShopMapping(file.ShopName ?? string.Empty)?.GetColumns() ?? [];
            var headers = missing.Where(template.ContainsKey).Select(c => template[c]).ToList();
            report.Errors.Add(
                string.Format(
                    localization.GetString("RunReport", headers.Count == 0 ? "TaskNoColumnInTemplate" : "TaskNoColumnInFile"),
                    file.FileName,
                    TaskTitle(operation),
                    file.ShopName,
                    string.Join(", ", headers.Count == 0 ? missing.Select(localization.GetColumnName) : headers)
                )
            );
        }

        private string TaskTitle(OperationInfo operation)
        {
            var key = operation.TitleKey.Split('.', 2);
            return localization.GetString(key[0], key[1]);
        }

        // Если источник не прочитан вовсе, об этом уже сказано.
        private void AddNothingFound(RunReport report)
        {
            if (productStorage.EmptySources.Count == 0)
                foreach (var file in fileStorage.Target)
                    if (
                        !_filesWithFound.Contains(file.FileLocation)
                        && report.Skipped.Any(s => s.FilePath == file.FileLocation && s.Reason == SkipReason.NotFoundInSource)
                    )
                        report.Errors.Add(string.Format(localization.GetString("RunReport", "NoArticlesFound"), file.FileName));
            _filesWithFound.Clear();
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
                    var product = productStorage.FindProduct(article);
                    if (product != null)
                    {
                        _filesWithFound.Add(file.FileLocation);
                        CheckValues(file, sheet, headers, row, localArticle, product);
                    }
                    else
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
                    if (string.IsNullOrWhiteSpace(value) || worksheet.GetNumber(row, column) != null)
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

            foreach (var (row, column) in sheet.BlockedCells.Order())
                report.Skipped.Add(
                    new SkippedRow(
                        file.FileLocation,
                        file.FileName,
                        sheet.SheetName,
                        row,
                        articleColumn > 0 ? worksheet.GetArticle(row, articleColumn) : null,
                        ColumnName(sheet, column),
                        worksheet.GetString(row, column),
                        SkipReason.MergedCell
                    )
                );
        }

        private readonly List<SkippedRow> _withoutValue = [];
        private readonly HashSet<string> _columnsWithValue = [];

        // Файлы, в которых хотя бы один артикул нашёлся в источниках.
        private readonly HashSet<string> _filesWithFound = [];

        // Значения источников, которые не прочитались: (артикул, колонка).
        private readonly HashSet<(string?, string?)> _unread = [];

        private void CheckValues(
            IExcelFile file,
            IExcelSheet sheet,
            Dictionary<string, int> headers,
            int row,
            string localArticle,
            Product product
        )
        {
            foreach (var (operation, column, hasValue) in SourceValues)
            {
                if (!options.IsSelected(operation) || !headers.ContainsKey(column))
                    continue;
                if (hasValue(product))
                {
                    _columnsWithValue.Add(column);
                    continue;
                }
                // Значение есть, но не прочиталось — об этом уже сказано с указанием строки источника.
                if (_unread.Contains((product.Article, column)))
                {
                    _columnsWithValue.Add(column);
                    continue;
                }
                _withoutValue.Add(
                    new SkippedRow(
                        file.FileLocation,
                        file.FileName,
                        sheet.SheetName,
                        row,
                        localArticle,
                        column,
                        null,
                        SkipReason.NoValueInSource
                    )
                );
            }
        }

        // Если значения нет ни у одного товара, в источнике нет самой колонки: одно сообщение вместо тысяч строк.
        private void AddWithoutValue(RunReport report)
        {
            foreach (var column in _withoutValue.GroupBy(s => s.Column!))
            {
                var isDiscount = DiscountColumns.Contains(column.Key);
                if (_columnsWithValue.Contains(column.Key))
                {
                    if (!isDiscount)
                        report.Skipped.AddRange(column);
                    continue;
                }

                var reason =
                    isDiscount && fileStorage.Source.All(f => string.IsNullOrEmpty(f.ShopName)) ? "NoDiscountInPriceList"
                    : column.Key is ConstColumn.DiscountFrom or ConstColumn.DiscountTo ? "NoDatesInSources"
                    : "NoValuesInSources";
                report.Errors.Add(
                    string.Format(
                        localization.GetString("RunReport", reason),
                        localization.GetColumnName(column.Key),
                        options.MinDateActually.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
                    )
                );
            }
            _withoutValue.Clear();
            _columnsWithValue.Clear();
            _unread.Clear();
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
