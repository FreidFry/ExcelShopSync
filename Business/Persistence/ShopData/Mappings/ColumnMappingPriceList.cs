using Core.Consts;

namespace Business.Persistence.ShopData.Mappings
{
    /// <summary>
    /// Известные названия колонок прайс-листа (ru / uk / en). У прайс-листа нет шаблона магазина,
    /// поэтому колонки ищутся по этим вариантам.
    /// </summary>
    public static class ColumnMappingPriceList
    {
        public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Template =
            new Dictionary<string, IReadOnlyList<string>>
            {
                [ConstColumn.Article] =
                [
                    "Article",
                    "Артикул"
                ],
                [ConstColumn.Price] =
                [
                    "Price",
                    "Ціна",
                    "Цена"
                ],
                [ConstColumn.Availability] =
                [
                    "Availability",
                    "Наличие",
                    "Наявність"
                ],
                [ConstColumn.ComplectArticle] =
                [
                    "ArticleComplect",
                    "Артикул комплекта",
                    "Артикул комплекту",
                ],
                [ConstColumn.ComplectPrice] =
                [
                    "PriceComplect",
                    "Цена комплекта",
                    "Ціна комплекту"
                ],
                [ConstColumn.ComplectAvailability] =
                [
                    "AvailabilityComplect",
                    "Наличие комплекта",
                    "Наявність комплекту",
                ],
            };

        /// <summary>Стандартный заголовок: встречается в любом прайс-листе, поэтому магазин по нему не узнать.</summary>
        public static bool IsStandard(string header) => Template.Values.Any(names => names.Contains(header));
    }
}
