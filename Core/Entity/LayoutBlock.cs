namespace Core.Entity
{
    /// <summary>
    /// Часть листа с одним расположением колонок: от <see cref="StartRow"/> до начала следующего блока.
    /// Блок без пар — эти строки не читаются.
    /// </summary>
    public class LayoutBlock
    {
        public int StartRow { get; set; }

        /// <summary>Товары одной строки; их может быть сколько угодно.</summary>
        public List<ColumnPair> Pairs { get; set; } = [];

        // Приметы места: по ним видно, что в новом файле строки сдвинулись (см. LayoutLocator).

        /// <summary>Строка шапки блока; 0 — шапки нет.</summary>
        public int HeaderRow { get; set; }

        /// <summary>Колонка → текст шапки.</summary>
        public Dictionary<int, string> Header { get; set; } = [];

        /// <summary>Колонки артикулов, заполненные в строке над блоком и в первой строке блока.</summary>
        public List<int> FilledAbove { get; set; } = [];

        /// <inheritdoc cref="FilledAbove"/>
        public List<int> FilledAt { get; set; } = [];
    }
}
