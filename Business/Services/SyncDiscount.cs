using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Operations;

namespace Business.Services
{
    public class SyncDiscount : ISyncOperation
    {
        public static OperationInfo Info { get; } =
            new(OperationIds.SyncDiscounts, "MainWindow.SyncDiscount")
            {
                DescriptionKey = "MainWindow.SyncDiscountHint",
                SourceColumns = [ConstColumn.Discount],
                Columns = [ConstColumn.Discount],
                GroupKey = "MainWindow.GroupDiscounts",
            };

        public List<string> Errors { get; } = [];

        public Action<RowContext>? OpenSheet(SheetContext sheet)
        {
            var column = sheet.Column(ConstColumn.Discount);
            if (column == 0)
                return null;

            return row =>
            {
                if (row.Product?.Discount is { } discount)
                    sheet.Page.WriteDiscount(row.Number, column, discount);
            };
        }
    }
}
