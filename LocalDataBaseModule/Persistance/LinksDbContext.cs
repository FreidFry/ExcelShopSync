using Core.Entity;
using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Persistance;

/// <summary>
/// База связей. Сущности лежат в <c>Core</c> и о базе не знают: ключи и индексы заданы в <c>Configurations</c>.
/// После изменения сущностей или конфигурации нужна миграция:
/// <c>dotnet ef migrations add Имя --project LocalDataBaseModule --context LinksDbContext</c>.
/// </summary>
public class LinksDbContext(DbContextOptions<LinksDbContext> options) : DbContext(options)
{
    public DbSet<LinkedProduct> Products => Set<LinkedProduct>();
    public DbSet<LinkedShop> Shops => Set<LinkedShop>();
    public DbSet<ShopArticle> ShopArticles => Set<ShopArticle>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LinksDbContext).Assembly);
}
