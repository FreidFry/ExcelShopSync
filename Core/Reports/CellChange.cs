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
}
