using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Operations;
using Core.Properties;
using static Business.Extensions.ExcelRangeExtensions;

namespace Business.Services
{
    /// <summary>
    /// Наценка на цены целевых файлов. Идёт после переноса цен,
    /// чтобы наценка применялась к уже обновлённой цене. Множитель — <c>ProductProcessingOptions.PriceIncreaseMultiplier</c>.
    /// </summary>
    public class IncreasePricePercent(ProductProcessingOptions options) : ISyncOperation
    {
        public static OperationInfo Info { get; } =
            new(OperationIds.IncreasePrices, "MainWindow.IncreasePricePercent")
            {
                RunAfter = [OperationIds.SyncPrices],
                DescriptionKey = "MainWindow.IncreasePriceRowHint",
                NeedsSource = false,
                Columns = [ConstColumn.Price],
                GroupKey = "MainWindow.GroupPrices",
                Options = [SyncPrice.Round],
            };

        public List<string> Errors { get; } = [];

        public Action<RowContext>? OpenSheet(SheetContext sheet)
        {
            var (page, worksheet) = (sheet.Page, sheet.Worksheet);
            var priceColumn = sheet.Column(ConstColumn.Price);
            if (priceColumn == 0)
                return null;

            // Новая цена пишется в колонку старой цены, если она есть, иначе — в колонку цены.
            var writeColumn = sheet.Column(ConstColumn.PriceOld) is > 0 and var oldPrice ? oldPrice : priceColumn;

            return row =>
            {
                // Общая цена объединённых строк уже увеличена на первой из них: иначе наценка
                // накрутилась бы столько раз, сколько строк в объединении.
                if (worksheet.IsHiddenByMerge(row.Number, writeColumn))
                    return;

                // Округляется только результат: округлённая заранее цена дала бы лишнюю единицу.
                decimal? price = page.ExactPrices.TryGetValue(row.Number, out var exact)
                    ? exact
                    : worksheet.GetNumber(row.Number, priceColumn);
                if (price is null or < 0)
                    return;

                var priceValue = RoundDecimal(
                    price.Value * options.PriceIncreaseMultiplier,
                    options.IsSelected(OperationIds.RoundPrices) ? 0 : 2
                );

                page.WriteCell(row.Number, writeColumn, priceValue);
            };
        }
    }
}
