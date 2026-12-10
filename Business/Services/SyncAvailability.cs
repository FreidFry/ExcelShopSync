using Business.Extensions;
using Core.Consts;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Properties;

namespace Business.Services
{
    /// <summary>
    /// Synchronizes product availability values into target Excel files and maps them using shop-specific rules.
    /// </summary>
    public class SyncAvailability(
        IProductStorage productStorage,
        IFileStorage fileStorage,
        IShopStorage shopMappings,
        IDatabaseSearcher databaseSearcher,
        ILocalizationService localizationService
    ) : IExecuteOperation
    {
        /// <summary>
        /// Tracks the name of the shop currently being processed.
        /// </summary>
        private string _shopName = string.Empty;

        /// <summary>
        /// Gets the collection of errors encountered during synchronization.
        /// </summary>
        public List<string> Errors { get; } = [];

        /// <summary>
        /// Iterates through all target files and applies availability updates.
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
        /// Updates availability values for the supplied file.
        /// </summary>
        /// <param name="file">The file to process.</param>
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
                OperationWrapper.Try(() => ProcessPage(page, file.FileName), Errors, file.FileName);
        }

        /// <summary>
        /// Writes availability values for each row in the provided worksheet using the shop mapping.
        /// </summary>
        /// <param name="page">The worksheet abstraction to update.</param>
        /// <param name="fileName">The file name shown in error messages.</param>
        private void ProcessPage(IExcelSheet page, string fileName)
        {
            var worksheet = page.GetWorksheet();

            var headers = page.InitialHeadersTuple(ConstColumn.Availability);

            if (headers.AnyIsNullOrEmpty())
                return;

            var shopTemplate = shopMappings.GetShopMapping(_shopName);
            if (shopTemplate == null)
            {
                AddError(string.Format(localizationService.GetErrorString("ErrorNoShopName"), fileName));
                return;
            }

            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var localArticle = worksheet.GetArticle(row, headers.articleColumn);
                if (localArticle == null)
                    continue;
                var article = databaseSearcher.SearchProduct(_shopName, localArticle);

                var product = productStorage.FindProduct(article);
                if (product?.Availability == null)
                    continue;

                // В шаблоне не задано, как магазин пишет этот статус: пустое значение стёрло бы ячейку.
                var value = shopTemplate.AvailabilityMap.GetValueOrDefault(product.Availability);
                if (string.IsNullOrWhiteSpace(value))
                {
                    AddError(
                        string.Format(
                            localizationService.GetString("RunReport", "AvailabilityNotMapped"),
                            fileName,
                            _shopName,
                            localizationService.GetString("ShopManagerWindow", product.Availability)
                        )
                    );
                    continue;
                }

                worksheet.WriteCell(row, headers.neededColumn, value);
            }
        }

        // Одна и та же ошибка повторяется на каждой строке — сообщаем о ней один раз.
        private void AddError(string error)
        {
            if (!Errors.Contains(error))
                Errors.Add(error);
        }
    }
}
