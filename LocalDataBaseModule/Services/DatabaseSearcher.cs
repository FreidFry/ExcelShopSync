using Core.Interfaces.DataBase;
using LocalDataBaseModule.Persistance;
using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Services;

public class DatabaseSearcher(LinksDatabase database) : IDatabaseSearcher
{
    // Поиск идёт по каждой строке файлов, поэтому связи держим в памяти и перечитываем,
    // только когда их изменили.
    private Dictionary<(string Shop, string Article), string>? _links;
    private int _version;

    public string SearchProduct(string shopName, string productName)
    {
        if (string.IsNullOrWhiteSpace(shopName) || string.IsNullOrEmpty(productName))
            return productName;
        return GetLinks().GetValueOrDefault((shopName, productName), productName);
    }

    public IEnumerable<string> GetLinkedArticles(string shopName) =>
        GetLinks().Keys.Where(k => k.Shop == shopName).Select(k => k.Article);

    public void Load() => GetLinks();

    private Dictionary<(string Shop, string Article), string> GetLinks()
    {
        // Номер берём до чтения: изменение во время чтения приведёт к лишнему перечитыванию, а не к потере.
        var version = database.Version;
        if (_links != null && _version == version)
            return _links;

        Dictionary<(string, string), string> links = [];
        using (var context = database.CreateContext())
        {
            var rows = context
                .ShopArticles.AsNoTracking()
                .OrderBy(a => a.ProductId)
                .Select(a => new { Shop = a.Shop.Name, a.Article, a.Product.MasterArticle });
            // Один артикул магазина у двух товаров: работает первый.
            foreach (var row in rows)
                links.TryAdd((row.Shop, row.Article), row.MasterArticle);
        }

        _version = version;
        return _links = links;
    }
}
