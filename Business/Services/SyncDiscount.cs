using Business.Extensions;
using Business.Pipeline;
using Core.Consts;

namespace Business.Services
{
    public class SyncDiscount : ISyncOperation
    {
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
