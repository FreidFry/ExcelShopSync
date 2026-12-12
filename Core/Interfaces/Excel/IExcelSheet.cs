namespace Core.Interfaces.Excel
{
    public interface IExcelSheet
    {
        string SheetName { get; set; }

        /// <summary>Заголовки первой строки как есть: текст → номер колонки.</summary>
        Dictionary<string, int>? UnmappedHeaders { get; set; }

        /// <summary>Логическая колонка (<c>ConstColumn</c>) → номер колонки на листе.</summary>
        Dictionary<string, int>? MappedHeaders { get; set; }

        /// <summary>Строка → перенесённая цена до округления: наценка считается от неё.</summary>
        Dictionary<int, decimal> ExactPrices { get; }
    }

    public interface IExcelSheet<T> : IExcelSheet
    {
        T Worksheet { get; set; }
    }
}
