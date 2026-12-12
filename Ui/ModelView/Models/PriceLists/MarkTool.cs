namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Что отмечает клик по ячейке прайс-листа.</summary>
    public enum MarkTool
    {
        Article,
        Price,
        Quantity,
        Availability,

        /// <summary>Снять отметку; строки, где не осталось артикулов, не читаются.</summary>
        Erase,
    }
}
