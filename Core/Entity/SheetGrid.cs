namespace Core.Entity
{
    /// <summary>Лист как таблица значений — одинаково для открытой книги и для снимка в окне.</summary>
    /// <param name="Cell">Текст ячейки по строке и колонке; объединённые ячейки отдают общее значение.</param>
    public record SheetGrid(string Name, int LastRow, int LastColumn, Func<int, int, string?> Cell)
    {
        /// <summary>Текст без переносов и лишних пробелов; пусто и для ячейки вне листа.</summary>
        public string Text(int row, int column) =>
            row < 1 || column < 1 || row > LastRow || column > LastColumn
                ? string.Empty
                : string.Join(' ', (Cell(row, column) ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        public bool IsFilled(int row, int column) => Text(row, column).Length > 0;
    }
}
