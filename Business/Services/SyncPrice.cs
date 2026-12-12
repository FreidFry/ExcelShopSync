using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.Storage;
using Core.Operations;
using Core.Properties;
using Core.Reports;
using System.Globalization;
using static Business.Extensions.ExcelRangeExtensions;

namespace Business.Services
{
    /// <summary>
    /// Перенос цен. Если артикул повторяется в источниках с разными ценами, какую взять, решает пользователь.
    /// </summary>
    public class SyncPrice(
        ProductProcessingOptions options,
        IProductStorage productStorage,
        RunQuestions questions,
        ILocalizationService localizationService
    ) : ISyncOperation
    {
        private const string ReportResource = "RunReport";

        private enum PriceRule
        {
            Lowest,
            Highest,
            First,
        }

        // Товары, цена которых уже выбрана: артикул бывает в нескольких строках и файлах.
        private readonly HashSet<Product> _chosen = [];

        /// <summary>Округление — общий флажок переноса цен и наценки.</summary>
        public static OperationOption Round { get; } =
            new(
                OperationIds.RoundPrices,
                "MainWindow.RoundUp",
                "MainWindow.RoundUpHint",
                "MainWindow.SummaryRounded"
            );

        public static OperationInfo Info { get; } =
            new(OperationIds.SyncPrices, "MainWindow.SyncPrice")
            {
                DescriptionKey = "MainWindow.SyncPriceHint",
                SourceColumns = [ConstColumn.Price],
                Columns = [ConstColumn.Price],
                GroupKey = "MainWindow.GroupPrices",
                Options = [Round],
            };

        public List<string> Errors { get; } = [];

        public Action<RowContext>? OpenSheet(SheetContext sheet)
        {
            var (page, column) = (sheet.Page, sheet.Column(ConstColumn.Price));
            if (column == 0)
                return null;

            var round = options.IsSelected(OperationIds.RoundPrices);
            return row =>
            {
                if (row.Product is not { Price: not null } product)
                    return;

                // Здесь, а не до прохода: о товарах, которых в обновляемых файлах нет, спрашивать незачем.
                if (_chosen.Add(product))
                    ChoosePrice(product);
                var price = product.Price.Value;

                if (round && !sheet.Worksheet.IsHiddenByMerge(row.Number, column))
                    page.ExactPrices[row.Number] = price;
                page.WriteCell(row.Number, column, RoundDecimal(price, round ? 0 : 2));
            };
        }

        // Выбирается только цена: остальные значения товара по-прежнему из первой строки.
        private void ChoosePrice(Product product)
        {
            List<(decimal Price, ProductSource? Source)> prices =
            [
                (product.Price!.Value, product.Source),
                .. productStorage.FindRepeats(product.Article).Where(p => p.Price != null).Select(p => (p.Price!.Value, p.Source)),
            ];
            var distinct = prices.Select(p => p.Price).Distinct().Order().ToList();
            if (distinct.Count == 1)
                return;

            var (lowest, highest, first) = (prices.MinBy(p => p.Price), prices.MaxBy(p => p.Price), prices[0]);
            var rule = questions.Ask(
                new RunQuestion<PriceRule>(
                    Text("RepeatedPriceTitle"),
                    Text("RepeatedPriceText", product.Article, string.Join("; ", distinct.Select(Format))),
                    [
                        (PriceRule.Lowest, Option("RepeatedPriceLowest", lowest)),
                        (PriceRule.Highest, Option("RepeatedPriceHighest", highest)),
                        (PriceRule.First, Option("RepeatedPriceFirst", first)),
                    ]
                )
                {
                    RepeatKey = nameof(PriceRule),
                }
            );
            var chosen = rule switch
            {
                PriceRule.Lowest => lowest.Price,
                PriceRule.Highest => highest.Price,
                _ => first.Price,
            };
            product.Price = chosen;

            // При чтении в «Пропущено» попало всё, что отличается от первой цены, а взята могла быть другая.
            productStorage.Skipped.RemoveAll(s =>
                s.Reason == SkipReason.DuplicateArticle && s.Article == product.Article && s.Column == ConstColumn.Price
            );
            foreach (var (price, source) in prices)
                if (price != chosen && source != null)
                    productStorage.Skipped.Add(
                        new SkippedRow(
                            source.FilePath,
                            source.FileName,
                            source.SheetName,
                            source.Row,
                            product.Article,
                            ConstColumn.Price,
                            price.ToString(),
                            SkipReason.DuplicateArticle
                        )
                    );

            string Option(string key, (decimal Price, ProductSource? Source) option) =>
                Text(key, Format(option.Price), option.Source?.FileName, option.Source?.SheetName, option.Source?.Row);
        }

        private string Text(string key, params object?[] values) =>
            string.Format(localizationService.GetString(ReportResource, key), values);

        private static string Format(decimal price) => price.ToString("0.####", CultureInfo.InvariantCulture);
    }
}
