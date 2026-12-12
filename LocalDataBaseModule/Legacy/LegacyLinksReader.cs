using Core.Entity;
using Microsoft.EntityFrameworkCore;

namespace LocalDataBaseModule.Legacy;

/// <summary>Читает связи из файла базы прежних версий.</summary>
public static class LegacyLinksReader
{
    /// <returns><c>null</c> — в файле нет таблицы связей старого образца.</returns>
    public static IReadOnlyList<LegacyRow>? Read(string path)
    {
        var shops = ReadShops(path);
        if (shops == null)
            return null;

        using var context = new LegacyLinksContext(path, shops);
        return
        [
            .. context
                .Rows.AsNoTracking()
                .OrderBy(r => EF.Property<int>(r, LegacyLinksContext.Id))
                .AsEnumerable()
                .Select(r => ToRow(r, shops))
                .Where(r => r.MasterArticle.Length > 0),
        ];
    }

    private static IReadOnlyList<string>? ReadShops(string path)
    {
        using var context = new LegacyLinksContext(path, []);
        var columns = context.Columns(LegacyLinksContext.Table).Select(c => c.Name).ToList();
        // Remove заодно проверяет, что обе обязательные колонки есть.
        if (!columns.Remove(LegacyLinksContext.Id) || !columns.Remove(LegacyLinksContext.MasterArticle))
            return null;
        // Из колонок одного магазина («Prom» и «PROM») первой — та, с которой работали последней.
        return [.. columns.OrderBy(c => c != ShopTemplate.NormalizeName(c))];
    }

    private static LegacyRow ToRow(Dictionary<string, object> row, IReadOnlyList<string> shops)
    {
        Dictionary<string, string> articles = [];
        for (var i = 0; i < shops.Count; i++)
            if (row.GetValueOrDefault(LegacyLinksContext.ShopProperty(i)) is string { Length: > 0 } article)
                // Давние версии называли колонку как ввёл пользователь, а имена шаблонов с тех пор
                // приводятся к одному виду. SQLite не различала регистр, а поиск по связям различает.
                articles.TryAdd(ShopTemplate.NormalizeName(shops[i]), article);
        return new LegacyRow((string)row[LegacyLinksContext.MasterArticle], articles);
    }
}
