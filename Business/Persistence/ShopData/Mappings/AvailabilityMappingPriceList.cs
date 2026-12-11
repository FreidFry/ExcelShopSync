using Core.Consts;

namespace Business.Persistence.ShopData.Mappings
{
    internal static class AvailabilityMappingPriceList
    {
        public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Template =
            new Dictionary<string, IReadOnlyList<string>>
            {
                [ConstAvailability.OnOrder] =
                [
                    "Под заказ",
                    "Під замовлення",
                    "OnOrder"
                ],
                [ConstAvailability.ReadyToGo] =
                [
                    "Готов к отправке",
                    "Готово к отправке",
                    "Готове до відправки",
                    "Готово до відправки",
                    "ReadyToGo",
                ],
                [ConstAvailability.OutOfStock] =
                [
                    "Нет в наличии",
                    "Немає у наявності",
                    "Немає в наявності",
                    "OutOfStock",
                ],
                [ConstAvailability.InStock] =
                [
                    "В наличии",
                    "У наявності",
                    "В наявності",
                    "InStock"
                ],
            };

        /// <summary>
        /// Статус по стандартному названию (без учёта регистра и пробелов по краям) или <c>null</c>, если оно неизвестно.
        /// </summary>
        public static string? Identify(string? value) =>
            value == null
                ? null
                : Template.FirstOrDefault(x => x.Value.Contains(value.Trim(), StringComparer.OrdinalIgnoreCase)).Key;
    }
}
