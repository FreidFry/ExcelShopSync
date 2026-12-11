using Core.Objects;

namespace Core.Interfaces.Excel
{
    public interface IExcelSheet
    {
        string SheetName { get; set; }

        /// <summary>Заголовки первой строки как есть: текст → номер колонки.</summary>
        Dictionary<string, int>? UnmappedHeaders { get; set; }

        /// <summary>Логическая колонка (<c>ConstColumn</c>) → номер колонки на листе.</summary>
        Dictionary<string, int>? MappedHeaders { get; set; }

        /// <summary>Ячейки, в которые операции не смогли записать значение: их скрывает объединение.</summary>
        HashSet<Cell> BlockedCells { get; }

        /// <summary>Строка → перенесённая цена до округления: наценка считается от неё.</summary>
        Dictionary<int, decimal> ExactPrices { get; }
    }

    public interface IExcelSheet<T> : IExcelSheet
    {
        T Worksheet { get; set; }
    }
}
