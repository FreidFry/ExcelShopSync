using Core.Consts;
using Core.Interfaces.Common;

namespace Business.Extensions
{
    public static class LocalizationServiceExtensions
    {
        /// <summary>
        /// Название логической колонки (<see cref="ConstColumn"/>) — такое же, как в окне шаблонов.
        /// Неизвестное возвращается как есть.
        /// </summary>
        public static string GetColumnName(this ILocalizationService localization, string column)
        {
            var key = column switch
            {
                ConstColumn.Article => "Article",
                ConstColumn.Price => "Price",
                ConstColumn.PriceOld => "OldPrice",
                ConstColumn.Quantity => "Quantity",
                ConstColumn.Availability => "Availability",
                ConstColumn.Discount => "Discount",
                ConstColumn.DiscountFrom => "DiscountStart",
                ConstColumn.DiscountTo => "DiscountEnd",
                _ => null,
            };
            return key == null ? column : localization.GetString("ShopManagerWindow", key);
        }
    }
}
