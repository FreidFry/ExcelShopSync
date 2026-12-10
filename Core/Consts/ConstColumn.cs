namespace Core.Consts
{
    /// <summary>
    /// Логические имена колонок, к которым сводятся заголовки файлов (см. <c>ColumnMappingPriceList</c>).
    /// <c>Complect*</c> — второй блок колонок прайс-листа (комплекты), читается отдельно от основного.
    /// </summary>
    public static class ConstColumn
    {
        public const string Article = "Article";
        // Значения — внутренние ключи (в файлы и шаблоны не попадают), так что опечатка «Compect» ни на что не влияет.
        public const string ComplectArticle = "CompectArticle";
        public const string Price = "Price";
        public const string ComplectPrice = "CompectPrice";
        public const string PriceOld = "PriceOld";
        public const string Quantity = "Quantity";
        public const string ComplectQuantity = "CompectQuantity";
        public const string Availability = "Availability";
        public const string ComplectAvailability = "CompectAvailability";
        public const string Discount = "Discount";
        public const string DiscountFrom = "DiscountFrom";
        public const string DiscountTo = "DiscountTo";
    }
}
