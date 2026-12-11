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
        internal static readonly string[] NumericColumns =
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
            report.Warnings.AddRange(productStorage.Warnings);
            _unread.UnionWith(productStorage.Skipped.Select(s => (s.Article, s.Column)));
            // Законченная скидка не переносится целиком, а в «Пропущено» о ней одна запись.
            foreach (var expired in productStorage.Skipped.Where(s => s.Reason == SkipReason.ExpiredDiscount))
                _unread.UnionWith(DiscountColumns.Select(column => (expired.Article, (string?)column)));
            _similar = new Lazy<SimilarArticles>(() => new SimilarArticles(productStorage.Articles));

            foreach (var file in fileStorage.Target)
            {
                foreach (var operation in operations ?? [])
                    CheckTaskColumns(report, file, operation);
                foreach (var sheet in file.SheetList ?? [])
                    AddSkipped(report, file, sheet, checkSource && fileStorage.Source.Count > 0);
                if (report.Changes.Any(c => c.FilePath == file.FileLocation))
                    foreach (var sheet in file.SheetList ?? [])
                        AddFormulaWarning(report, file, sheet);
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

        private void AddChanges(RunReport report, WorkbookSnapshot before)
        {
            Dictionary<(IExcelFile File, IExcelSheet Sheet, int Row), HashSet<string>> changed = [];
            // Обходим сами ячейки, а не снимок: в нём нет тех, что до запуска были пустыми.
            foreach (var (file, sheet, sheetColumns) in before.Sheets)
            {
                var worksheet = sheet.GetWorksheet();
                var articleColumn = sheet.InitialHeadersTuple();
                foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
                foreach (var (column, columnName) in sheetColumns)
                {
                    var oldValue = before.GetOld(sheet, row, column);
                    var newValue = WorkbookSnapshot.Read(worksheet, row, column, columnName);
                    if (string.Equals(oldValue.Text ?? string.Empty, newValue.Text ?? string.Empty, StringComparison.Ordinal))
                        continue;

                    var article = articleColumn > 0 ? worksheet.GetArticle(row, articleColumn) : null;

                    var changedRow = (file, sheet, row);
                    if (!changed.TryGetValue(changedRow, out var columns))
                        changed[changedRow] = columns = [];
                    columns.Add(columnName);

                    report.Changes.Add(
                        new CellChange(
                            file.FileLocation,
                            file.FileName,
                            sheet.SheetName,
                            row,
                            article,
                            columnName,
                            oldValue.Text,
                            newValue.Text,
                            PercentChange(oldValue.Number, newValue.Number)
                        )
                    );
                }
            }

            report.Changes.Sort(
                (a, b) =>
                    string.CompareOrdinal(a.FileName, b.FileName) is var f and not 0 ? f
                    : string.CompareOrdinal(a.SheetName, b.SheetName) is var s and not 0 ? s
                    : a.Row != b.Row ? a.Row.CompareTo(b.Row)
                    : string.CompareOrdinal(a.Column, b.Column)
            );

            foreach (var ((file, sheet, row), columns) in changed)
                AddOddValues(report, file, sheet, row, columns);
        }

        // Проверяются только строки, которые поменял этот запуск: странности самого файла — не его забота.
        private void AddOddValues(RunReport report, IExcelFile file, IExcelSheet sheet, int row, HashSet<string> changed)
        {
            var headers = sheet.MappedHeaders ?? [];
            var worksheet = sheet.GetWorksheet();

            if (changed.Contains(ConstColumn.Price) && Number(ConstColumn.Price) == 0)
                Warn(ConstColumn.Price, "0", SkipReason.ZeroPrice);

            if (
                changed.Overlaps([ConstColumn.Price, ConstColumn.PriceOld])
                && Number(ConstColumn.PriceOld) is { } old and > 0
                && Number(ConstColumn.Price) is { } price
                && old < price
            )
                Warn(
                    ConstColumn.PriceOld,
                    string.Create(CultureInfo.InvariantCulture, $"{old} < {price}"),
                    SkipReason.OldPriceBelowPrice
                );

            if (
                changed.Contains(ConstColumn.Discount)
                && headers.TryGetValue(ConstColumn.Discount, out var discountColumn)
                && worksheet.GetDiscountNumber(row, discountColumn) is { } discount and > 100
            )
                Warn(ConstColumn.Discount, discount.ToString(CultureInfo.InvariantCulture), SkipReason.DiscountOver100);

            if (
                changed.Contains(ConstColumn.Discount)
                && headers.TryGetValue(ConstColumn.Discount, out var column)
                && worksheet.GetDiscountNumber(row, column) > 0
                && Date(ConstColumn.DiscountTo) is { } end
                && end.Date < DateTime.Today
            )
                Warn(ConstColumn.DiscountTo, $"{end:dd.MM.yyyy}", SkipReason.TargetDiscountEnded);

            if (
                changed.Overlaps([ConstColumn.DiscountFrom, ConstColumn.DiscountTo])
                && Date(ConstColumn.DiscountFrom) is { } from
                && Date(ConstColumn.DiscountTo) is { } to
                && from > to
            )
                Warn(ConstColumn.DiscountFrom, $"{from:dd.MM.yyyy} – {to:dd.MM.yyyy}", SkipReason.DiscountDatesSwapped);

            decimal? Number(string column) =>
                headers.TryGetValue(column, out var index) && index > 0 ? worksheet.GetNumber(row, index) : null;

            DateTime? Date(string column) =>
                headers.TryGetValue(column, out var index) && index > 0
                    ? worksheet.GetDate(row, index, shopStorage.GetShopMapping(file.ShopName ?? string.Empty)?.DataFormat)
                    : null;

            void Warn(string column, string value, SkipReason reason)
            {
                var articleColumn = sheet.InitialHeadersTuple();
                var article = articleColumn > 0 ? worksheet.GetArticle(row, articleColumn) : null;
                report.Warnings.Add(
                    new SkippedRow(file.FileLocation, file.FileName, sheet.SheetName, row, article, column, value, reason)
                );
            }
        }

        // EPPlus формулы не пересчитывает: до пересохранения в Excel в файле остаётся результат от прежних значений.
        // Одна запись на лист: формула обычно повторяется в каждой строке.
        private static void AddFormulaWarning(RunReport report, IExcelFile file, IExcelSheet sheet)
        {
            var worksheet = sheet.GetWorksheet();
            if (worksheet.Dimension == null)
                return;

            foreach (var cell in worksheet.Cells[worksheet.Dimension.Address])
            {
                if (string.IsNullOrEmpty(cell.Formula))
                    continue;

                var (row, column) = (cell.Start.Row, cell.Start.Column);
                var articleColumn = sheet.InitialHeadersTuple();
                var article = articleColumn > 0 ? worksheet.GetArticle(row, articleColumn) : null;
                var header =
                    sheet.MappedHeaders?.FirstOrDefault(h => h.Value == column).Key
                    ?? sheet.UnmappedHeaders?.FirstOrDefault(h => h.Value == column).Key;
                report.Warnings.Add(
                    new SkippedRow(
                        file.FileLocation,
                        file.FileName,
                        sheet.SheetName,
                        row,
                        article,
                        header,
                        $"{cell.Start.Address}: ={cell.Formula}",
                        SkipReason.FormulaNotRecalculated
                    )
                );
                return;
            }
        }

        // Совпадение артикулов строгое, поэтому похожий не подставляется — только подсказывается.
        private void AddNotFoundHint(
            RunReport report,
            IExcelFile file,
            IExcelSheet sheet,
            int row,
            int articleColumn,
            string localArticle,
            string article,
            ref bool zerosReported
        )
        {
            var similar = _similar.Value.Find(article) ?? _similar.Value.Find(localArticle);
            SkipReason reason;
            string? value;
            if (similar != null)
                (reason, value) = (SkipReason.SimilarArticle, similar);
            else if (!zerosReported && sheet.GetWorksheet().GetHiddenZeros(row, articleColumn) is { } shown)
            {
                (reason, value) = (SkipReason.LeadingZeros, shown);
                // Формат у колонки общий: одного примера на лист достаточно.
                zerosReported = true;
            }
            else
                return;

            report.Warnings.Add(
                new SkippedRow(file.FileLocation, file.FileName, sheet.SheetName, row, localArticle, ConstColumn.Article, value, reason)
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
            var zerosReported = false;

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
                    {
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
                        AddNotFoundHint(report, file, sheet, row, articleColumn, localArticle, article, ref zerosReported);
                    }
                }

                foreach (var (name, column) in numeric)
                {
                    var value = worksheet.GetString(row, column);
                    var number =
                        name == ConstColumn.Discount
                            ? worksheet.GetDiscountNumber(row, column)
                            : worksheet.GetNumber(row, column);
                    if (string.IsNullOrWhiteSpace(value) || number != null)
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

        private Lazy<SimilarArticles> _similar = new(() => new SimilarArticles([]));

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
                        localization.GetColumnName(column.Key)
                    )
                );
            }
            _withoutValue.Clear();
            _columnsWithValue.Clear();
            _unread.Clear();
        }

        internal static string ColumnName(IExcelSheet sheet, int column) =>
            sheet.MappedHeaders?.FirstOrDefault(h => h.Value == column).Key ?? column.ToString();

        internal static decimal? PercentChange(decimal? oldValue, decimal? newValue) =>
            oldValue is null or 0 || newValue is null
                ? null
                : Math.Round((newValue.Value - oldValue.Value) / oldValue.Value * 100, 1);
    }
}
