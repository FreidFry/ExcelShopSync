using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LocalDataBaseModule.Persistance;

/// <summary>Нужна только команде <c>dotnet ef</c>: приложение открывает базу через <see cref="LinksDatabase"/>.</summary>
internal sealed class LinksDbContextDesignFactory : IDesignTimeDbContextFactory<LinksDbContext>
{
    public LinksDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<LinksDbContext>().UseSqlite("Data Source=design.db").Options);
}
