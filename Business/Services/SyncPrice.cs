using Business.Extensions;
using Core.Consts;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;
using Core.Operations;
using Core.Properties;
using static Business.Extensions.ExcelRangeExtensions;

namespace Business.Services
{
    public class SyncPrice(
        IProductStorage productStorage,
        IFileStorage fileStorage,
        IDatabaseSearcher databaseSearcher,
        ILocalizationService localizationService,
        ProductProcessingOptions options
    ): IExecuteOperation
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

            var headers = page.InitialHeadersTuple(ConstColumn.Price);

            if (headers.AnyIsNullOrEmpty())
                return;

            var round = options.IsSelected(OperationIds.RoundPrices);
            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var localArticle = worksheet.GetArticle(row, headers.articleColumn);
                if (localArticle == null)
                    continue;

                // Артикул целевого магазина → основной артикул по связям, под ним товар лежит в хранилище.
                var article = databaseSearcher.SearchProduct(_shopName, localArticle);

                var product = productStorage.FindProduct(article);

                if (product?.Price is not { } price)
                    continue;

                if (round && !worksheet.IsHiddenByMerge(row, headers.neededColumn))
                    page.ExactPrices[row] = price;
                page.WriteCell(row, headers.neededColumn, RoundDecimal(price, round ? 0 : 2));
            }
        }
    }
}
