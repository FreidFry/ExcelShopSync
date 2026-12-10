using Core.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalDataBaseModule.Persistance.Configurations;

internal sealed class LinkedShopConfiguration : IEntityTypeConfiguration<LinkedShop>
{
    public void Configure(EntityTypeBuilder<LinkedShop> builder)
    {
        builder.HasIndex(shop => shop.Name).IsUnique();
    }
}
