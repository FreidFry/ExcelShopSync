namespace Core.Entity
{
    /// <param name="Number">Номер колонки, с 1.</param>
    /// <param name="Letter">Буква колонки, как в Excel.</param>
    /// <param name="LogicalColumn">Логическая колонка (<c>ConstColumn</c>); <c>null</c> — программа эту колонку не использует.</param>
    /// <param name="HeaderRow">Строка, под которой колонка действует: у блоков прайс-листа она своя.</param>
    public record ColumnDetails(int Number, string Letter, string Header, string? LogicalColumn, int HeaderRow);
}
