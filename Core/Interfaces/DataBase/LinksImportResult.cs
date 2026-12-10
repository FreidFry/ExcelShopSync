namespace Core.Interfaces.DataBase;

/// <summary>Итог переноса связей.</summary>
/// <param name="Products">Добавлено товаров.</param>
/// <param name="Articles">Добавлено артикулов магазинов.</param>
/// <param name="Conflicts">Пропущено: у товара в этом магазине уже указан другой артикул.</param>
public sealed record LinksImportResult(int Products, int Articles, int Conflicts);
