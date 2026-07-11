namespace Core.Entity
{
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
