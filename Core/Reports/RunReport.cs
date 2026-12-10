namespace Core.Reports
{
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
