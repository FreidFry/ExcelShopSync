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
        ILanguageIdentifier languageIdentifier
    ) : IExcelFileFactory
    {
        public IExcelFile Create(string path)
        {
            var file = new ExcelFile(path);

            file.SheetList = BuildPageList(file.ExcelPackage);

            file.ShopName = DetectShop(file.SheetList);
            if (!string.IsNullOrEmpty(file.ShopName) && shopStorage.GetShopMapping(file.ShopName) is { } shop)
                foreach (var page in file.SheetList)
                    excelPageFactory.MapHeaders(page, shop);

            file.Language = languageIdentifier.DetectLanguage(file.SheetList.AsBaseWorksheet());

            return file;
        }

        private List<IExcelSheet<ExcelWorksheet>> BuildPageList(ExcelPackage package)
        {
            ExcelWorkbook workbook = package.Workbook;
            if (workbook == null)
                return [];
            return [.. workbook.Worksheets.Select(excelPageFactory.BuildPage)];
        }

        private string? DetectShop(List<IExcelSheet<ExcelWorksheet>> pages)
        {
            List<string> shops = [];
            foreach (var page in pages)
            {
                shops.Add(page.GetShop(shopStorage));
                if (shops.Count > 6)
                    break;
            }

            if (shops.Count == 0)
                return null;

            // Неузнанные листы (инструкция, справочник) не мешают, а листы разных магазинов — мешают:
            // какой из них верный, неизвестно.
            var known = shops.Where(shop => shop.Length > 0).Distinct().ToList();
            return known.Count == 1 ? known[0] : string.Empty;
        }
    }
}
