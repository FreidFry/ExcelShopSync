using Business.Extensions;
using Business.Persistence.DefaultValues;
using Core.Attributes;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;
using Core.Properties;

namespace Business.Services
{
    [Task(nameof(ProductProcessingOptions.ShouldSyncQuantities), 2)]
    public class SyncQuantity(
        IProductStorage productStorage,
        IFileStorage fileStorage,
        IDatabaseSearcher databaseSearcher,
        ILocalizationService localizationService
    ) : IExecuteOperation
    {
        private string _shopName = string.Empty;

        public List<string> Errors { get; } = [];

        public async Task Execute()
        {
            foreach (var file in fileStorage.Target)
            {
                if (file.ShopName == null)
                {
                    var msg = localizationService.GetErrorString("ErrorNoShopName");
                    var formatted = string.Format(msg, file.FileName);
                    Errors.Add(formatted);
                    continue;
                }
                _shopName = file.ShopName;
                ProcessFile(file);
            }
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

            var headers = page.InitialHeadersTuple(ConstColumn.Quantity);

            if (headers.AnyIsNullOrEmpty())
                return;

            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var localArticle = worksheet.GetArticle(row, headers.articleColumn);
                if (localArticle == null)
                    continue;
                var article = databaseSearcher.SearchProduct(_shopName, localArticle);

                var product = productStorage.FindProduct(article);

                if (product != null && product.Quantity.HasValue)
                    worksheet.WriteCell(row, headers.neededColumn, product.Quantity.Value);
            }
        }
    }
}
