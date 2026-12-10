namespace Core.Entity
{
    /// <param name="Letter">Буква колонки, как в Excel.</param>
    /// <param name="LogicalColumn">Логическая колонка (<c>ConstColumn</c>); <c>null</c> — программа эту колонку не использует.</param>
    public record ColumnDetails(string Letter, string Header, string? LogicalColumn);
}
