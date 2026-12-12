using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Interfaces.Common;
using Core.Operations;

namespace Business.Services
{
    /// <summary>Перенос наличия: статус записывается тем словом, которое задано в шаблоне магазина.</summary>
    public class SyncAvailability(ILocalizationService localizationService) : ISyncOperation
    {
        public static OperationInfo Info { get; } =
            new(OperationIds.SyncAvailability, "MainWindow.SyncAvailability")
            {
                DescriptionKey = "MainWindow.SyncAvailabilityHint",
                SourceColumns = [ConstColumn.Availability],
                Columns = [ConstColumn.Availability],
                GroupKey = "MainWindow.GroupStock",
            };

        public List<string> Errors { get; } = [];

        public Action<RowContext>? OpenSheet(SheetContext sheet)
        {
            var column = sheet.Column(ConstColumn.Availability);
            if (column == 0)
                return null;

            if (sheet.Template is not { } template)
            {
                AddError(string.Format(localizationService.GetErrorString("ErrorNoShopName"), sheet.File.FileName));
                return null;
            }

            return row =>
            {
                if (row.Product?.Availability is not { } availability)
                    return;

                // В шаблоне не задано, как магазин пишет этот статус: пустое значение стёрло бы ячейку.
                var value = template.AvailabilityMap.GetValueOrDefault(availability);
                if (string.IsNullOrWhiteSpace(value))
                {
                    AddError(
                        string.Format(
                            localizationService.GetString("RunReport", "AvailabilityNotMapped"),
                            sheet.File.FileName,
                            sheet.ShopName,
                            localizationService.GetString("ShopManagerWindow", availability)
                        )
                    );
                    return;
                }

                sheet.Page.WriteStatus(row.Number, column, value);
            };
        }

        // Одна и та же ошибка повторяется на каждой строке — сообщаем о ней один раз.
        private void AddError(string error)
        {
            if (!Errors.Contains(error))
                Errors.Add(error);
        }
    }
}
