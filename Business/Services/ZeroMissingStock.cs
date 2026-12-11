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

        /// <summary>
        /// Файлы, где с наличия снята заметная часть товаров: (файл, снято, всего). Часто это значит,
        /// что загружен не тот или неполный источник, поэтому перед сохранением спрашиваем.
        /// </summary>
        public List<(string FileName, int Removed, int Total)> MassRemovals { get; } = [];

        // В маленьком файле и пара товаров — большая доля: о ней незачем спрашивать.
        private const int MassRemovalMin = 10;
        private const int MassRemovalPercent = 30;

        private int _removed;
        private int _total;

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
                (_removed, _total) = (0, 0);
                OperationWrapper.Try(() => ProcessFile(sheets, shopName, file.FileName), Errors, file.FileName);
                if (_removed >= MassRemovalMin && _removed * 100 > _total * MassRemovalPercent)
                    MassRemovals.Add((file.FileName, _removed, _total));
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

                _total++;
                var article = databaseSearcher.SearchProduct(shopName, localArticle);
                if (productStorage.FindProduct(article) != null)
                    continue;

                var before = Values();
                if (availabilityColumn > 0 && CanZero(availabilityColumn))
                    page.WriteStatus(row, availabilityColumn, outOfStock!);
                if (quantityColumn > 0 && CanZero(quantityColumn))
                    page.WriteCell(row, quantityColumn, 0m);
                // Снятые в прошлый раз не считаем: иначе о них спрашивали бы при каждом запуске.
                if (Values() != before)
                    _removed++;

                (string?, string?) Values() =>
                    (
                        availabilityColumn > 0 ? worksheet.GetString(row, availabilityColumn) : null,
                        quantityColumn > 0 ? worksheet.GetString(row, quantityColumn) : null
                    );

                // Ячейка объединена со строкой товара, который в источнике есть: обнулять её нельзя.
                bool CanZero(int column)
                {
                    if (!IsSharedWithFound(worksheet, row, column, articleColumn, shopName))
                        return true;
                    page.BlockedCells.Add(new (row, column));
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
