namespace Core.Reports
{
    /// <summary>Одна изменённая ячейка: значение до запуска операций и после.</summary>
    public sealed record CellChange(
        string FilePath,
        string FileName,
        string SheetName,
        int Row,
        string? Article,
        string Column,
        string? OldValue,
        string? NewValue,
        decimal? PercentChange
    );

    public enum SkipReason
    {
        /// <summary>Артикул из файла не найден в файлах-источниках.</summary>
        NotFoundInSource,

        /// <summary>В числовой колонке не число (текст, лишние символы).</summary>
        NotANumber,

        /// <summary>В строке есть данные, но артикул пустой: строку не с чем сопоставить.</summary>
        EmptyArticle,
    }

    /// <summary>Строка или ячейка, которую операции пропустили.</summary>
    public sealed record SkippedRow(
        string FilePath,
        string FileName,
        string SheetName,
        int Row,
        string? Article,
        string? Column,
        string? Value,
        SkipReason Reason
    );

    /// <summary>Итог одного запуска: что изменено, что пропущено и какие были ошибки.</summary>
    public sealed class RunReport
    {
        public DateTime CreatedAt { get; init; } = DateTime.Now;
        public List<CellChange> Changes { get; } = [];
        public List<SkippedRow> Skipped { get; } = [];
        public List<string> Errors { get; } = [];

        public IEnumerable<string> FilePaths =>
            Changes.Select(c => c.FilePath).Concat(Skipped.Select(s => s.FilePath)).Distinct();
    }
}
