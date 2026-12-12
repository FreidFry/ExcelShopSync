using Core.Entity;

namespace Core.Interfaces.Excel
{
    public interface IExcelSheet
    {
        string SheetName { get; set; }

        /// <summary>Заголовки первой строки как есть: текст → номер колонки.</summary>
        Dictionary<string, int>? UnmappedHeaders { get; set; }

        /// <summary>Логическая колонка (<c>ConstColumn</c>) → номер колонки на листе.</summary>
        Dictionary<string, int>? MappedHeaders { get; set; }

        /// <summary>
        /// Ячейка → записанная в этом запуске цена. У объединения — его первая ячейка: цена у всех строк общая.
        /// </summary>
        Dictionary<(int Row, int Column), WrittenPrice> WrittenPrices { get; }
    }

    public interface IExcelSheet<T> : IExcelSheet
    {
        T Worksheet { get; set; }
    }
}
