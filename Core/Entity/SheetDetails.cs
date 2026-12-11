using Core.Objects;

namespace Core.Entity
{
    /// <param name="HeaderRow">Строка, в которой найдены заголовки.</param>
    /// <param name="RowCount">Число строк под заголовками.</param>
    /// <param name="Cells">
    /// Значения листа с первой строки и первой колонки; объединённые ячейки повторяют общее значение.
    /// Именно List: таблице в окне нужен индексатор.
    /// </param>
    /// <param name="MergedInto">Ячейка, объединённая с левой соседней → колонка, в которой начинается объединение.</param>
    public record SheetDetails(
        string Name,
        int HeaderRow,
        int RowCount,
        IReadOnlyList<ColumnDetails> Columns,
        IReadOnlyList<List<string>> Cells,
        IReadOnlyDictionary<Cell, int> MergedInto
    )
    {
        public SheetGrid ToGrid() =>
            new(Name, Cells.Count, Cells.Count == 0 ? 0 : Cells[0].Count, (row, column) => Cells[row - 1][column - 1]);
    }
}
