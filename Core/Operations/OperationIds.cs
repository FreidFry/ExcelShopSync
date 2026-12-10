namespace Core.Operations
{
    /// <summary>
    /// Имена встроенных операций и параметров. Значения менять нельзя:
    /// под ними выбор пользователя уже сохранён в session.json.
    /// </summary>
    public static class OperationIds
    {
        public const string RoundPrices = "ShouldRoundPrices";
        public const string SyncPrices = "ShouldSyncPrices";
        public const string IncreasePrices = "ShouldIncreasePrices";
        public const string SyncAvailability = "ShouldSyncAvailability";
        public const string SyncQuantities = "ShouldSyncQuantities";
        public const string SyncDiscounts = "ShouldSyncDiscounts";
        public const string SyncDiscountDate = "ShouldSyncDiscountDate";
        public const string FindMissingProducts = "ShouldFindMissingProducts";
        public const string ZeroMissingStock = "ShouldZeroMissingStock";
    }
}
