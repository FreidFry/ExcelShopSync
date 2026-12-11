using System.Globalization;
using Business.Extensions;
using Core.Consts;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;

namespace Business.Services
{
    /// <summary>
    /// Перенос дат начала и конца скидки. Даты пишутся строкой в формате шаблона целевого магазина
    /// (<c>ShopTemplate.DataFormat</c>).
    /// </summary>
    public class SyncDiscountDate(
        IProductStorage productStorage,
        IFileStorage fileStorage,
        ILogger logger,
        IShopStorage shopMapping,
        IDatabaseSearcher databaseSearcher,
        ILocalizationService localizationService
    ) : IExecuteOperation
    {
        private string? _shopFormat;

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
                _shopFormat = shopMapping.GetShopMapping(file.ShopName)?.DataFormat;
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
                OperationWrapper.Try(() => ProcessPage(page, file.FileName), Errors, file.FileName);
        }

        private void ProcessPage(IExcelSheet page, string fileName)
        {
            var worksheet = page.GetWorksheet();

            var articleCol = page.InitialHeadersTuple();
            var dataStart = 0;
            var dataEnd = 0;
            try
            {
                var startDate = page.InitialNeedColumn(ConstColumn.DiscountFrom);
                dataStart = startDate;
            }
            catch
            {
                logger.Log($"No column {ConstColumn.DiscountFrom} in {page.SheetName}");
            }
            try
            {
                var endDate = page.InitialNeedColumn(ConstColumn.DiscountTo);
                dataEnd = endDate;
            }
            catch
            {
                logger.Log($"No column {ConstColumn.DiscountTo} in {page.SheetName}");
            }

            // На дополнительном листе артикула может не быть: искать товары не по чему.
            if (articleCol == 0 || (dataStart == 0 && dataEnd == 0))
                return;

            // Без формата неизвестно, какую запись даты примет магазин, поэтому не угадываем.
            if (string.IsNullOrWhiteSpace(_shopFormat))
            {
                var msg = localizationService.GetErrorString("DateFormatNotSet");
                var error = string.Format(msg, fileName, _shopName);
                if (!Errors.Contains(error))
                    Errors.Add(error);
                return;
            }

            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var localArticle = worksheet.GetArticle(row, articleCol);
                if (localArticle == null)
                    continue;
                var article = databaseSearcher.SearchProduct(_shopName, localArticle);

                var product = productStorage.FindProduct(article);
                if (product != null)
                {
                    if (product.DiscountFrom.HasValue && dataStart != 0)
                        page.WriteDate(row, dataStart, product.DiscountFrom.Value, _shopFormat);

                    if (product.DiscountTo.HasValue && dataEnd != 0)
                        page.WriteDate(row, dataEnd, product.DiscountTo.Value, _shopFormat);
                }
            }
        }
    }
}
