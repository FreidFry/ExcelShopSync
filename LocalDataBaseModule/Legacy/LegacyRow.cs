namespace LocalDataBaseModule.Legacy;

/// <summary>Строка таблицы прежних версий.</summary>
/// <param name="Articles">Магазин → артикул товара в нём.</param>
public sealed record LegacyRow(string MasterArticle, IReadOnlyDictionary<string, string> Articles);
