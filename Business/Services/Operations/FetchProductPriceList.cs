using Business.Extensions;
using Core.Consts;
using Business.Persistence.ShopData.Mappings;
using Core.Abstracts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Operations;
using Core.Properties;
using OfficeOpenXml;

namespace Business.Services.Operations
{
    /// <summary>
    /// Загрузка товаров из прайс-листа. Колонки ищутся по известным названиям (<c>ColumnMappingPriceList</c>),
    /// а не по шаблону магазина: у прайс-листа его нет. Строка может содержать два товара —
    /// основной и комплект (колонки <c>Complect*</c>).
    /// </summary>
    public class FetchProductPriceList(
        IProductStorage productStorage,
        IShopStorage shopStorage,
        ILogger logger,
        ProductProcessingOptions options
    ) : BaseProductImporter(shopStorage, logger), IFetchPriceListProduct
    {
        protected override void ProcessPage(IExcelSheet page)
        {
            var worksheet = page.GetWorksheet();

            var article = 0;
            var price = 0;
            var quantity = 0;
            var availability = 0;

            var articleComp = 0;
            var priceComp = 0;
            var quantityComp = 0;
            var availabilityComp = 0;

            // Первая строка тоже читается: в прайс-листах заголовки бывают в любой строке
            // и повторяются перед блоками, поэтому номера колонок обновляются на ходу.
            foreach (var row in worksheet.GetFullRowRange())
            {
                var isHeader = false;
                var range = worksheet.GetRowValueColumnMap(row);

                article = article.GetColumnFromRange(range, ConstColumn.Article, ref isHeader);
                price = price.GetColumnFromRange(range, ConstColumn.Price, ref isHeader);
                quantity = quantity.GetColumnFromRange(range, ConstColumn.Quantity, ref isHeader);
                availability = availability.GetColumnFromRange(
                    range,
                    ConstColumn.Availability,
                    ref isHeader
                );

                articleComp = articleComp.GetColumnFromRange(
                    range,
                    ConstColumn.ComplectArticle,
                    ref isHeader
                );
                priceComp = priceComp.GetColumnFromRange(
                    range,
                    ConstColumn.ComplectPrice,
                    ref isHeader
                );
                quantityComp = quantityComp.GetColumnFromRange(
                    range,
                    ConstColumn.ComplectQuantity,
                    ref isHeader
                );
                availabilityComp = availabilityComp.GetColumnFromRange(
                    range,
                    ConstColumn.ComplectAvailability,
                    ref isHeader
                );

                if (isHeader)
                {
                    logger.Log($"In {row} row headers");
                    continue;
                }
                if (article != 0)
                {
                    var current = worksheet.GetArticle(row, article);
                    if (current != null)
                        SetProductData(current, price, quantity, availability, row, worksheet);
                }

                if (articleComp != 0)
                {
                    var currentComp = worksheet.GetArticle(row, articleComp);
                    if (currentComp != null)
                        SetProductData(
                            currentComp,
                            priceComp,
                            quantityComp,
                            availabilityComp,
                            row,
                            worksheet
                        );
                }
            }
        }

        // Читаются только поля выбранных операций — остальные остаются null и не переносятся.
        private void SetProductData(
            string article,
            int priceCol,
            int qtyCol,
            int availCol,
            int row,
            ExcelWorksheet ws
        )
        {
            var product = new Product { Article = article };
            if (options.IsSelected(OperationIds.SyncPrices) && priceCol > 0)
            {
                var val = ws.GetDecimal(row, priceCol, options.IsSelected(OperationIds.RoundPrices));
                if (val.HasValue)
                    product.Price = val.Value;
            }

            if (options.IsSelected(OperationIds.SyncQuantities) && qtyCol > 0)
            {
                var val = ws.GetQuantity(row, qtyCol);
                if (val.HasValue)
                    product.Quantity = val.Value;
            }

            if (options.IsSelected(OperationIds.SyncAvailability) && availCol > 0)
            {
                var unidentified = ws.GetString(row, availCol);
                var val = IdentifyAvailability(unidentified);
                if (!string.IsNullOrEmpty(val))
                    product.Availability = val;
            }

            productStorage.AddProduct(product);
        }

        private static string? IdentifyAvailability(string? availability)
        {
            if (availability == null)
                return null;
            var result = AvailabilityMappingPriceList
                .Template.FirstOrDefault(x => x.Value.Contains(availability))
                .Key;
            if (result == null)
                return null;
            return result;
        }
    }
}
