using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Entities;

/// <summary>Артикул товара в магазине.</summary>
// Индекс не уникальный: одинаковый артикул у двух товаров — только предупреждение в окне связей.
[PrimaryKey(nameof(ProductId), nameof(ShopId))]
[Index(nameof(ShopId), nameof(Article))]
public class ShopArticle
{
    public int ProductId { get; set; }
    public LinkedProduct Product { get; set; } = null!;
    public int ShopId { get; set; }
    public LinkedShop Shop { get; set; } = null!;
    public required string Article { get; set; }
}
