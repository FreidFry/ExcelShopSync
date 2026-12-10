namespace Core.Entity;

/// <summary>Товар, у которого артикул в магазинах отличается от основного.</summary>
public class LinkedProduct
{
    public int Id { get; set; }
    public required string MasterArticle { get; set; }
    public List<ShopArticle> ShopArticles { get; } = [];
}
