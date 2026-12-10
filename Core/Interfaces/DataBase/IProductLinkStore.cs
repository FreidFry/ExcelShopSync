using Core.Entity;

namespace Core.Interfaces.DataBase;

/// <summary>Связи артикулов: чтение и правка таблицы, по которой ищет <see cref="IDatabaseSearcher"/>.</summary>
public interface IProductLinkStore
{
    /// <summary>Все связи, новые — первыми; артикулы только перечисленных магазинов.</summary>
    IReadOnlyList<ProductLink> Load(IReadOnlyList<string> shops);

    /// <summary>Добавляет связь и возвращает её Id.</summary>
    int Add(string masterArticle, IReadOnlyDictionary<string, string?> shopArticles);

    void SetMasterArticle(int id, string masterArticle);

    /// <summary><c>null</c> убирает связь с этим магазином.</summary>
    void SetShopArticle(int id, string shop, string? article);

    void Delete(int id);

    /// <summary>Магазин переименован: его связи переходят к новому имени.</summary>
    void RenameShop(string name, string newName);

    /// <summary>Магазин удалён: его связи больше не нужны.</summary>
    void RemoveShop(string name);
}
