using Business.Extensions;
using Core.Consts;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Properties;
using OfficeOpenXml;

namespace Business.Services
{
    /// <summary>
    /// «Обнулить отсутствующие»: товарам магазина, которых нет ни в одном источнике,
    /// ставит наличие «нет в наличии» (значение OutOfStock из карты наличия магазина)
    /// и количество 0. Иначе снятый поставщиком товар продолжает продаваться.
    /// Идёт после переноса наличия и количества, чтобы не зависеть от порядка флажков.
    /// </summary>
    public class ZeroMissingStock(
        IProductStorage productStorage,
        IFileStorage fileStorage,
        IShopStorage shopMappings,
        IDatabaseSearcher databaseSearcher,
        ILocalizationService localizationService
    ) : IExecuteOperation
    {
        private const string ReportResource = "RunReport";

        public List<string> Errors { get; } = [];

        public Task Execute()
        {
            // Без источников «отсутствующими» оказались бы все товары — обнулять весь магазин нельзя.
            if (fileStorage.Source.Count == 0)
            {
                Errors.Add(localizationService.GetString(ReportResource, "ZeroMissingNoSource"));
                return Task.CompletedTask;
            }

            // То же, если источник не удалось прочитать: его товары ошибочно считались бы отсутствующими.
            if (productStorage.EmptySources.Count > 0)
            {
                Errors.Add(
                    string.Format(
                        localizationService.GetString(ReportResource, "ZeroMissingEmptySource"),
                        string.Join(", ", productStorage.EmptySources)
                    )
                );
                return Task.CompletedTask;
            }

            foreach (var file in fileStorage.Target)
            {
                if (file.ShopName == null)
                {
                    Errors.Add(string.Format(localizationService.GetErrorString("ErrorNoShopName"), file.FileName));
                    continue;
                }
                if (file.SheetList == null)
                {
                    Errors.Add(string.Format(localizationService.GetErrorString("ErrorNoSheets"), file.FileName));
                    continue;
                }

                var shopName = file.ShopName;
                var sheets = file.SheetList;
                // Шаблон магазина может отсутствовать — это ошибка файла, а не всего запуска.
                OperationWrapper.Try(() => ProcessFile(sheets, shopName, file.FileName), Errors, file.FileName);
            }
            return Task.CompletedTask;
        }

        private void ProcessFile(IEnumerable<IExcelSheet> sheets, string shopName, string fileName)
        {
            var outOfStock = shopMappings
                .GetShopMapping(shopName)
                .AvailabilityMap.GetValueOrDefault(ConstAvailability.OutOfStock);
            var reportedNoValue = false;

            foreach (var page in sheets)
                OperationWrapper.Try(
                    () => ProcessPage(page, shopName, outOfStock, fileName, ref reportedNoValue),
                    Errors,
                    fileName
                );
        }

        private void ProcessPage(
            IExcelSheet page,
            string shopName,
            string? outOfStock,
            string fileName,
            ref bool reportedNoValue
        )
        {
            var articleColumn = page.InitialHeadersTuple();
            if (articleColumn == 0)
                return;

            var availabilityColumn = page.InitialNeedColumn(ConstColumn.Availability);
            var quantityColumn = page.InitialNeedColumn(ConstColumn.Quantity);

            // Колонка наличия есть, но в шаблоне магазина не задано, как пишется «нет в наличии»:
            // сообщаем один раз на файл и обнуляем только количество.
            if (availabilityColumn > 0 && string.IsNullOrEmpty(outOfStock))
            {
                if (!reportedNoValue)
                {
                    Errors.Add(
                        string.Format(localizationService.GetString(ReportResource, "ZeroMissingNoOutOfStock"), fileName, shopName)
                    );
                    reportedNoValue = true;
                }
                availabilityColumn = 0;
            }

            if (availabilityColumn == 0 && quantityColumn == 0)
                return;

            var worksheet = page.GetWorksheet();
            foreach (var row in worksheet.GetFullRowRangeWithoutFirstRow())
            {
                var localArticle = worksheet.GetArticle(row, articleColumn);
                // Строки без артикула не трогаем: это может быть что угодно, не только товар.
                if (string.IsNullOrWhiteSpace(localArticle))
                    continue;

                var article = databaseSearcher.SearchProduct(shopName, localArticle);
                if (productStorage.FindProduct(article) != null)
                    continue;

                if (availabilityColumn > 0 && CanZero(availabilityColumn))
                    page.WriteCell(row, availabilityColumn, outOfStock!);
                if (quantityColumn > 0 && CanZero(quantityColumn))
                    page.WriteCell(row, quantityColumn, 0m);

                // Ячейка объединена со строкой товара, который в источнике есть: обнулять её нельзя.
                bool CanZero(int column)
                {
                    if (!IsSharedWithFound(worksheet, row, column, articleColumn, shopName))
                        return true;
                    page.BlockedCells.Add((row, column));
                    return false;
                }
            }
        }

        private bool IsSharedWithFound(ExcelWorksheet worksheet, int row, int column, int articleColumn, string shopName)
        {
            var address = worksheet.MergedCells[row, column];
            if (address == null)
                return false;

            var range = new ExcelAddress(address);
            for (var other = range.Start.Row; other <= range.End.Row; other++)
            {
                var article = other == row ? null : worksheet.GetArticle(other, articleColumn);
                if (
                    !string.IsNullOrWhiteSpace(article)
                    && productStorage.FindProduct(databaseSearcher.SearchProduct(shopName, article)) != null
                )
                    return true;
            }
            return false;
        }
    }
}
