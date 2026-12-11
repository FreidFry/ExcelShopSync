using Core.Consts;
using static Core.Consts.ConstAvailability;

namespace Core.Entity
{
    /// <summary>
    /// Шаблон магазина: какая колонка его файла соответствует какой логической колонке,
    /// как в нём записано наличие и в каком формате даты. Хранится в <c>Shops/*.json</c>.
    /// </summary>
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

        // Имя служит ключом, в том числе в базе связей, поэтому приводится к одному виду.
        public string Name
        {
            get => _name;
            set => _name = NormalizeName(value);
        }

        public static string NormalizeName(string? name) => (name ?? string.Empty).Replace(" ", "_").ToUpper();

        /// <summary>Все заголовки файла магазина как есть — по ним файл узнаётся при загрузке.</summary>
        public HashSet<string> UnmappedHeaders
        {
            get => _unmappedHeaders;
            set => _unmappedHeaders = value is null ? [] : [.. value.Where(v => v is not null).Select(v => v.Trim())];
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

        /// <summary>Логическая колонка → её заголовок в файле магазина; только указанные в шаблоне.</summary>
        public Dictionary<string, string> GetColumns()
        {
            Dictionary<string, string> columns = [];
            Add(ConstColumn.Article, Article);
            Add(ConstColumn.Price, Price);
            Add(ConstColumn.PriceOld, OldPrice);
            Add(ConstColumn.Quantity, Quantity);
            Add(ConstColumn.Availability, Availability);
            Add(ConstColumn.Discount, Discount);
            Add(ConstColumn.DiscountFrom, DiscountDateStart);
            Add(ConstColumn.DiscountTo, DiscountDateEnd);
            return columns;

            void Add(string column, string? header)
            {
                if (!string.IsNullOrWhiteSpace(header))
                    columns[column] = header.Trim();
            }
        }

        /// <summary>Глубокая копия — чтобы правки в окне шаблонов не меняли общий экземпляр до сохранения.</summary>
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