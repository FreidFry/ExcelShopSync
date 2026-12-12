using System.Globalization;
using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Operations;
using Core.Reports;

namespace Business.Services.Reports
{
    /// <summary>
    /// Собирает <see cref="RunReport"/> на том же проходе, что и задачи: сравнивает строки до и после них,
    /// ищет артикулы, которых нет в источниках, и ячейки с нечисловыми значениями.
    /// Порядок вызовов: <see cref="Begin"/>, для каждого листа <see cref="OpenSheet"/> … <see cref="CloseSheet"/>,
    /// в конце <see cref="Build"/>.
    /// </summary>
    public class RunReportBuilder(
        IFileStorage fileStorage,
        IProductStorage productStorage,
        IShopStorage shopStorage,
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

        // Товар без скидки — обычное дело, по строкам о нём не сообщаем. Но если скидок нет совсем, говорим об этом.
        private static readonly string[] DiscountColumns =
        [
            ConstColumn.Discount,
            ConstColumn.DiscountFrom,
            ConstColumn.DiscountTo,
        ];

        private IReadOnlyList<OperationInfo> _operations = [];

        // Колонки, значения которых выбранные задачи берут из источников.
        private List<string> _sourceColumns = [];

        // Артикулы сверяются с источниками, только если задачи что-то из них берут.
        private bool _checkSource;

        private SheetState? _sheet;

        private Lazy<SimilarArticles> _similar = new(() => new SimilarArticles([]));

        private readonly List<CellChange> _changes = [];

        // Странности изменённых строк.
        private readonly List<SkippedRow> _oddValues = [];

        // Подсказки к ненайденным артикулам.
        private readonly List<SkippedRow> _hints = [];

        private readonly List<SkippedRow> _skipped = [];

        private readonly List<SkippedRow> _withoutValue = [];
        private readonly HashSet<string> _columnsWithValue = [];

        // Файлы, в которых хотя бы один артикул нашёлся в источниках.
        private readonly HashSet<string> _filesWithFound = [];

        // Значения источников, которые не прочитались: (артикул, колонка).
        private readonly HashSet<(string?, string?)> _unread = [];

        /// <summary>Начинает новый отчёт. Источники к этому времени уже прочитаны.</summary>
        public void Begin(IReadOnlyList<OperationInfo> operations)
        {
            _operations = operations;
            _sourceColumns = [.. operations.SelectMany(o => o.SourceColumns).Distinct()];
            _checkSource = operations.Any(o => o.NeedsSource) && fileStorage.Source.Count > 0;
            _similar = new Lazy<SimilarArticles>(() => new SimilarArticles(productStorage.Articles));
            _sheet = null;
            _changes.Clear();
            _oddValues.Clear();
            _hints.Clear();
            _skipped.Clear();
            _withoutValue.Clear();
            _columnsWithValue.Clear();
            _filesWithFound.Clear();

            _unread.Clear();
            _unread.UnionWith(productStorage.Skipped.Select(s => (s.Article, s.Column)));
            // Законченная скидка не переносится целиком, а в «Пропущено» о ней одна запись.
            foreach (var expired in productStorage.Skipped.Where(s => s.Reason == SkipReason.ExpiredDiscount))
                _unread.UnionWith(DiscountColumns.Select(column => (expired.Article, (string?)column)));
        }

        public void OpenSheet(SheetContext sheet) => _sheet = new SheetState(sheet);

        /// <summary>Запоминает значения строк до задач.</summary>
        public void BeforeRows(IReadOnlyList<RowContext> rows) => _sheet!.Snapshot.Capture(rows);

        /// <summary>Находит, что задачи изменили и пропустили в этих строках.</summary>
        public void AfterRows(IReadOnlyList<RowContext> rows)
        {
            foreach (var row in rows)
            {
                AddChanges(_sheet!, row);
                AddSkipped(_sheet!, row);
            }
        }

        public void CloseSheet() => _sheet = null;

        /// <param name="errors">Ошибки, собранные задачами.</param>
        public RunReport Build(IEnumerable<string> errors)
        {
            var report = new RunReport();
            report.Errors.AddRange(errors);

            report.Changes.AddRange(_changes);
            report.Changes.Sort(
                (a, b) =>
                    string.CompareOrdinal(a.FileName, b.FileName) is var f and not 0 ? f
                    : string.CompareOrdinal(a.SheetName, b.SheetName) is var s and not 0 ? s
                    : a.Row != b.Row ? a.Row.CompareTo(b.Row)
                    : string.CompareOrdinal(a.Column, b.Column)
            );
            report.Warnings.AddRange(_oddValues);
            report.Warnings.AddRange(productStorage.Warnings);
            report.Skipped.AddRange(productStorage.Skipped);
            report.Skipped.AddRange(_skipped);

            foreach (var file in fileStorage.Target)
            {
                foreach (var operation in _operations)
                    CheckTaskColumns(report, file, operation);
                report.Warnings.AddRange(_hints.Where(h => h.FilePath == file.FileLocation));
                if (_changes.Any(c => c.FilePath == file.FileLocation))
                    foreach (var sheet in file.SheetList ?? [])
                        AddFormulaWarning(report, file, sheet);
            }
            AddWithoutValue(report);
            AddNothingFound(report);

            return report;
        }

        private sealed class SheetState(SheetContext context)
        {
            public SheetContext Context => context;

            public SheetSnapshot Snapshot { get; } = new(context);

            public List<(string Name, int Column)> Numeric { get; } =
                [.. NumericColumns.Select(name => (name, context.Column(name))).Where(c => c.Item2 > 0)];

            public Lazy<SimilarArticles> SimilarLinks { get; } = new(() => new SimilarArticles(context.GetLinkedArticles()));

            // Формат у колонки общий: одного примера на лист достаточно.
            public bool ZerosReported { get; set; }
        }

        private static SkippedRow CreateRow(
            SheetContext sheet,
            int row,
            string? article,
            string? column,
            string? value,
            SkipReason reason
        ) => new(sheet.File.FileLocation, sheet.File.FileName, sheet.Page.SheetName, row, article, column, value, reason);

        // Задача без нужной колонки молча ничего не делает: объясняем, чего не хватило.
        private void CheckTaskColumns(RunReport report, IExcelFile file, OperationInfo operation)
        {
            if (operation.Columns is not { } columns)
                return;

            var sheets = (file.SheetList ?? []).Select(s => s.MappedHeaders ?? []).ToList();
            var withArticle = sheets.Where(h => h.ContainsKey(ConstColumn.Article)).ToList();
            if (withArticle.Any(h => columns.Count == 0 || columns.Any(h.ContainsKey)))
                return;

            IReadOnlyList<string> missing = withArticle.Count == 0 ? [ConstColumn.Article] : columns;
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
            if (productStorage.EmptySources.Count > 0)
                return;
            foreach (var file in fileStorage.Target)
                if (
                    !_filesWithFound.Contains(file.FileLocation)
                    && report.Skipped.Any(s => s.FilePath == file.FileLocation && s.Reason == SkipReason.NotFoundInSource)
                )
                    report.Errors.Add(string.Format(localization.GetString("RunReport", "NoArticlesFound"), file.FileName));
        }

        private void AddChanges(SheetState state, RowContext row)
        {
            var sheet = state.Context;
            HashSet<string>? changed = null;
            // Обходим сами ячейки, а не снимок: в нём нет тех, что до запуска были пустыми.
            foreach (var (column, columnName) in state.Snapshot.Columns)
            {
                var oldValue = state.Snapshot.GetOld(row.Number, column);
                var newValue = state.Snapshot.GetNew(row.Number, column, columnName);
                if (string.Equals(oldValue.Text ?? string.Empty, newValue.Text ?? string.Empty, StringComparison.Ordinal))
                    continue;

                (changed ??= []).Add(columnName);
                _changes.Add(
                    new CellChange(
                        sheet.File.FileLocation,
                        sheet.File.FileName,
                        sheet.Page.SheetName,
                        row.Number,
                        row.Article,
                        columnName,
                        oldValue.Text,
                        newValue.Text,
                        PercentChange(oldValue.Number, newValue.Number)
                    )
                );
            }

            if (changed != null)
                AddOddValues(sheet, row, changed);
        }

        // Проверяются только строки, которые поменял этот запуск: странности самого файла — не его забота.
        private void AddOddValues(SheetContext sheet, RowContext row, HashSet<string> changed)
        {
            var worksheet = sheet.Worksheet;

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

            if (changed.Contains(ConstColumn.Discount) && Discount() is { } discount)
            {
                if (discount > 100)
                    Warn(ConstColumn.Discount, discount.ToString(CultureInfo.InvariantCulture), SkipReason.DiscountOver100);
                if (discount > 0 && Date(ConstColumn.DiscountTo) is { } end && end.Date < DateTime.Today)
                    Warn(ConstColumn.DiscountTo, $"{end:dd.MM.yyyy}", SkipReason.TargetDiscountEnded);
            }

            if (
                changed.Overlaps([ConstColumn.DiscountFrom, ConstColumn.DiscountTo])
                && Date(ConstColumn.DiscountFrom) is { } from
                && Date(ConstColumn.DiscountTo) is { } to
                && from > to
            )
                Warn(ConstColumn.DiscountFrom, $"{from:dd.MM.yyyy} – {to:dd.MM.yyyy}", SkipReason.DiscountDatesSwapped);

            decimal? Number(string name) =>
                sheet.Column(name) is > 0 and var column ? worksheet.GetNumber(row.Number, column) : null;

            decimal? Discount() =>
                sheet.Column(ConstColumn.Discount) is > 0 and var column
                    ? worksheet.GetDiscountNumber(row.Number, column)
                    : null;

            DateTime? Date(string name) =>
                sheet.Column(name) is > 0 and var column
                    ? worksheet.GetDate(row.Number, column, sheet.Template?.DataFormat)
                    : null;

            void Warn(string column, string value, SkipReason reason) =>
                _oddValues.Add(CreateRow(sheet, row.Number, row.Article, column, value, reason));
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
        private void AddNotFoundHint(SheetState state, int row, string article)
        {
            var sheet = state.Context;
            var similar = _similar.Value.Find(sheet.GetMasterArticle(article)) ?? _similar.Value.Find(article);
            if (similar != null)
                _hints.Add(CreateRow(sheet, row, article, ConstColumn.Article, similar, SkipReason.SimilarArticle));
            // Связь есть, но записана другими символами: товар искали не под основным артикулом.
            else if (state.SimilarLinks.Value.Find(article) is { } linked)
                _hints.Add(CreateRow(sheet, row, article, ConstColumn.Article, linked, SkipReason.SimilarLink));
            else if (!state.ZerosReported && sheet.Worksheet.GetHiddenZeros(row, sheet.ArticleColumn) is { } shown)
            {
                _hints.Add(CreateRow(sheet, row, article, ConstColumn.Article, shown, SkipReason.LeadingZeros));
                state.ZerosReported = true;
            }
        }

        private void AddSkipped(SheetState state, RowContext row)
        {
            var sheet = state.Context;
            var worksheet = sheet.Worksheet;

            if (_checkSource && sheet.ArticleColumn > 0)
            {
                if (row.Article is not { } article)
                {
                    if (HasOtherValues())
                        _skipped.Add(CreateRow(sheet, row.Number, null, null, null, SkipReason.EmptyArticle));
                }
                else if (row.Product is { } product)
                {
                    _filesWithFound.Add(sheet.File.FileLocation);
                    CheckValues(sheet, row.Number, article, product);
                }
                else
                {
                    _skipped.Add(CreateRow(sheet, row.Number, article, null, null, SkipReason.NotFoundInSource));
                    AddNotFoundHint(state, row.Number, article);
                }
            }

            foreach (var (name, column) in state.Numeric)
            {
                var value = worksheet.GetString(row.Number, column);
                var number =
                    name == ConstColumn.Discount
                        ? worksheet.GetDiscountNumber(row.Number, column)
                        : worksheet.GetNumber(row.Number, column);
                if (!string.IsNullOrWhiteSpace(value) && number == null)
                    _skipped.Add(CreateRow(sheet, row.Number, row.Article, name, value, SkipReason.NotANumber));
            }

            bool HasOtherValues() =>
                sheet.Page.MappedHeaders!.Values.Any(c =>
                    c > 0 && c != sheet.ArticleColumn && !string.IsNullOrWhiteSpace(worksheet.GetString(row.Number, c))
                );
        }

        private void CheckValues(SheetContext sheet, int row, string article, Product product)
        {
            foreach (var column in _sourceColumns)
            {
                if (sheet.Column(column) == 0)
                    continue;
                // Значение есть, но не прочиталось — об этом уже сказано с указанием строки источника.
                if (product.HasValue(column) || _unread.Contains((product.Article, column)))
                    _columnsWithValue.Add(column);
                else
                    _withoutValue.Add(CreateRow(sheet, row, article, column, null, SkipReason.NoValueInSource));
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
        }

        internal static string ColumnName(IExcelSheet sheet, int column) =>
            sheet.MappedHeaders?.FirstOrDefault(h => h.Value == column).Key ?? column.ToString();

        internal static decimal? PercentChange(decimal? oldValue, decimal? newValue) =>
            oldValue is null or 0 || newValue is null
                ? null
                : Math.Round((newValue.Value - oldValue.Value) / oldValue.Value * 100, 1);
    }
}
