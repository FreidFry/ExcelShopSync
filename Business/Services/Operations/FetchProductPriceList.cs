using Business.Extensions;
using Business.Persistence.DefaultValues;
using Business.Persistence.ShopData.Mappings;
using Core.Abstracts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Properties;
using OfficeOpenXml;

namespace Business.Services.Operations
{
    public class FetchProductPriceList(
        IProductStorage productStorage,
        IShopStorage shopStorage,
        ILogger logger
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
            if (ProductProcessingOptions.ShouldSyncPrices && priceCol > 0)
            {
                var val = ws.GetDecimal(row, priceCol);
                if (val.HasValue)
                    product.Price = val.Value;
            }

            if (ProductProcessingOptions.ShouldSyncQuantities && qtyCol > 0)
            {
                var val = ws.GetQuantity(row, qtyCol);
                if (val.HasValue)
                    product.Quantity = val.Value;
            }

            if (ProductProcessingOptions.ShouldSyncAvailability && availCol > 0)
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
