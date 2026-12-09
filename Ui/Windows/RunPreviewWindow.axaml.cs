using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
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

            Changes = report
                .Changes.OrderByDescending(c => c.PercentChange.HasValue ? Math.Abs(c.PercentChange.Value) : -1)
                .Select(c => new ChangeRow(
                    c.FileName,
                    c.SheetName,
                    c.Row,
                    c.Article,
                    c.Column,
                    c.OldValue,
                    c.NewValue,
                    c.PercentChange is { } p ? p.ToString("+0.#;-0.#;0", CultureInfo.CurrentCulture) : string.Empty,
                    c.PercentChange is { } big && Math.Abs(big) >= BigChangePercent
                ))
                .ToList();

            Skipped = report
                .Skipped.Select(s => new SkippedRowView(
                    s.FileName,
                    s.SheetName,
                    s.Row,
                    s.Article,
                    s.Column,
                    s.Value,
                    s.Reason switch
                    {
                        SkipReason.NotFoundInSource => L("ReasonNotFound"),
                        SkipReason.NotANumber => L("ReasonNotANumber"),
                        SkipReason.EmptyArticle => L("ReasonEmptyArticle"),
                        _ => s.Reason.ToString(),
                    }
                ))
                .ToList();

            Errors = report.Errors;

            SummaryText = string.Format(L("Summary"), Changes.Count, Skipped.Count, Errors.Count);
            ChangesHeader = $"{L("TabChanges")} ({Changes.Count})";
            SkippedHeader = $"{L("TabSkipped")} ({Skipped.Count})";
            ErrorsHeader = $"{L("TabErrors")} ({Errors.Count})";

            DataContext = this;
        }

        public List<ChangeRow> Changes { get; } = [];
        public List<SkippedRowView> Skipped { get; } = [];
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

    public sealed record ChangeRow(
        string File,
        string Sheet,
        int Row,
        string? Article,
        string Column,
        string? Old,
        string? New,
        string Percent,
        bool IsBig
    );

    public sealed record SkippedRowView(
        string File,
        string Sheet,
        int Row,
        string? Article,
        string? Column,
        string? Value,
        string Reason
    );
}
