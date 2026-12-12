namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Колонка артикула в списке диапазонов; цвет — как у ячеек в таблице.</summary>
    /// <param name="Shared">Все артикулы этой колонки; <c>null</c> — колонка только его.</param>
    public record ValueBadge(MarkTool Tool, string Text, string? Shared)
    {
        public bool IsPrice => Tool == MarkTool.Price;
        public bool IsQuantity => Tool == MarkTool.Quantity;
        public bool IsAvailability => Tool == MarkTool.Availability;
    }
}
