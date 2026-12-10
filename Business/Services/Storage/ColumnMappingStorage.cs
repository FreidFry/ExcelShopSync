using Core.Consts;
using Core.Entity;
using Core.Interfaces.Storage;

namespace Business.Services.Storage
{
    /// <summary>
    /// Варианты заголовков для каждой логической колонки. Пополняется названиями колонок
    /// из загружаемых шаблонов магазинов — так листы любых известных магазинов сопоставляются без шаблона.
    /// </summary>
    public class ColumnMappingStorage : IColumnMappingStorage
    {
        public Dictionary<string, List<string>> Columns { get; private set; } = [];

        [Obsolete("Не нужен?")]
        public void AddColumn(string key, List<string> values)
        {
            if (values == null || values.Count == 0)
                return;

            if (!Columns.TryGetValue(key, out var list))
            {
                list = [];
                Columns[key] = list;
            }

            list.AddRange(values);
        }

        public void AddColumn(string key, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;

            if (!Columns.TryGetValue(key, out var list))
            {
                list = [];
                Columns[key] = list;
            }

            list.Add(value);
        }

        public void AddColumn(ShopTemplate shop)
        {
            ArgumentNullException.ThrowIfNull(shop);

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
