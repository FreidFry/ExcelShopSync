namespace Core.Interfaces.DataBase;

public interface IDatabaseSearcher
{
    /// <summary>
    /// Основной артикул для артикула магазина <paramref name="shopName"/>. Если связи нет —
    /// возвращает исходный артикул, поэтому результат всегда можно сразу искать в хранилище товаров.
    /// </summary>
    string SearchProduct(string shopName, string productName);
}
