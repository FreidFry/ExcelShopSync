namespace Core.Consts
{
    /// <summary>
    /// Логические статусы наличия. В шаблоне магазина каждому сопоставляется своё значение
    /// (<c>ShopTemplate.AvailabilityMap</c>), потому что магазины пишут наличие по-разному.
    /// </summary>
    public static class ConstAvailability
    {
        public const string InStock = "InStock";
        public const string OutOfStock = "OutOfStock";
        public const string OnOrder = "OnOrder";
        public const string ReadyToGo = "ReadyToGo";
    }
}
