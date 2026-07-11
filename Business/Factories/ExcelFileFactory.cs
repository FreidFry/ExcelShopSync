using Business.Extensions;
using Business.Models;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using OfficeOpenXml;

namespace Business.Factories
{
    public class ExcelFileFactory(
        IExcelPageFactory<ExcelWorksheet> excelPageFactory,
        IShopStorage shopStorage
    ) : IExcelFileFactory
    {
        public IExcelFile Create(string path)
        {
            var file = new ExcelFile(path);

            file.SheetList = GetPages(file.ExcelPackage);

            file.ShopName = IdentifyShop(file.SheetList);
            file.Language = LanguageDetect(file.SheetList);

            return file;
        }

        private List<IExcelSheet<ExcelWorksheet>> GetPages(ExcelPackage package)
        {
            ExcelWorkbook workbook = package.Workbook;
            if (workbook == null)
                return [];
            List<IExcelSheet<ExcelWorksheet>> pages = [];
            pages.AddRange(workbook.Worksheets.Select(excelPageFactory.BuildPage));
            return pages;
        }

        private string? IdentifyShop(List<IExcelSheet<ExcelWorksheet>> pages)
        {
            List<string> shops = [];
            foreach (var page in pages)
            {
                shops.Add(page.GetShop(shopStorage));
                if (shops.Count > 6)
                    break;
            }

            var thisShop = shops
                .GroupBy(x => x)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault()
                ?.Key;

            return thisShop;
        }

        private static string? LanguageDetect(List<IExcelSheet<ExcelWorksheet>> pages)
        {
            List<string> languages = [];
            foreach (var page in pages)
            {
                languages.Add(page.GetLanguage());
                if (languages.Count > 15)
                    break;
            }

            var thisLanguage = languages
                .GroupBy(x => x)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault()
                ?.Key;

            return thisLanguage;
        }
    }
}
