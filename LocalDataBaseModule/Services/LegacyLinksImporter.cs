using Core.Interfaces.DataBase;
using LocalDataBaseModule.Entities;
using LocalDataBaseModule.Legacy;
using LocalDataBaseModule.Persistance;
using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Services;

/// <summary>Добавляет в базу связи из файла прежних версий.</summary>
public class LegacyLinksImporter(LinksDatabase database) : IProductLinkImporter
{
    public LinksImportResult? ImportFile(string path)
    {
        if (LegacyLinksReader.Read(path) is not { } rows)
            return null;
        using var context = database.CreateContext();
        return Merge(context, rows);
    }

    internal static LinksImportResult Merge(LinksDbContext context, IReadOnlyList<LegacyRow> rows)
    {
        var shops = context.Shops.ToDictionary(s => s.Name);
        var products = context.Products.Include(p => p.ShopArticles).ToDictionary(p => p.MasterArticle);
        int addedProducts = 0, addedArticles = 0, conflicts = 0;

        foreach (var row in rows)
        {
            if (!products.TryGetValue(row.MasterArticle, out var product))
            {
                products[row.MasterArticle] = product = new LinkedProduct { MasterArticle = row.MasterArticle };
                context.Add(product);
                addedProducts++;
            }

            foreach (var (shopName, article) in row.Articles)
            {
                if (!shops.TryGetValue(shopName, out var shop))
                {
                    shops[shopName] = shop = new LinkedShop { Name = shopName };
                    context.Add(shop);
                }

                var existing = product.ShopArticles.FirstOrDefault(a => a.Shop == shop);
                if (existing == null)
                {
                    product.ShopArticles.Add(new ShopArticle { Shop = shop, Article = article });
                    addedArticles++;
                }
                else if (existing.Article != article)
                {
                    conflicts++;
                }
            }
        }

        context.SaveChanges();
        return new LinksImportResult(addedProducts, addedArticles, conflicts);
    }
}
