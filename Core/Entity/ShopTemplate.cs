using static Business.Persistence.DefaultValues.ConstAvailability;

namespace Core.Entity
{
    public class ShopTemplate
    {
        private string _name = string.Empty;
        private HashSet<string> _unmappedHeaders = [];
        private Dictionary<string, string?> _availabilityMap = new()
        {
            { InStock, null },
            { OutOfStock, null },
            { OnOrder, null },
            { ReadyToGo, null },
        };

        public string Name
        {
            get => _name;
            set => _name = (value ?? string.Empty).Replace(" ", "_").ToUpper();
        }

        public HashSet<string> UnmappedHeaders
        {
            get => _unmappedHeaders;
            set => _unmappedHeaders = value is null ? [] : [.. value.Where(v => v is not null)];
        }

        public Dictionary<string, string?> AvailabilityMap
        {
            get => _availabilityMap;
            set => _availabilityMap = value ?? [];
        }

        public string? DataFormat { get; set; }
        public string? Article { get; set; }
        public string? Price { get; set; }
        public string? OldPrice { get; set; }
        public string? Availability { get; set; }
        public string? Quantity { get; set; }
        public string? Discount { get; set; }
        public string? DiscountDateStart { get; set; }
        public string? DiscountDateEnd { get; set; }

        public ShopTemplate Clone()
        {
            return new ShopTemplate
            {
                Name = this.Name,
                UnmappedHeaders = new HashSet<string>(this.UnmappedHeaders),
                AvailabilityMap = new Dictionary<string, string?>(this.AvailabilityMap),
                DataFormat = this.DataFormat,
                Article = this.Article,
                Price = this.Price,
                OldPrice = this.OldPrice,
                Availability = this.Availability,
                Quantity = this.Quantity,
                Discount = this.Discount,
                DiscountDateStart = this.DiscountDateStart,
                DiscountDateEnd = this.DiscountDateEnd,
            };
        }
    }
}