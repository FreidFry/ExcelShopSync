using System.Globalization;
using Core.Consts;
using Core.Interfaces.Common;
using Core.Operations;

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

        /// <summary>Название задачи, как в окне. Ключ строки — «Файл.Ключ».</summary>
        public static string GetTitle(this ILocalizationService localization, OperationInfo operation) =>
            operation.TitleKey.Split('.', 2) is [var file, var key] ? localization.GetString(file, key) : operation.Id;

        /// <summary>Длительность этапа в секундах. Ноль выглядел бы как «не выполнялось».</summary>
        public static string GetDuration(this ILocalizationService localization, TimeSpan time) =>
            time < TimeSpan.FromMilliseconds(10)
                ? localization.GetString("RunReport", "TimeTiny")
                : string.Format(
                    localization.GetString("RunReport", "TimeSeconds"),
                    time.TotalSeconds.ToString("0.00", CultureInfo.CurrentCulture)
                );
    }
}
