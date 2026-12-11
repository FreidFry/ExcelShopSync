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
    /// Загрузка товаров из прайс-листа. Лист читается по разметке пользователя (<see cref="SheetLayout"/>),
    /// а без неё — по известным заголовкам (<c>ColumnMappingPriceList</c>). В строке может быть сколько угодно
    /// товаров, у каждого свои колонки (<see cref="ColumnPair"/>).
    /// </summary>
    public class FetchProductPriceList(
        IProductStorage productStorage,
        IShopStorage shopStorage,
        ILogger logger,
        ProductProcessingOptions options
    ) : BaseProductImporter(shopStorage, logger), IFetchPriceListProduct
    {
        /// <summary>Узнаются ли по заголовкам артикул и хотя бы одно значение: иначе из файла ничего не прочитать.</summary>
        public static bool HasKnownHeaders(IExcelFile file) =>
            file.SheetList.Any(page =>
            {
                var worksheet = page.GetWorksheet();
                List<HeaderCell> headers = [];
                foreach (var row in worksheet.GetFullRowRange())
                {
                    var found = ColumnMappingPriceList.FindHeaders(worksheet.GetRowTexts(row));
                    if (found.Count == 0)
                        continue;
                    headers.AddRange(found);
                    if (ColumnMappingPriceList.BuildPairs(headers).Any(p => p.HasValues))
                        return true;
                }
                return false;
            });

        protected override void ProcessPage(IExcelSheet page)
        {
            var worksheet = page.GetWorksheet();

            var layout = SourceFile?.PriceList?.Layout.Sheets.Find(s => s.Sheet == page.SheetName);
            if (layout is { Blocks.Count: > 0 })
                ReadByLayout(worksheet, layout);
            else
                ReadByHeaders(worksheet);
        }

        private void ReadByLayout(ExcelWorksheet worksheet, SheetLayout layout)
        {
            var next = 0;
            List<ColumnPair> pairs = [];
            foreach (var row in worksheet.GetFullRowRange())
            {
                while (next < layout.Blocks.Count && layout.Blocks[next].StartRow <= row)
                    pairs = layout.Blocks[next++].Pairs;

                ReadRow(worksheet, row, pairs);
            }
        }

        private void ReadByHeaders(ExcelWorksheet worksheet)
        {
            List<HeaderCell> headers = [];
            List<ColumnPair> pairs = [];
            var hasProducts = false;

            // Первая строка тоже читается: в прайс-листах заголовки бывают в любой строке
            // и повторяются перед блоками, поэтому номера колонок обновляются на ходу.
            foreach (var row in worksheet.GetFullRowRange())
            {
                var found = ColumnMappingPriceList.FindHeaders(worksheet.GetRowTexts(row));
                if (found.Count > 0)
                {
                    logger.Log($"In {row} row headers");
                    // Новый блок: без сброса колонка, которой в нём нет, читалась бы на прежнем месте,
                    // и ценой становилось чужое число. Шапка из нескольких строк — один блок: товаров между ними нет.
                    if (hasProducts && found.Any(h => h.Name == ConstColumn.Article))
                        headers.Clear();
                    headers.RemoveAll(old => found.Any(h => (h.Name, h.IsSet) == (old.Name, old.IsSet)));
                    headers.AddRange(found);
                    pairs = ColumnMappingPriceList.BuildPairs(headers);
                    hasProducts = false;
                    continue;
                }

                hasProducts |= ReadRow(worksheet, row, pairs);
            }
        }

        /// <returns><c>true</c>, если в строке был хотя бы один товар.</returns>
        private bool ReadRow(ExcelWorksheet worksheet, int row, List<ColumnPair> pairs)
        {
            var hasProducts = false;
            foreach (var pair in pairs)
            {
                // Шапка внутри размеченного блока — не товар.
                if (worksheet.GetArticle(row, pair.Article) is not { } article || ColumnMappingPriceList.IsStandard(article))
                    continue;
                SetProductData(article, pair, row, worksheet);
                hasProducts = true;
            }
            return hasProducts;
        }

        // Читаются только поля выбранных операций — остальные остаются null и не переносятся.
        private void SetProductData(string article, ColumnPair pair, int row, ExcelWorksheet ws)
        {
            var product = new Product { Article = article };
            var (priceCol, qtyCol, availCol) = (pair.Price ?? 0, pair.Quantity ?? 0, pair.Availability ?? 0);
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
