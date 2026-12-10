using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Entities;

/// <summary>Товар, у которого артикул в магазинах отличается от основного.</summary>
[Index(nameof(MasterArticle), IsUnique = true)]
public class LinkedProduct
{
    public int Id { get; set; }
    public required string MasterArticle { get; set; }
    public List<ShopArticle> ShopArticles { get; } = [];
}
