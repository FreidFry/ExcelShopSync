using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Operations;

namespace Business.Services
{
    public class SyncQuantity : ISyncOperation
    {
        public static OperationInfo Info { get; } =
            new(OperationIds.SyncQuantities, "MainWindow.SyncQuantity")
            {
                DescriptionKey = "MainWindow.SyncQuantityHint",
                SourceColumns = [ConstColumn.Quantity],
                Columns = [ConstColumn.Quantity],
                GroupKey = "MainWindow.GroupStock",
            };

        public List<string> Errors { get; } = [];

        public Action<RowContext>? OpenSheet(SheetContext sheet)
        {
            var column = sheet.Column(ConstColumn.Quantity);
            if (column == 0)
                return null;

            return row =>
            {
                if (row.Product?.Quantity is { } quantity)
                    sheet.Page.WriteCell(row.Number, column, quantity);
            };
        }
    }
}
