namespace Ui.ModelView.Models.ShopManager;

/// <summary>Формат даты на выбор.</summary>
/// <param name="Format">Формат, например <c>dd.MM.yyyy</c>.</param>
/// <param name="Example">Что он значит: дата-образец словами или сегодняшняя дата в этом формате.</param>
public sealed record DateFormatOption(string Format, string Example);
