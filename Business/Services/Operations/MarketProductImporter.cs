using Business.Extensions;
using Business.Persistence.ShopData.Mappings;
using Business.Services.Reports;
using Core.Consts;
using Core.Abstracts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Reports;
using OfficeOpenXml;

namespace Business.Services.Operations
{
    /// <summary>
    /// Загрузка товаров из файла другого магазина — колонки берутся из его шаблона.
    /// Артикул сразу сводится к основному через связи в БД, чтобы целевой магазин нашёл товар по своему артикулу.
    /// </summary>
    public class MarketProductImporter(
        IProductStorage productStorage,
        ILogger logger,
        IShopStorage unknown,
        IDatabaseSearcher databaseSearcher
    ) : BaseProductImporter(unknown, logger), IFetchMarketProduct
    {
        protected override void ProcessPage(IExcelSheet page)
        {
            var headers = page.MappedHeaders;
            if (headers.IsNullOrEmpty())
                return;

            var articleCol = headers.TryGetValue(ConstColumn.Article, out var a) ? a : 0;
            var priceCol = headers.TryGetValue(ConstColumn.Price, out var p) ? p : 0;
            var quantityCol = headers.TryGetValue(ConstColumn.Quantity, out var q) ? q : 0;
            var availabilityCol = headers.TryGetValue(ConstColumn.Availability, out var av)
                ? av
                : 0;
            var discountCol = headers.TryGetValue(ConstColumn.Discount, out var d) ? d : 0;
            var discountFromCol = headers.TryGetValue(ConstColumn.DiscountFrom, out var df)
                ? df
                : 0;
            var discountToCol = headers.TryGetValue(ConstColumn.DiscountTo, out var dt) ? dt : 0;
            var worksheet = page.GetWorksheet();

            if (articleCol == 0)
            {
                logger.LogWarning($"{page.SheetName} not found article");
                return;
            }
            var withoutArticle = 0;
            var links = new SimilarArticles(string.IsNullOrEmpty(ShopName) ? [] : databaseSearcher.GetLinkedArticles(ShopName));
            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var localArticle = worksheet.GetArticle(row, articleCol);
                if (string.IsNullOrEmpty(localArticle))
                {
                    withoutArticle++;
                    continue;
                }
                var article =
                    ShopName == null
                        ? localArticle
                        : databaseSearcher.SearchProduct(ShopName, localArticle);

                // Связь записана другими символами: товар останется под артикулом магазина, и по основному его не найти.
                if (links.Find(localArticle) is { } linked)
                    productStorage.Warnings.Add(
                        CreateSkipped(page.SheetName, row, localArticle, ConstColumn.Article, linked, SkipReason.SimilarLink)
                    );

                SetProductData(
                    article,
                    priceCol,
                    quantityCol,
                    availabilityCol,
                    discountCol,
                    discountFromCol,
                    discountToCol,
                    row,
                    worksheet
                );
            }

            // Одна запись на лист: пустых оформленных строк бывают сотни тысяч, а каждая запись открывает файл журнала.
            if (withoutArticle > 0)
                logger.LogWarning($"{page.SheetName}: rows without article: {withoutArticle}");
        }

        private void SetProductData(
            string article,
            int priceCol,
            int qtyCol,
            int availCol,
            int discount,
            int discountFrom,
            int discountTo,
            int row,
            ExcelWorksheet ws
        )
        {
            var product = CreateProduct(article, ws.Name, row);

            if (Reads(ConstColumn.Price) && priceCol > 0)
            {
                var val = ReadNumber(
                    ws.GetPrice(row, priceCol),
                    ws,
                    row,
                    priceCol,
                    article,
                    ConstColumn.Price
                );
                if (val.HasValue)
                    product.Price = val.Value;
            }

            if (Reads(ConstColumn.Quantity) && qtyCol > 0)
            {
                var val = ReadNumber(
                    ws.GetQuantity(row, qtyCol),
                    ws,
                    row,
                    qtyCol,
                    article,
                    ConstColumn.Quantity
                );
                if (val.HasValue)
                    product.Quantity = val;
            }

            if (Reads(ConstColumn.Availability) && availCol > 0)
            {
                var val = ws.GetString(row, availCol);
                if (!string.IsNullOrWhiteSpace(val))
                {
                    // В карте магазина значения нет: пробуем стандартные названия («Нет в наличии» и т. п.).
                    // Остальное не угадываем: отсутствующий товар мог бы попасть в продажу.
                    // Пробел в конце в Excel не виден, поэтому слова сравниваются без крайних пробелов.
                    var statuses = (ShopTemplate?.AvailabilityMap ?? [])
                        .Where(a => a.Value?.Trim() == val.Trim())
                        .Select(a => a.Key)
                        .ToList();
                    if (statuses.Count > 1)
                        WarnAmbiguousStatus(ws, row, article, val);
                    product.Availability = statuses.FirstOrDefault() ?? AvailabilityMappingPriceList.Identify(val);
                    if (product.Availability == null)
                        productStorage.Skipped.Add(
                            CreateSkipped(
                                ws.Name,
                                row,
                                article,
                                ConstColumn.Availability,
                                val,
                                SkipReason.UnknownAvailability
                            )
                        );
                }
            }

            ReadDiscount(product, ws, row, discount, discountFrom, discountTo);

            productStorage.Skipped.AddRange(
                CompareDuplicate(productStorage.FindProduct(article), product, ws.Name, row)
            );
            productStorage.AddProduct(product);
        }

        private void ReadDiscount(Product product, ExcelWorksheet ws, int row, int discount, int discountFrom, int discountTo)
        {
            var syncDiscounts = Reads(ConstColumn.Discount) && discount > 0;
            var syncDates = Reads(ConstColumn.DiscountFrom) || Reads(ConstColumn.DiscountTo);
            if (!syncDiscounts && !syncDates)
                return;

            // Законченная акция снова включила бы скидку, которой уже нет.
            // Нечитаемая дата видна в «Пропущено» и тогда, когда переносится только скидка: её срок не проверен.
            var end = ReadDate(ws, row, discountTo, product.Article, ConstColumn.DiscountTo);
            if (end?.Date < DateTime.Today)
            {
                productStorage.Skipped.Add(
                    CreateSkipped(
                        ws.Name,
                        row,
                        product.Article,
                        ConstColumn.DiscountTo,
                        ws.GetString(row, discountTo),
                        SkipReason.ExpiredDiscount
                    )
                );
                return;
            }

            if (syncDiscounts)
                product.Discount = ReadNumber(
                    ws.GetDiscount(row, discount),
                    ws,
                    row,
                    discount,
                    product.Article,
                    ConstColumn.Discount
                );

            if (syncDates)
            {
                product.DiscountFrom = ReadDate(ws, row, discountFrom, product.Article, ConstColumn.DiscountFrom);
                product.DiscountTo = end;
            }
        }

        // Одна запись на слово в файле: оно повторяется почти в каждой строке.
        private void WarnAmbiguousStatus(ExcelWorksheet ws, int row, string article, string value)
        {
            var warning = CreateSkipped(
                ws.Name,
                row,
                article,
                ConstColumn.Availability,
                value.Trim(),
                SkipReason.AmbiguousStatus
            );
            if (
                !productStorage.Warnings.Any(w =>
                    w.Reason == warning.Reason && w.FilePath == warning.FilePath && w.Value == warning.Value
                )
            )
                productStorage.Warnings.Add(warning);
        }

        private DateTime? ReadDate(ExcelWorksheet ws, int row, int column, string article, string name)
        {
            if (column == 0)
                return null;

            var date = ws.GetDate(row, column, ShopTemplate?.DataFormat);
            var text = ws.GetString(row, column);
            if (date == null && !string.IsNullOrWhiteSpace(text))
                productStorage.Skipped.Add(
                    CreateSkipped(ws.Name, row, article, name, text, SkipReason.BadSourceDate)
                );
            return date;
        }

        // Непустое значение, которое не стало числом, показываем пользователю: иначе товар молча
        // остался бы со старым значением.
        private decimal? ReadNumber(
            decimal? value,
            ExcelWorksheet ws,
            int row,
            int column,
            string article,
            string name
        )
        {
            var text = ws.GetString(row, column);
            if (value == null && !string.IsNullOrWhiteSpace(text))
                productStorage.Skipped.Add(
                    CreateSkipped(ws.Name, row, article, name, text, SkipReason.BadSourceNumber)
                );
            return value;
        }
    }
}
