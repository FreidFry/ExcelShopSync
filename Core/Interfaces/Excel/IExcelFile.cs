using Core.Entity;

namespace Core.Interfaces.Excel
{
    public interface IExcelFile<TPackage, TSheet> : IExcelFile
    {
        TPackage ExcelPackage { get; set; }
        new List<IExcelSheet<TSheet>> SheetList { get; set; }
    }

    public interface IExcelFile
    {
        string FileLocation { get; set; }
        string FileName { get; set; }
        /// <summary>
        /// Магазин файла; пустая строка — не определён (или подошло несколько, см. <see cref="ShopCandidates"/>),
        /// <c>null</c> — в книге нет листов.
        /// </summary>
        string? ShopName { get; set; }

        /// <summary>
        /// Магазины, из которых должен выбрать пользователь: подошли несколько шаблонов. Лучшее совпадение — первое.
        /// Пусто, если магазин определён однозначно, уже выбран или не подошёл ни один шаблон.
        /// </summary>
        IReadOnlyList<string> ShopCandidates { get; set; }

        /// <summary>Разметка прайс-листа, подошедшая файлу; <c>null</c> — читается по заголовкам или шаблону.</summary>
        PriceListMatch? PriceList { get; set; }

        /// <summary>Файл на диске изменился после открытия: сохранение поверх потеряло бы чужие правки.</summary>
        bool HasChangedOnDisk { get; }

        /// <summary>Сколько открывалась книга, вместе с определением магазина.</summary>
        TimeSpan OpenTime { get; set; }

        /// <summary>Сколько читались товары из источника.</summary>
        TimeSpan ReadTime { get; set; }

        IEnumerable<IExcelSheet> SheetList { get; }
    }
}
