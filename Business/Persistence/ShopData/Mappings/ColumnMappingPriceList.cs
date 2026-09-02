using Business.Persistence.DefaultValues;

namespace Business.Persistence.ShopData.Mappings
{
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
    }
}
