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
        ILogger logger
    ) : BaseProductImporter(shopStorage, logger), IFetchPriceListProduct
    {
        /// <summary>Узнаются ли по заголовкам артикул и хотя бы одно значение: иначе из файла ничего не прочитать.</summary>
        public static bool HasKnownHeaders(IExcelFile file) =>
            file.SheetList.Any(page => ReadRows(page.GetWorksheet()).Any(r => r.IsHeader && r.Pairs.Any(p => p.HasValues)));

        /// <summary>
        /// Строки листа с колонками, узнанными по заголовкам. Единственное место с правилами поиска заголовков:
        /// «Сведения о файле» показывают то же, что прочитает запуск.
        /// </summary>
        public static IEnumerable<PriceListRow> ReadRows(ExcelWorksheet worksheet)
        {
            List<HeaderCell> headers = [];
            List<ColumnPair> pairs = [];
            // Под шапкой уже были данные: следующая строка заголовков начинает новый блок.
            var hasData = true;

            // Первая строка тоже читается: в прайс-листах заголовки бывают в любой строке
            // и повторяются перед блоками, поэтому номера колонок обновляются на ходу.
            foreach (var row in worksheet.GetFullRowRange())
            {
                var found = ColumnMappingPriceList.FindHeaders(worksheet.GetRowTexts(row));
                var hasArticle = found.Exists(h => h.Name == ConstColumn.Article);
                if (found.Count > 0 && (hasArticle || !pairs.Exists(p => IsProduct(worksheet, row, p))))
                {
                    // Новый блок: без сброса колонка, которой в нём нет, читалась бы на прежнем месте,
                    // и ценой становилось чужое число. Шапка из нескольких строк — один блок: товаров между ними нет.
                    if (hasData && hasArticle)
                        headers.Clear();
                    // У колонки один смысл. Колонку артикула отдельная надпись под ней («Наличие») не отменяет:
                    // иначе товары ниже молча не прочитались бы.
                    if (!hasArticle)
                        found.RemoveAll(h => headers.Exists(old => old.Name == ConstColumn.Article && old.Column == h.Column));
                    headers.RemoveAll(old => found.Exists(h => h.Name == old.Name || h.Column == old.Column));
                    headers.AddRange(found);
                    pairs = ColumnMappingPriceList.BuildPairs(headers);
                    yield return new PriceListRow(row, true, hasData, pairs, []);
                    hasData = false;
                    continue;
                }

                // Таблица без узнанного артикула: её «Цена» не должна достаться артикулам другой таблицы ниже.
                if (pairs.Count == 0 && headers.Exists(h => HasValue(worksheet, row, h)))
                {
                    headers.Clear();
                    hasData = true;
                }

                var products = FindProducts(worksheet, row, pairs);
                hasData |= products.Count > 0;
                yield return new PriceListRow(row, false, false, pairs, products);
            }
        }

        /// <summary>
        /// В строке товар: есть и артикул, и его цена, количество или наличие. Заголовок в такой строке — от таблицы,
        /// стоящей рядом. Одного артикула мало: на его месте бывает название раздела.
        /// </summary>
        private static bool IsProduct(ExcelWorksheet worksheet, int row, ColumnPair pair) =>
            FindProducts(worksheet, row, [pair]).Count > 0
            && new[] { pair.Price, pair.Quantity, pair.Availability }.Any(c =>
                c is { } column
                // Название раздела, объединённое на всю ширину, — не значение.
                && worksheet.GetValueCell(row, column).Start.Column == column
                && worksheet.GetString(row, column) is { } text
                && !string.IsNullOrWhiteSpace(text)
                && !ColumnMappingPriceList.IsStandard(text)
            );

        // Под ценой и количеством ждём число: подпись «грн» под заголовком — ещё шапка.
        private static bool HasValue(ExcelWorksheet worksheet, int row, HeaderCell header) =>
            header.Name == ConstColumn.Availability
                ? AvailabilityMappingPriceList.Identify(worksheet.GetString(row, header.Column)) is { Length: > 0 }
                : worksheet.GetNumber(row, header.Column) != null;

        private static List<(string Article, ColumnPair Columns)> FindProducts(
            ExcelWorksheet worksheet,
            int row,
            List<ColumnPair> pairs
        )
        {
            List<(string, ColumnPair)> products = [];
            foreach (var pair in pairs)
                // Шапка внутри размеченного блока — не товар.
                if (worksheet.GetArticle(row, pair.Article) is { } article && !ColumnMappingPriceList.IsStandard(article))
                    products.Add((article, pair));
            return products;
        }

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

                foreach (var (article, columns) in FindProducts(worksheet, row, pairs))
                    SetProductData(article, columns, row, worksheet);
            }
        }

        private void ReadByHeaders(ExcelWorksheet worksheet)
        {
            foreach (var row in ReadRows(worksheet))
            {
                if (row.IsHeader)
                    logger.Log($"In {row.Row} row headers");
                foreach (var (article, columns) in row.Products)
                    SetProductData(article, columns, row.Row, worksheet);
            }
        }

        // Читаются только поля выбранных операций — остальные остаются null и не переносятся.
        private void SetProductData(string article, ColumnPair pair, int row, ExcelWorksheet ws)
        {
            var product = CreateProduct(article, ws.Name, row);
            var (priceCol, qtyCol, availCol) = (pair.Price ?? 0, pair.Quantity ?? 0, pair.Availability ?? 0);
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
                    product.Quantity = val.Value;
            }

            if (Reads(ConstColumn.Availability) && availCol > 0)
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
