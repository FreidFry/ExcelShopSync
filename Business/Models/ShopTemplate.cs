using Core.Interfaces.Shop;
using static Business.Persistence.DefaultValues.ConstAvailability;

namespace Business.Models {
    public class ShopTemplate : IShopTemplate
    {
        private string _name;
        private HashSet<string> _unmappedHeaders = [];
        private Dictionary<string, string?>? _availabilityMap;
        private string? _dataFormat;
        private string? _article;
        private string? _price;
        private string? _oldPrice;
        private string? _availability;
        private string? _quantity;
        private string? _discount;
        private string? _discountDateStart;
        private string? _discountDateEnd;

        public string Name
        {
            get => _name;
            set
            {
                _name = value.Replace(" ", "_").ToUpper();
            }
        }

        public HashSet<string?> UnmappedHeaders
        {
            get => _unmappedHeaders!;
            set
            {
                if (value is null)
                    value = [];
                else
                {
                    value.RemoveWhere(v => v is null);
                    _unmappedHeaders = value!;
                }
            }
        }

        public Dictionary<string, string?> AvailabilityMap
        {
            get => _availabilityMap ??= new Dictionary<string, string?>
            {
                {InStock, null},
                {OutOfStock, null},
                {OnOrder, null},
                {ReadyToGo, null}
            };
            set
            {
                _availabilityMap = value;
            }
        }

        public string? DataFormat
        {
            get => _dataFormat;
            set
            {
                if (value != null) _dataFormat = value;
            }
        }

        public string? Article
        {
            get => _article;
            set
            {
                _article = value;
            }
        }

        public string? Price
        {
            get => _price;
            set
            {
                _price = value;
            }
        }

        public string? OldPrice
        {
            get => _oldPrice;
            set
            {
            }
        }

        public string? Availability
        {
            get => _availability;
            set
            {
                _availability = value;
            }
        }

        public string? Quantity
        {
            get => _quantity;
            set
            {
                _quantity = value;
            }
        }

        public string? Discount
        {
            get => _discount;
            set
            {
                _discount = value;
            }
        }

        public string? DiscountDateStart
        {
            get => _discountDateStart;
            set
            {
                _discountDateStart = value;
            }
        }

        public string? DiscountDateEnd
        {
            get => _discountDateEnd;
            set
            {
                _discountDateEnd = value;
            }
        }

        public IShopTemplate Clone()
        {
            return new ShopTemplate
            {
                Name = this.Name,
                UnmappedHeaders = [.. this.UnmappedHeaders],
                AvailabilityMap = new Dictionary<string, string?>(this.AvailabilityMap),
                DataFormat = this.DataFormat,
                Article = this.Article,
                Price = this.Price,
                OldPrice = this.OldPrice,
                Availability = this.Availability,
                Quantity = this.Quantity,
                Discount = this.Discount,
                DiscountDateStart = this.DiscountDateStart,
                DiscountDateEnd = this.DiscountDateEnd
            };
        }
    }
}
