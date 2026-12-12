namespace Core.Interfaces.DataBase;

public interface IDatabaseSearcher
{
    /// <summary>
    /// Основной артикул для артикула магазина <paramref name="shopName"/>. Если связи нет —
    /// возвращает исходный артикул, поэтому результат всегда можно сразу искать в хранилище товаров.
    /// </summary>
    string SearchProduct(string shopName, string productName);

    /// <summary>Артикулы магазина, у которых есть связь.</summary>
    IEnumerable<string> GetLinkedArticles(string shopName);

    /// <summary>
    /// Читает связи заранее. Исключение — база недоступна: без связей товары ушли бы не под своими артикулами.
    /// </summary>
    void Load();
}
