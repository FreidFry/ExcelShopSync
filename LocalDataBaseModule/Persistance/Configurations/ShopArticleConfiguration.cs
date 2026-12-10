using Core.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalDataBaseModule.Persistance.Configurations;

internal sealed class ShopArticleConfiguration : IEntityTypeConfiguration<ShopArticle>
{
    public void Configure(EntityTypeBuilder<ShopArticle> builder)
    {
        builder.HasKey(link => new { link.ProductId, link.ShopId });
        // Индекс не уникальный: одинаковый артикул у двух товаров — только предупреждение в окне связей.
        builder.HasIndex(link => new { link.ShopId, link.Article });
    }
}
