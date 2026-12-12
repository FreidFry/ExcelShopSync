using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Operations;

namespace Business.Services
{
    /// <summary>
    /// Округляет до целых цены, записанные в этом запуске. Отдельной задачей после переноса и наценки, чтобы те считали
    /// по точным ценам: округлённая заранее цена дала бы лишнюю единицу.
    /// </summary>
    public class RoundPrices : ISyncOperation
    {
        public static OperationInfo Info { get; } =
            new(OperationIds.RoundPrices, "MainWindow.RoundUp")
            {
                RunAfter = [OperationIds.SyncPrices, OperationIds.IncreasePrices],
                DescriptionKey = "MainWindow.RoundUpHint",
                NeedsSource = false,
                ParentIds = [OperationIds.SyncPrices, OperationIds.IncreasePrices],
                SummaryKey = "MainWindow.SummaryRounded",
            };

        public List<string> Errors { get; } = [];

        public Action<RowContext>? OpenSheet(SheetContext sheet)
        {
            int[] columns = [sheet.Column(ConstColumn.Price), sheet.Column(ConstColumn.PriceOld)];
            return row =>
            {
                foreach (var column in columns)
                    sheet.Page.RoundPrice(row.Number, column);
            };
        }
    }
}
