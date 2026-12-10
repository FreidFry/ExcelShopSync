using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Entities;

/// <summary>Магазин, для которого есть хотя бы одна связь. Имя — как у шаблона магазина.</summary>
[Index(nameof(Name), IsUnique = true)]
public class LinkedShop
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public List<ShopArticle> ShopArticles { get; } = [];
}
