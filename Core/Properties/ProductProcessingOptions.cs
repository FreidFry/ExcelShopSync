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

        // Имена, а не свойства: новая операция не должна требовать правки этого класса.
        private readonly HashSet<string> _selected = [];

        /// <summary>Выбрана ли операция или параметр (имена — <see cref="Operations.OperationIds"/>).</summary>
        public bool IsSelected(string id) => _selected.Contains(id);

        public void SetSelected(string id, bool value)
        {
            if (value)
                _selected.Add(id);
            else
                _selected.Remove(id);
        }

        public DateTime MinDateActually { get; set; } = new DateTime(2025, 1, 1);

        /// <summary>Множитель цены для «Повышения цены»: 1.1 означает +10%.</summary>
        public decimal PriceIncreaseMultiplier { get; set; } = 1;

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
