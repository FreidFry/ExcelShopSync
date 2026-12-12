using Core.Consts;

namespace Core.Entity
{
    /// <summary>
    /// Товар из источника (прайс-лист или файл другого магазина). Пустое (<c>null</c>) поле
    /// значит «в источнике нет такой колонки или значения» — такие поля в целевой файл не переносятся.
    /// </summary>
    public class Product
    {
        public string Article { get; set; } = null!;
        public ProductSource? Source { get; init; }
        public decimal? Price { get; set; }
        public decimal? Quantity { get; set; }
        public string? Availability { get; set; }
        public decimal? Discount { get; set; }
        public DateTime? DiscountFrom { get; set; }
        public DateTime? DiscountTo { get; set; }

        /// <param name="column">Логическая колонка (<see cref="ConstColumn"/>).</param>
        public bool HasValue(string column) =>
            column switch
            {
                ConstColumn.Price => Price != null,
                ConstColumn.Quantity => Quantity != null,
                ConstColumn.Availability => Availability != null,
                ConstColumn.Discount => Discount != null,
                ConstColumn.DiscountFrom => DiscountFrom != null,
                ConstColumn.DiscountTo => DiscountTo != null,
                _ => false,
            };
    }
}
