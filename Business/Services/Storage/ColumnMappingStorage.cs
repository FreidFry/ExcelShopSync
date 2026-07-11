using Business.Persistence.DefaultValues;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;

namespace Business.Services.Storage
{
    /// <summary>
    /// Stores column mappings discovered from shop templates and manual additions.
    /// </summary>
    public class ColumnMappingStorage : IColumnMappingStorage
    {
        /// <inheritdoc />
        public Dictionary<string, List<string>> Columns { get; private set; } = [];

        /// <inheritdoc />
        public void AddColumn(string key, List<string> values)
        {
            if (Columns.ContainsKey(key))
            {
                Columns[key].AddRange(values);
            }
            else
            {
                Columns[key] = new List<string>(values);
            }
        }

        /// <inheritdoc />
        public void AddColumn(string key, string? value)
        {
            if (string.IsNullOrEmpty(value))
                return;
            if (Columns.ContainsKey(key))
                Columns[key].Add(value);
            else
                Columns[key] = [value];
        }

        /// <inheritdoc />
        public void AddColumn(IShopTemplate shop)
        {
            AddColumn(ConstColumn.Article, shop.Article);
            AddColumn(ConstColumn.Price, shop.Price);
            AddColumn(ConstColumn.PriceOld, shop.OldPrice);
            AddColumn(ConstColumn.Quantity, shop.Quantity);
            AddColumn(ConstColumn.Availability, shop.Availability);
            AddColumn(ConstColumn.Discount, shop.Discount);
            AddColumn(ConstColumn.DiscountFrom, shop.DiscountDateStart);
            AddColumn(ConstColumn.DiscountTo, shop.DiscountDateEnd);
        }
    }
}