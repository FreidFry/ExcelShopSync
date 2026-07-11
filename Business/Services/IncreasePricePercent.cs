using Business.Extensions;
using Business.Persistence.DefaultValues;
using Core.Attributes;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;
using Core.Properties;
using static Business.Extensions.ExcelRangeExtensions;

namespace Business.Services
{
    [Task(nameof(ProductProcessingOptions.ShouldIncreasePrices), 6)]
    public class IncreasePricePercent(
        IFileStorage fileStorage,
        ILocalizationService localizationService
    ) : IExecuteOperation
    {
        public List<string> Errors { get; } = [];

        public async Task Execute()
        {
            foreach (var file in fileStorage.Target)
                ProcessFile(file);
        }

        private void ProcessFile(IExcelFile file)
        {
            if (file.SheetList == null)
            {
                var msg = localizationService.GetErrorString("ErrorNoSheets");
                var formatted = string.Format(msg, file.FileName);
                Errors.Add(formatted);
                return;
            }
            foreach (var page in file.SheetList)
                OperationWrapper.Try(() => ProcessPage(page), Errors, file.FileName);
        }

        private void ProcessPage(IExcelSheet page)
        {
            var worksheet = page.GetWorksheet();

            var headers = page.InitialHeadersTuple(ConstColumn.Price);

            if (headers.AnyIsNullOrEmpty())
                return;

            var oldPriceColumn = page.InitialNeedColumn(ConstColumn.PriceOld);
            if (oldPriceColumn == 0)
                oldPriceColumn = page.InitialNeedColumn(ConstColumn.Price);

            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var price = worksheet.GetDecimal(row, headers.neededColumn);
                if (price == null)
                    continue;
                var priceValue = (decimal)price * ProductProcessingOptions.priceIncreasePercentage;

                priceValue = RoundDecimal(
                    priceValue,
                    ProductProcessingOptions.ShouldRoundPrices ? 0 : 2
                );

                worksheet.WriteCell(row, oldPriceColumn, priceValue);
            }
        }
    }
}
