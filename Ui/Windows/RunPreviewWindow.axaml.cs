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

            Changes = PreviewTree.ForChanges(
                report.Changes.Select(c => c with { Column = localization.GetColumnName(c.Column) }),
                Labels("GroupChanges")
            );
            Skipped = PreviewTree.ForSkipped(
                report.Skipped.Select(s => s.Column == null ? s : s with { Column = localization.GetColumnName(s.Column) }),
                reason => reason switch
                {
                    SkipReason.NotFoundInSource => L("ReasonNotFound"),
                    SkipReason.NotANumber => L("ReasonNotANumber"),
                    SkipReason.EmptyArticle => L("ReasonEmptyArticle"),
                    SkipReason.UnknownAvailability => L("ReasonUnknownAvailability"),
                    SkipReason.BadSourceNumber => L("ReasonBadSourceNumber"),
                    SkipReason.MergedCell => L("ReasonMergedCell"),
                    SkipReason.BadSourceDate => L("ReasonBadSourceDate"),
                    SkipReason.DuplicateArticle => L("ReasonDuplicateArticle"),
                    SkipReason.NoValueInSource => L("ReasonNoValueInSource"),
                    _ => reason.ToString(),
                },
                Labels("GroupSkipped")
            );

            Errors = report.Errors;

            SummaryText = string.Format(L("Summary"), report.Changes.Count, report.Skipped.Count, Errors.Count);
            ChangesHeader = $"{L("TabChanges")} ({report.Changes.Count})";
            SkippedHeader = $"{L("TabSkipped")} ({report.Skipped.Count})";
            ErrorsHeader = $"{L("TabErrors")} ({Errors.Count})";

            DataContext = this;
        }

        public PreviewTree Changes { get; } = new();
        public PreviewTree Skipped { get; } = new();
        public List<string> Errors { get; } = [];
        public string SummaryText { get; } = string.Empty;
        public string ChangesHeader { get; } = string.Empty;
        public string SkippedHeader { get; } = string.Empty;
        public string ErrorsHeader { get; } = string.Empty;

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
