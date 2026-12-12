using Avalonia.Controls;
using Avalonia.Interactivity;
using Business.Extensions;
using Core.Interfaces.Common;
using Core.Reports;

namespace Ui.Windows
{
    /// <summary>
    /// Показывает изменения запуска до сохранения: «было → стало», пропущенные строки и ошибки.
    /// Закрывается с <c>true</c> только по кнопке «Сохранить».
    /// </summary>
    public partial class RunPreviewWindow : Window
    {
        /// <summary>Изменения от этой доли (в %) выделяются цветом.</summary>
        public const decimal BigChangePercent = 50;

        private const string Resource = "RunReport";

        // Для дизайнера Avalonia.
        public RunPreviewWindow()
        {
            InitializeComponent();
        }

        public RunPreviewWindow(RunReport report, ILocalizationService localization)
            : this()
        {
            string L(string key) => localization.GetString(Resource, key);

            PreviewLabels Labels(string countKey) =>
                new(L("GroupFile"), L("GroupSheet"), L("GroupArticle"), L("NoArticle"), L(countKey), L("GroupMax"));

            var changes = report.Changes.Select(c => c with { Column = localization.GetColumnName(c.Column) }).ToList();
            List<SkippedRow> WithColumnNames(IEnumerable<SkippedRow> rows) =>
                [.. rows.Select(s => s.Column == null ? s : s with { Column = localization.GetColumnName(s.Column) })];

            string Reason(SkipReason reason) => reason switch
            {
                SkipReason.NotFoundInSource => L("ReasonNotFound"),
                SkipReason.NotANumber => L("ReasonNotANumber"),
                SkipReason.EmptyArticle => L("ReasonEmptyArticle"),
                SkipReason.UnknownAvailability => L("ReasonUnknownAvailability"),
                SkipReason.BadSourceNumber => L("ReasonBadSourceNumber"),
                SkipReason.BadSourceDate => L("ReasonBadSourceDate"),
                SkipReason.DuplicateArticle => L("ReasonDuplicateArticle"),
                SkipReason.NoValueInSource => L("ReasonNoValueInSource"),
                SkipReason.ExpiredDiscount => L("ReasonExpiredDiscount"),
                SkipReason.ZeroPrice => L("ReasonZeroPrice"),
                SkipReason.DiscountOver100 => L("ReasonDiscountOver100"),
                SkipReason.OldPriceBelowPrice => L("ReasonOldPriceBelowPrice"),
                SkipReason.DiscountDatesSwapped => L("ReasonDiscountDatesSwapped"),
                SkipReason.SimilarArticle => L("ReasonSimilarArticle"),
                SkipReason.SimilarLink => L("ReasonSimilarLink"),
                SkipReason.LeadingZeros => L("ReasonLeadingZeros"),
                SkipReason.AmbiguousStatus => L("ReasonAmbiguousStatus"),
                SkipReason.TargetDiscountEnded => L("ReasonTargetDiscountEnded"),
                SkipReason.FormulaNotRecalculated => L("ReasonFormulaNotRecalculated"),
                _ => reason.ToString(),
            };

            Changes = new PreviewPage<CellChange>(
                changes,
                items => PreviewTree.ForChanges(items, Labels("GroupChanges")).Visible,
                c => [c.Article, c.OldValue, c.NewValue],
                [
                    PreviewFilter<CellChange>.By(changes, L("FilterAllFiles"), c => c.FilePath, c => c.FileName),
                    PreviewFilter<CellChange>.By(changes, L("FilterAllColumns"), c => c.Column, c => c.Column),
                    new(
                        changes,
                        L("FilterAllChanges"),
                        [
                            (L("FilterUp"), c => c.PercentChange > 0),
                            (L("FilterDown"), c => c.PercentChange < 0),
                            (
                                string.Format(L("FilterBig"), BigChangePercent),
                                c => c.PercentChange is { } p && Math.Abs(p) >= BigChangePercent
                            ),
                        ]
                    ),
                ],
                L("FilterFound")
            );
            PreviewPage<SkippedRow> RowsPage(List<SkippedRow> rows, string countKey) =>
                new(
                    rows,
                    items => PreviewTree.ForSkipped(items, Reason, Labels(countKey)).Visible,
                    s => [s.Article, s.Value],
                    [
                        PreviewFilter<SkippedRow>.By(rows, L("FilterAllReasons"), s => s.Reason.ToString(), s => Reason(s.Reason)),
                        PreviewFilter<SkippedRow>.By(rows, L("FilterAllFiles"), s => s.FilePath, s => s.FileName),
                        PreviewFilter<SkippedRow>.By(rows, L("FilterAllColumns"), s => s.Column, s => s.Column!),
                    ],
                    L("FilterFound")
                );
            Warnings = RowsPage(WithColumnNames(report.Warnings), "GroupWarnings");
            Skipped = RowsPage(WithColumnNames(report.Skipped), "GroupSkipped");
            Errors = new PreviewPage<string>(report.Errors, items => items.ToList(), e => [e], [], L("FilterFound"));

            SummaryText = string.Format(
                L("Summary"),
                report.Changes.Count,
                report.Skipped.Count,
                report.Errors.Count,
                report.Warnings.Count
            );
            WarningsHeader = $"⚠ {L("TabWarnings")} ({report.Warnings.Count})";
            ChangesHeader = $"{L("TabChanges")} ({report.Changes.Count})";
            SkippedHeader = $"{L("TabSkipped")} ({report.Skipped.Count})";
            ErrorsHeader = $"{L("TabErrors")} ({report.Errors.Count})";

            var total = localization.GetDuration(report.WorkTime);
            TimeHeader = $"{L("TabTime")} ({total})";
            TotalTime = total;
            Times = [.. report.Times.Select(t => new TimeRow(t.Name, localization.GetDuration(t.Time), t.IsWaiting))];

            DataContext = this;
        }

        public PreviewPage? Changes { get; }
        public PreviewPage? Warnings { get; }
        public string WarningsHeader { get; } = string.Empty;
        public PreviewPage? Skipped { get; }
        public PreviewPage? Errors { get; }
        public string SummaryText { get; } = string.Empty;
        public string ChangesHeader { get; } = string.Empty;
        public string SkippedHeader { get; } = string.Empty;
        public string ErrorsHeader { get; } = string.Empty;

        public string TimeHeader { get; } = string.Empty;
        public string TotalTime { get; } = string.Empty;
        public IReadOnlyList<TimeRow> Times { get; } = [];

        /// <summary><c>true</c>, если нажата «Сохранить».</summary>
        public bool Confirmed { get; private set; }

        private void OnSave(object? sender, RoutedEventArgs e)
        {
            Confirmed = true;
            Close(true);
        }

        private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
    }
}
