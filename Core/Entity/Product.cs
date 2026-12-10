namespace Core.Entity
{
    /// <summary>
    /// Товар из источника (прайс-лист или файл другого магазина). Пустое (<c>null</c>) поле
    /// значит «в источнике нет такой колонки или значения» — такие поля в целевой файл не переносятся.
    /// </summary>
    public class Product
    {
        public string Article { get; set; } = null!;
        public decimal? Price { get; set; }
        public decimal? Quantity { get; set; }
        public string? Availability { get; set; }
        public decimal? Discount { get; set; }
        public DateTime? DiscountFrom { get; set; }
        public DateTime? DiscountTo { get; set; }
    }
}
