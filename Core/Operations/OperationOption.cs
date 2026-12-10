namespace Core.Operations
{
    /// <summary>Параметр операции: сам ничего не выполняет, только меняет её поведение.</summary>
    public sealed record OperationOption(
        string Id,
        string TitleKey,
        string? DescriptionKey = null,
        string? SummaryKey = null
    );
}
