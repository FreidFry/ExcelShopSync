namespace Business.Persistence.ShopData.Mappings
{
    /// <summary>Узнанный заголовок прайс-листа.</summary>
    /// <param name="Name">Логическая колонка (<c>ConstColumn</c>).</param>
    /// <param name="Rank">Предпочтение, если у товара нашлось несколько таких колонок: меньше — лучше.</param>
    public record HeaderCell(int Column, string Name, int Rank);
}
