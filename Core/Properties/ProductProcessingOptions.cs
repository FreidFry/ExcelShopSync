namespace Core.Properties
{
    /// <summary>
    /// Параметры одного запуска обработки (какие задачи выбраны, округление, наценка).
    /// Один экземпляр на приложение через DI; заполняется главным окном перед запуском.
    /// </summary>
    public sealed class ProductProcessingOptions
    {
        /// <summary>Наценка выше этого значения требует подтверждения пользователя.</summary>
        public const decimal ConfirmIncreaseAbove = 200;

        public bool ShouldRoundPrices { get; set; }

        public bool ShouldSyncPrices { get; set; }

        public bool ShouldSyncQuantities { get; set; }

        public bool ShouldSyncAvailability { get; set; }

        public bool ShouldSyncDiscounts { get; set; }

        public bool ShouldIncreasePrices { get; set; }

        public bool ShouldSyncDiscountDate { get; set; }

        public bool ShouldFindMissingProducts { get; set; }

        public bool ShouldZeroMissingStock { get; set; }

        public DateTime MinDateActually { get; set; } = new DateTime(2025, 1, 1);

        /// <summary>Множитель цены для «Повышения цены»: 1.1 означает +10%.</summary>
        public decimal PriceIncreaseMultiplier { get; set; } = 1;

        /// <summary>
        /// Устанавливает флаг по имени свойства (имена совпадают с Tag флажков в окне).
        /// Возвращает false, если такого флага нет.
        /// </summary>
        public bool TrySetFlag(string name, bool value)
        {
            switch (name)
            {
                case nameof(ShouldRoundPrices): ShouldRoundPrices = value; break;
                case nameof(ShouldSyncPrices): ShouldSyncPrices = value; break;
                case nameof(ShouldSyncQuantities): ShouldSyncQuantities = value; break;
                case nameof(ShouldSyncAvailability): ShouldSyncAvailability = value; break;
                case nameof(ShouldSyncDiscounts): ShouldSyncDiscounts = value; break;
                case nameof(ShouldIncreasePrices): ShouldIncreasePrices = value; break;
                case nameof(ShouldSyncDiscountDate): ShouldSyncDiscountDate = value; break;
                case nameof(ShouldFindMissingProducts): ShouldFindMissingProducts = value; break;
                case nameof(ShouldZeroMissingStock): ShouldZeroMissingStock = value; break;
                default: return false;
            }
            return true;
        }

        /// <summary>
        /// Переводит введённое число в множитель цены, как описано в README:
        /// меньше 100 — процент наценки (10 → ×1.10), от 100 — процент от цены (110 → ×1.10).
        /// 0 и 100 цену не меняют. Отрицательные значения недопустимы.
        /// </summary>
        public static bool TryGetPriceMultiplier(decimal input, out decimal multiplier)
        {
            multiplier = 1;
            if (input < 0)
                return false;
            multiplier = input < 100 ? 1 + input / 100 : input / 100;
            return true;
        }
    }
}
