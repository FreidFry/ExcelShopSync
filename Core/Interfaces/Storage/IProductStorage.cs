using Core.Entity;
using Core.Reports;

namespace Core.Interfaces.Storage
{
    public interface IProductStorage
    {
        void ClearData();
        void AddProduct(Product product);
        Product? FindProduct(string article);

        /// <summary>Остальные товары с тем же артикулом в порядке чтения — кроме того, что отдаёт <see cref="FindProduct"/>.</summary>
        IReadOnlyList<Product> FindRepeats(string article);

        /// <summary>Имена файлов-источников, из которых не прочитано ни одного товара.</summary>
        List<string> EmptySources { get; }

        /// <summary>Значения источников, которые не удалось прочитать (для отчёта).</summary>
        List<SkippedRow> Skipped { get; }

        /// <summary>Странности источников, которые не помешали чтению (для отчёта).</summary>
        List<SkippedRow> Warnings { get; }

        /// <summary>Артикулы всех прочитанных товаров.</summary>
        IEnumerable<string> Articles { get; }

        /// <summary>Сколько раз добавлялись товары, включая повторы артикулов.</summary>
        int AddedCount { get; }
    }
}
