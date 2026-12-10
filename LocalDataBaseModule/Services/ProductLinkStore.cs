using Core.Entity;
using Core.Interfaces.DataBase;
using static LocalDataBaseModule.Persistance.Enums;

namespace LocalDataBaseModule.Services;

public class ProductLinkStore(ISqliteDbContext context) : IProductLinkStore
{
    private const string Table = $"\"{nameof(Tables.ProductShopMapping)}\"";
    private const string Id = $"\"{nameof(MappingColumns.Id)}\"";
    private const string Master = $"\"{nameof(MappingColumns.MasterArticle)}\"";

    public IReadOnlyList<ProductLink> Load(IReadOnlyList<string> shops)
    {
        var columns = string.Join(", ", shops.Select(Quote).Prepend(Master).Prepend(Id));
        using var command = context.CreateCommand($"SELECT {columns} FROM {Table} ORDER BY {Id} DESC;");
        using var wrapper = command.ExecuteReader();
        var reader = wrapper.GetReader();

        List<ProductLink> links = [];
        while (reader.Read())
        {
            Dictionary<string, string?> articles = [];
            for (var i = 0; i < shops.Count; i++)
                // GetValue, а не GetString: артикул из одних цифр SQLite может вернуть числом.
                articles[shops[i]] = reader.IsDBNull(i + 2) ? null : reader.GetValue(i + 2).ToString();
            links.Add(new ProductLink(reader.GetInt32(0), reader.GetValue(1).ToString() ?? "", articles));
        }
        return links;
    }

    public int Add(string masterArticle, IReadOnlyDictionary<string, string?> shopArticles)
    {
        var shops = shopArticles.Where(pair => pair.Value != null).ToList();
        var columns = string.Join(", ", shops.Select(pair => Quote(pair.Key)).Prepend(Master));
        var values = string.Join(", ", shops.Select((_, i) => $"@shop{i}").Prepend("@master"));

        using var command = context.CreateCommand(
            $"INSERT INTO {Table} ({columns}) VALUES ({values}); SELECT last_insert_rowid();"
        );
        command.AddParametersWithValue("@master", masterArticle);
        for (var i = 0; i < shops.Count; i++)
            command.AddParametersWithValue($"@shop{i}", shops[i].Value!);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public void SetMasterArticle(int id, string masterArticle) => Update(id, Master, masterArticle);

    public void SetShopArticle(int id, string shop, string? article) => Update(id, Quote(shop), article);

    public void Delete(int id)
    {
        using var command = context.CreateCommand($"DELETE FROM {Table} WHERE {Id} = @id;");
        command.AddParametersWithValue("@id", id);
        command.ExecuteNonQuery();
    }

    private void Update(int id, string column, string? value)
    {
        using var command = context.CreateCommand($"UPDATE {Table} SET {column} = @value WHERE {Id} = @id;");
        command.AddParametersWithValue("@value", (object?)value ?? DBNull.Value);
        command.AddParametersWithValue("@id", id);
        command.ExecuteNonQuery();
    }

    private static string Quote(string identifier) => $"\"{identifier.Replace("\"", "\"\"")}\"";
}
