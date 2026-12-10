namespace Core.Entity
{
    /// <summary>
    /// Что программа увидела в файле: магазин, листы, колонки. Снимок — сама книга уже закрыта
    /// и файл не удерживается.
    /// </summary>
    /// <param name="ShopName">Магазин, определённый по заголовкам; <c>null</c> — ни один шаблон не подошёл.</param>
    public record FileDetails(
        string Path,
        string FileName,
        string? ShopName,
        IReadOnlyList<SheetDetails> Sheets
    );

    /// <param name="HeaderRow">Строка, в которой найдены заголовки.</param>
    /// <param name="RowCount">Число строк под заголовками.</param>
    /// <param name="Preview">
    /// Первые строки листа: значения в том же порядке, что и <paramref name="Columns"/>.
    /// Именно List: таблице в окне нужен индексатор.
    /// </param>
    public record SheetDetails(
        string Name,
        int HeaderRow,
        int RowCount,
        IReadOnlyList<ColumnDetails> Columns,
        IReadOnlyList<List<string>> Preview
    );

    /// <param name="Letter">Буква колонки, как в Excel.</param>
    /// <param name="LogicalColumn">Логическая колонка (<c>ConstColumn</c>); <c>null</c> — программа эту колонку не использует.</param>
    public record ColumnDetails(string Letter, string Header, string? LogicalColumn);
}
