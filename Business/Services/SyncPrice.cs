using Business.Extensions;
using Business.Persistence.DefaultValues;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;
using Core.Properties;
using Core.Attributes;

namespace Business.Services
{
    /// <summary>
    /// Synchronizes product prices into target Excel files using fetched product data.
    /// </summary>
    [Task(nameof(ProductProcessingOptions.ShouldSyncPrices), 0)]
    public class SyncPrice(IProductStorage dataProduct, IFileStorage fileStorage, IDatabaseSearcher databaseSearcher, ILocalizationService localizationService)
        : IExecuteOperation
    {
        /// <summary>
        /// Stores the shop currently being processed.
        /// </summary>
        private string _shopName = string.Empty;

        /// <summary>
        /// Gets the collection of errors generated during execution.
        /// </summary>
        public List<string> Errors { get; } = [];

        /// <summary>
        /// Iterates over all target files and applies price updates.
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
        /// Updates price values in the provided file across all worksheets.
        /// </summary>
        /// <param name="file">The target file to modify.</param>
        private void ProcessFile(IExcelFile file)
        {
            if (file.SheetList == null)
            {
                var msg = localizationService.GetErrorString("ErrorNoSheets");
                var formatted = string.Format(msg, file.FileName);
                Errors.Add(formatted);
                return;
            }
            foreach (var page in file.SheetList) OperationWrapper.Try(() => ProcessPage(page), Errors, file.FileName);
        }

        /// <summary>
        /// Writes price values for each row in the specified worksheet.
        /// </summary>
        /// <param name="page">The worksheet abstraction to update.</param>
        private void ProcessPage(IExcelSheet page)
        {
            var worksheet = page.Worksheet;

            var headers = page.InitialHeadersTuple(ColumnConstants.Price);

            if (headers.AnyIsNullOrEmpty()) return;

            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var localArticle = worksheet.GetArticle(row, headers.articleColumn);
                if (localArticle == null) continue;
                
                var article = databaseSearcher.SearchProduct(_shopName, localArticle);
                
                if (dataProduct.Price.TryGetValue(article, out var value))
                    worksheet.WriteCell(row, headers.neededColumn, value);
            }
        }
    }
}
