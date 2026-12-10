namespace Core.Entity
{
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
}
