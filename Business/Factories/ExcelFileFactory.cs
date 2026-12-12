using Business.Extensions;
using Business.Models;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using OfficeOpenXml;

namespace Business.Factories
{
    public class ExcelFileFactory(
        IExcelPageFactory<ExcelWorksheet> excelPageFactory,
        IShopStorage shopStorage,
        ILanguageIdentifier languageIdentifier,
        ILocalizationService localizationService,
        ILogger logger
    ) : IExcelFileFactory
    {
        public IExcelFile Create(string path)
        {
            // Вместо отсутствующего файла EPPlus молча создаёт пустую книгу, и пропажа выглядела бы как файл без товаров.
            if (!File.Exists(path))
                throw new FileNotFoundException(localizationService.GetErrorString("FileNotFound"), path);

            var name = LoggerTimingExtensions.DescribeFile(path);
            ExcelFile? file = null;
            var time = TimeSpan.Zero;

            try
            {
                // Листы EPPlus разбирает не при открытии книги, а при первом обращении к ним.
                using (logger.MeasureTime($"Open {name}", t => time += t))
                {
                    file = new ExcelFile(path);
                    file.SheetList = BuildPageList(file.ExcelPackage);
                }

                using (logger.MeasureTime($"Detect shop and language of {name}", t => time += t))
                {
                    DetectShop(file);
                    file.Language = languageIdentifier.DetectLanguage(file.SheetList.AsBaseWorksheet());
                }

                file.OpenTime = time;
                return file;
            }
            catch
            {
                file?.Dispose();
                throw;
            }
        }

        private List<IExcelSheet<ExcelWorksheet>> BuildPageList(ExcelPackage package)
        {
            ExcelWorkbook workbook = package.Workbook;
            if (workbook == null)
                return [];

            List<IExcelSheet<ExcelWorksheet>> pages = [];
            // Лист-диаграмма — не таблица: ячеек у него нет, обращение к ним роняет открытие всей книги.
            foreach (var worksheet in workbook.Worksheets.Where(w => w is not ExcelChartsheet))
            {
                // Книга открывается до первой строки данных — без проверки «Остановить» здесь не действует.
                RunContext.ThrowIfCancellationRequested();
                pages.Add(excelPageFactory.BuildPage(worksheet));
            }
            return pages;
        }

        public void AssignShop(IExcelFile file, string shopName)
        {
            file.ShopName = shopName;
            file.ShopCandidates = [];
            if (shopStorage.GetShopMapping(shopName) is { } shop)
                foreach (var page in file.SheetList)
                    excelPageFactory.MapHeaders(page, shop);
        }

        // Листов с данными в книге немного; дальше седьмого обычно идут справочники.
        private const int SheetsToCheck = 7;

        private void DetectShop(ExcelFile file)
        {
            // Неузнанные листы (инструкция, справочник) не мешают, а подходящие магазины разных листов
            // складываются: какой из них верный, неизвестно.
            var candidates = file
                .SheetList.Take(SheetsToCheck)
                .SelectMany(page => page.GetMatchingShops(shopStorage))
                .GroupBy(match => match.Shop, match => match.Score)
                .OrderByDescending(scores => scores.Sum())
                .Select(scores => scores.Key)
                .ToList();

            if (candidates.Count == 1)
            {
                AssignShop(file, candidates[0]);
                return;
            }

            file.ShopName = file.SheetList.Count == 0 ? null : string.Empty;
            file.ShopCandidates = candidates;
        }
    }
}
