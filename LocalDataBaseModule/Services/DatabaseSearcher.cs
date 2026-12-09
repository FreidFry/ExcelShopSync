using Core.Interfaces.DataBase;
using LocalDataBaseModule.Persistance;

namespace LocalDataBaseModule.Services;

public class DatabaseSearcher(ISqliteDbContext context) : IDatabaseSearcher
{
    // Колонки, которые точно есть в таблице. Отсутствующие не кэшируются,
    // чтобы колонка нового магазина подхватилась без перезапуска.
    private readonly HashSet<string> _knownColumns = [];

    public string SearchProduct(string shopName, string productName)
    {
        if (string.IsNullOrWhiteSpace(shopName) || string.IsNullOrEmpty(productName))
            return productName;

        if (!ColumnExists(shopName))
            return productName;

        var sql =
            $"SELECT \"{Enums.MappingColumns.MasterArticle}\" FROM \"{Enums.Tables.ProductShopMapping}\" WHERE {QuoteIdentifier(shopName)} = @article LIMIT 1;";

        using var command = context.CreateCommand(sql);
        command.AddParametersWithValue("@article", productName);
        var result = command.ExecuteScalar()?.ToString();
        return string.IsNullOrEmpty(result) ? productName : result;
    }

    private bool ColumnExists(string columnName)
    {
        if (_knownColumns.Contains(columnName))
            return true;

        using var command = context.CreateCommand(
            "SELECT 1 FROM pragma_table_info(@table) WHERE name = @column LIMIT 1;"
        );
        command.AddParametersWithValue("@table", $"{Enums.Tables.ProductShopMapping}");
        command.AddParametersWithValue("@column", columnName);
        if (command.ExecuteScalar() == null)
            return false;

        _knownColumns.Add(columnName);
        return true;
    }

    private static string QuoteIdentifier(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"")}\"";
}
