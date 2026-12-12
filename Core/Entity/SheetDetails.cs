using Core.Objects;

namespace Core.Entity
{
    /// <param name="HeaderRow">Строка, в которой найдены заголовки; у шапки из нескольких строк — последняя.</param>
    /// <param name="Columns">
    /// Колонки листа. В прайс-листе из нескольких блоков одна колонка может повторяться с разным назначением.
    /// </param>
    /// <param name="RowCount">Число строк под заголовками.</param>
    /// <param name="Cells">
    /// Значения листа с первой строки и первой колонки; объединённые ячейки повторяют общее значение.
    /// Именно List: таблице в окне нужен индексатор.
    /// </param>
    /// <param name="Merges">Каждая ячейка объединения → его первая и последняя ячейки.</param>
    /// <param name="IsCut">В <paramref name="Cells"/> попал не весь лист: ниже есть ещё данные.</param>
    public record SheetDetails(
        string Name,
        int HeaderRow,
        int RowCount,
        IReadOnlyList<ColumnDetails> Columns,
        IReadOnlyList<List<string>> Cells,
        IReadOnlyDictionary<Cell, (Cell First, Cell Last)> Merges,
        bool IsCut = false
    )
    {
        public SheetGrid ToGrid() =>
            new(Name, Cells.Count, Cells.Count == 0 ? 0 : Cells[0].Count, (row, column) => Cells[row - 1][column - 1]);
    }
}
