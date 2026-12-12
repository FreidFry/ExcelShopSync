using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Interfaces.Common;
using Core.Operations;

namespace Business.Services
{
    /// <summary>
    /// Перенос дат начала и конца скидки. Даты пишутся в формате шаблона целевого магазина
    /// (<c>ShopTemplate.DataFormat</c>), а в ячейки с форматом даты — датой Excel.
    /// </summary>
    public class SyncDiscountDate(ILocalizationService localizationService) : ISyncOperation
    {
        public static OperationInfo Info { get; } =
            new(OperationIds.SyncDiscountDate, "MainWindow.DiscountDate")
            {
                DescriptionKey = "MainWindow.DiscountDateHint",
                SourceColumns = [ConstColumn.DiscountFrom, ConstColumn.DiscountTo],
                Columns = [ConstColumn.DiscountFrom, ConstColumn.DiscountTo],
                GroupKey = "MainWindow.GroupDiscounts",
            };

        public List<string> Errors { get; } = [];

        public Action<RowContext>? OpenSheet(SheetContext sheet)
        {
            var (from, to) = (sheet.Column(ConstColumn.DiscountFrom), sheet.Column(ConstColumn.DiscountTo));
            if (from == 0 && to == 0)
                return null;

            // Без формата неизвестно, какую запись даты примет магазин, поэтому не угадываем.
            var format = sheet.Template?.DataFormat;
            if (string.IsNullOrWhiteSpace(format))
            {
                var msg = localizationService.GetErrorString("DateFormatNotSet");
                var error = string.Format(msg, sheet.File.FileName, sheet.ShopName);
                if (!Errors.Contains(error))
                    Errors.Add(error);
                return null;
            }

            return row =>
            {
                if (row.Product?.DiscountFrom is { } start && from != 0)
                    sheet.Page.WriteDate(row.Number, from, start, format);

                if (row.Product?.DiscountTo is { } end && to != 0)
                    sheet.Page.WriteDate(row.Number, to, end, format);
            };
        }
    }
}
