namespace Core.Entity;

/// <summary>Артикул товара в магазине.</summary>
public class ShopArticle
{
    public int ProductId { get; set; }
    public LinkedProduct Product { get; set; } = null!;
    public int ShopId { get; set; }
    public LinkedShop Shop { get; set; } = null!;
    public required string Article { get; set; }
}
