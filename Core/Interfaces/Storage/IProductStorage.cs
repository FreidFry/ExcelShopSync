using Core.Entity;

namespace Core.Interfaces.Storage
{
    public interface IProductStorage
    {
        void ClearData();
        void AddProduct(Product product);
        Product? FindProduct(string article);

        /// <summary>Имена файлов-источников, из которых не прочитано ни одного товара.</summary>
        List<string> EmptySources { get; }

        /// <summary>Сколько раз добавлялись товары, включая повторы артикулов.</summary>
        int AddedCount { get; }
    }
}
