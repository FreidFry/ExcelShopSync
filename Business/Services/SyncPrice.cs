using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Operations;
using Core.Properties;
using static Business.Extensions.ExcelRangeExtensions;

namespace Business.Services
{
    public class SyncPrice(ProductProcessingOptions options) : ISyncOperation
    {
        public List<string> Errors { get; } = [];

        public Action<RowContext>? OpenSheet(SheetContext sheet)
        {
            var (page, column) = (sheet.Page, sheet.Column(ConstColumn.Price));
            if (column == 0)
                return null;

            var round = options.IsSelected(OperationIds.RoundPrices);
            return row =>
            {
                if (row.Product?.Price is not { } price)
                    return;

                if (round && !sheet.Worksheet.IsHiddenByMerge(row.Number, column))
                    page.ExactPrices[row.Number] = price;
                page.WriteCell(row.Number, column, RoundDecimal(price, round ? 0 : 2));
            };
        }
    }
}
