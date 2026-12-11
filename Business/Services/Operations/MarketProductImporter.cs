using Business.Extensions;
using Business.Persistence.ShopData.Mappings;
using Core.Consts;
using Core.Abstracts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Operations;
using Core.Properties;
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
        IDatabaseSearcher databaseSearcher,
        ProductProcessingOptions options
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
            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var localArticle = worksheet.GetArticle(row, articleCol);
                if (string.IsNullOrEmpty(localArticle))
                {
                    logger.LogWarning($"In {row} row empty article");
                    continue;
                }
                var article =
                    ShopName == null
                        ? localArticle
                        : databaseSearcher.SearchProduct(ShopName, localArticle);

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
            var product = new Product { Article = article };

            if (options.IsSelected(OperationIds.SyncPrices) && priceCol > 0)
            {
                var val = ReadNumber(
                    ws.GetDecimal(row, priceCol, options.IsSelected(OperationIds.RoundPrices)),
                    ws,
                    row,
                    priceCol,
                    article,
                    ConstColumn.Price
                );
                if (val.HasValue)
                    product.Price = val.Value;
            }

            if (options.IsSelected(OperationIds.SyncQuantities) && qtyCol > 0)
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

            if (options.IsSelected(OperationIds.SyncAvailability) && availCol > 0)
            {
                var val = ws.GetString(row, availCol);
                if (!string.IsNullOrWhiteSpace(val))
                {
                    // В карте магазина значения нет: пробуем стандартные названия («Нет в наличии» и т. п.).
                    // Остальное не угадываем: отсутствующий товар мог бы попасть в продажу.
                    product.Availability =
                        ShopTemplate?.AvailabilityMap.FirstOrDefault(a => a.Value == val).Key
                        ?? AvailabilityMappingPriceList.Identify(val);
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

            if (options.IsSelected(OperationIds.SyncDiscounts) && discount > 0)
            {
                var val = ReadNumber(
                    ws.GetDiscount(row, discount),
                    ws,
                    row,
                    discount,
                    article,
                    ConstColumn.Discount
                );
                if (val.HasValue)
                    product.Discount = val.Value;
            }

            if (options.IsSelected(OperationIds.SyncDiscountDate))
            {
                product.DiscountFrom = ReadDate(ws, row, discountFrom, article, ConstColumn.DiscountFrom);
                product.DiscountTo = ReadDate(ws, row, discountTo, article, ConstColumn.DiscountTo);
            }

            productStorage.Skipped.AddRange(
                CompareDuplicate(productStorage.FindProduct(article), product, ws.Name, row)
            );
            productStorage.AddProduct(product);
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

            // Даты раньше MinDateActually считаются неактуальными (старые акции) и не переносятся.
            return date > options.MinDateActually ? date : null;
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
