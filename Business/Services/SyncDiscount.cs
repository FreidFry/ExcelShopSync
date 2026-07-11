using Business.Extensions;
using Business.Persistence.DefaultValues;
using Business.Services.Storage;
using Core.Attributes;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;
using Core.Properties;

namespace Business.Services
{
    /// <summary>
    /// Synchronizes product discount values into target Excel files.
    /// </summary>
    [Task(nameof(ProductProcessingOptions.ShouldSyncDiscounts), 3)]
    public class SyncDiscount(
        IProductStorage productStorage,
        IFileStorage fileStorage,
        IDatabaseSearcher databaseSearcher,
        ILocalizationService localizationService
    ) : IExecuteOperation
    {
        /// <summary>
        /// Tracks the shop currently being processed.
        /// </summary>
        private string _shopName = string.Empty;

        /// <summary>
        /// Gets the list of errors produced during synchronization.
        /// </summary>
        public List<string> Errors { get; } = [];

        /// <summary>
        /// Applies discount updates across all target files.
        /// </summary>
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

        /// <summary>
        /// Updates discount values in the specified file.
        /// </summary>
        /// <param name="file">The file to modify.</param>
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

        /// <summary>
        /// Writes discount values for the given worksheet.
        /// </summary>
        /// <param name="page">The worksheet abstraction to update.</param>
        private void ProcessPage(IExcelSheet page)
        {
            var worksheet = page.GetWorksheet();

            var headers = page.InitialHeadersTuple(ConstColumn.Discount);

            if (headers.AnyIsNullOrEmpty())
                return;

            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var localArticle = worksheet.GetArticle(row, headers.articleColumn);
                if (localArticle == null)
                    continue;
                var article = databaseSearcher.SearchProduct(_shopName, localArticle);

                var product = productStorage.FindProduct(article);
                if (product != null && product.Discount != null)
                    worksheet.WriteCell(row, headers.neededColumn, product.Discount.Value);
            }
        }
    }
}
