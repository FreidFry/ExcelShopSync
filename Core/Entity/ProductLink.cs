namespace Core.Entity
{
    /// <summary>Связь: основной артикул (из прайс-листа) и артикулы того же товара в магазинах.</summary>
    public record ProductLink(
        int Id,
        string MasterArticle,
        IReadOnlyDictionary<string, string?> ShopArticles
    );
}
