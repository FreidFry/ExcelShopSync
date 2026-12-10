using Core.Entity;
using Core.Interfaces.DataBase;
using LocalDataBaseModule.Entities;
using LocalDataBaseModule.Persistance;
using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Services;

public class ProductLinkStore(LinksDatabase database) : IProductLinkStore
{
    public IReadOnlyList<ProductLink> Load(IReadOnlyList<string> shops)
    {
        using var context = database.CreateContext();
        var products = context
            .Products.AsNoTracking()
            .OrderByDescending(p => p.Id)
            .Select(p => new
            {
                p.Id,
                p.MasterArticle,
                Articles = p.ShopArticles.Select(a => new { Shop = a.Shop.Name, a.Article }).ToList(),
            })
            .ToList();

        return
        [
            .. products.Select(p =>
            {
                var articles = p.Articles.ToDictionary(a => a.Shop, a => a.Article);
                return new ProductLink(
                    p.Id,
                    p.MasterArticle,
                    shops.ToDictionary(shop => shop, articles.GetValueOrDefault)
                );
            }),
        ];
    }

    public int Add(string masterArticle, IReadOnlyDictionary<string, string?> shopArticles)
    {
        using var context = database.CreateContext();
        var product = new LinkedProduct { MasterArticle = masterArticle };
        foreach (var (shop, article) in shopArticles)
            if (article != null)
                product.ShopArticles.Add(new ShopArticle { Shop = GetOrAddShop(context, shop), Article = article });
        context.Add(product);
        context.SaveChanges();
        return product.Id;
    }

    public void SetMasterArticle(int id, string masterArticle)
    {
        using var context = database.CreateContext();
        if (context.Products.Find(id) is not { } product)
            return;
        product.MasterArticle = masterArticle;
        context.SaveChanges();
    }

    public void SetShopArticle(int id, string shop, string? article)
    {
        using var context = database.CreateContext();
        var link = context.ShopArticles.FirstOrDefault(a => a.ProductId == id && a.Shop.Name == shop);
        if (link != null && article != null)
            link.Article = article;
        else if (link != null)
            context.Remove(link);
        else if (article != null)
            context.Add(new ShopArticle { ProductId = id, Shop = GetOrAddShop(context, shop), Article = article });
        context.SaveChanges();
    }

    public void Delete(int id)
    {
        using var context = database.CreateContext();
        if (context.Products.Find(id) is not { } product)
            return;
        // Артикулы магазинов база удаляет сама (ON DELETE CASCADE).
        context.Remove(product);
        context.SaveChanges();
    }

    public void RenameShop(string name, string newName)
    {
        using var context = database.CreateContext();
        var shop = FindShop(context, name);
        if (shop == null || name == newName)
            return;

        // Имя могло остаться от прежнего магазина: его связи оставляем, но важнее связи переименованного.
        var namesake = FindShop(context, newName);
        if (namesake != null)
        {
            var taken = shop.ShopArticles.Select(a => a.ProductId).ToHashSet();
            foreach (var link in namesake.ShopArticles.Where(a => !taken.Contains(a.ProductId)).ToList())
                context.Add(new ShopArticle { ProductId = link.ProductId, ShopId = shop.Id, Article = link.Article });
            context.Remove(namesake);
        }

        shop.Name = newName;
        context.SaveChanges();
    }

    public void RemoveShop(string name)
    {
        using var context = database.CreateContext();
        if (FindShop(context, name) is not { } shop)
            return;
        context.Remove(shop);
        context.SaveChanges();
    }

    private static LinkedShop? FindShop(LinksDbContext context, string name) =>
        context.Shops.Include(s => s.ShopArticles).FirstOrDefault(s => s.Name == name);

    private static LinkedShop GetOrAddShop(LinksDbContext context, string name) =>
        context.Shops.FirstOrDefault(s => s.Name == name) ?? context.Add(new LinkedShop { Name = name }).Entity;
}
