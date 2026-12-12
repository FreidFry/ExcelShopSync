using Core.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LocalDataBaseModule.Persistance.Configurations;

internal sealed class LinkedProductConfiguration : IEntityTypeConfiguration<LinkedProduct>
{
    public void Configure(EntityTypeBuilder<LinkedProduct> builder)
    {
        builder.HasIndex(product => product.MasterArticle).IsUnique();
    }
}
