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
using Core.Reports;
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

            Dictionary<string, int> columns = [];
            var hasProducts = false;

            // Первая строка тоже читается: в прайс-листах заголовки бывают в любой строке
            // и повторяются перед блоками, поэтому номера колонок обновляются на ходу.
            foreach (var row in worksheet.GetFullRowRange())
            {
                var headers = ColumnMappingPriceList.FindColumns(worksheet.GetRowValueColumnMap(row));
                if (headers.Count > 0)
                {
                    logger.Log($"In {row} row headers");
                    // Новый блок: без сброса колонка, которой в нём нет, читалась бы на прежнем месте,
                    // и ценой становилось чужое число. Шапка из нескольких строк — один блок: товаров между ними нет.
                    if (hasProducts && headers.ContainsKey(ConstColumn.Article))
                        columns.Clear();
                    foreach (var (column, number) in headers)
                        columns[column] = number;
                    hasProducts = false;
                    continue;
                }

                hasProducts |= ReadProduct(
                    ConstColumn.Article,
                    ConstColumn.Price,
                    ConstColumn.Quantity,
                    ConstColumn.Availability
                );
                hasProducts |= ReadProduct(
                    ConstColumn.ComplectArticle,
                    ConstColumn.ComplectPrice,
                    ConstColumn.ComplectQuantity,
                    ConstColumn.ComplectAvailability
                );

                bool ReadProduct(string articleName, string price, string quantity, string availability)
                {
                    if (
                        !columns.TryGetValue(articleName, out var articleColumn)
                        || worksheet.GetArticle(row, articleColumn) is not { } article
                    )
                        return false;
                    SetProductData(
                        article,
                        columns.GetValueOrDefault(price),
                        columns.GetValueOrDefault(quantity),
                        columns.GetValueOrDefault(availability),
                        row,
                        worksheet
                    );
                    return true;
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
                    product.Quantity = val.Value;
            }

            if (options.IsSelected(OperationIds.SyncAvailability) && availCol > 0)
            {
                var unidentified = ws.GetString(row, availCol);
                var val = AvailabilityMappingPriceList.Identify(unidentified);
                if (!string.IsNullOrEmpty(val))
                    product.Availability = val;
                else if (!string.IsNullOrWhiteSpace(unidentified))
                    productStorage.Skipped.Add(
                        CreateSkipped(
                            ws.Name,
                            row,
                            article,
                            ConstColumn.Availability,
                            unidentified,
                            SkipReason.UnknownAvailability
                        )
                    );
            }

            productStorage.Skipped.AddRange(
                CompareDuplicate(productStorage.FindProduct(article), product, ws.Name, row)
            );
            productStorage.AddProduct(product);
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
