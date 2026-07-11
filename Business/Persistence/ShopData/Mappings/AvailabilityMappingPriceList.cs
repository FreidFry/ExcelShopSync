using Business.Persistence.DefaultValues;

namespace Business.Persistence.ShopData.Mappings
{
    /// <summary>
    /// Default availability value mappings for price list imports.
    /// </summary>
    internal static class AvailabilityMappingPriceList
    {
        /// <summary>
        /// Gets the mapping of standardized availability keys to possible textual representations.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Template = new Dictionary<string, IReadOnlyList<string>>
        {
            [ConstAvailability.OnOrder] = ["Под заказ", "Під замовлення", "OnOrder"],
            [ConstAvailability.ReadyToGo] = ["Готов к отправке", "Готове до відправки", "ReadyToGo"],
            [ConstAvailability.OutOfStock] = ["Нет в наличии", "Немає у наявності", "OutOfStock"],
            [ConstAvailability.InStock] = ["В наличии", "У наявності", "InStock"],
        };
    }
}
