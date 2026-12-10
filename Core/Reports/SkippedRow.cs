namespace Core.Reports
{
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
}
