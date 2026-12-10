using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Legacy;

/// <summary>
/// База прежних версий: одна таблица, где у каждого магазина своя колонка. Набор колонок у каждого
/// пользователя свой, поэтому строка — словарь, а модель собирается под переданные магазины.
/// </summary>
public class LegacyLinksContext(
    string path,
    IReadOnlyList<string> shops,
    SqliteOpenMode mode = SqliteOpenMode.ReadOnly
) : DbContext
{
    public const string Table = "ProductShopMapping";
    public const string Id = "Id";
    public const string MasterArticle = "MasterArticle";

    public DbSet<Dictionary<string, object>> Rows => Set<Dictionary<string, object>>(Table);

    /// <summary>Колонки таблицы; пусто — такой таблицы в базе нет.</summary>
    public IQueryable<LegacyColumn> Columns(string table) => FromExpression(() => Columns(table));

    /// <summary>
    /// Свойство строки для магазина с таким номером. Само название не подходит: магазин «COUNT»
    /// совпал бы со свойством словаря.
    /// </summary>
    public static string ShopProperty(int index) => $"Shop{index}";

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        // Без пула: чужой файл не должен оставаться открытым.
        var connection = new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false };
        options.UseSqlite(connection.ToString());
        // Вместе с сервисами EF запоминает и модель, а она у каждой базы своя.
        options.EnableServiceProviderCaching(false);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDbFunction(typeof(LegacyLinksContext).GetMethod(nameof(Columns))!)
            .HasName("pragma_table_info");

        modelBuilder.SharedTypeEntity<Dictionary<string, object>>(
            Table,
            row =>
            {
                row.IndexerProperty<int>(Id);
                row.HasKey(Id);
                row.IndexerProperty<string>(MasterArticle).IsRequired();
                for (var i = 0; i < shops.Count; i++)
                    row.IndexerProperty<string>(ShopProperty(i)).HasColumnName(shops[i]);
            }
        );
    }
}
