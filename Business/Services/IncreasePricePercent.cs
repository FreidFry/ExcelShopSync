using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Operations;
using Core.Properties;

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

                if (page.GetExactPrice(row.Number, priceColumn) is { } price and >= 0)
                    page.WritePrice(row.Number, writeColumn, price * options.PriceIncreaseMultiplier);
            };
        }
    }
}
