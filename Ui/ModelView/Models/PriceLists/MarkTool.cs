namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Что отмечает клик по ячейке прайс-листа.</summary>
    public enum MarkTool
    {
        Article,
        Price,
        Quantity,
        Availability,

        /// <summary>С этой строки лист не читать.</summary>
        Stop,
    }
}
