using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;

namespace Core.Abstracts
{
    public abstract class BaseProductImporter(IShopStorage shopStorage, ILogger logger)
    {
        protected ShopTemplate? ShopTemplate;

        protected string? ShopName = string.Empty;

        public void FetchAllProducts(IExcelFile file)
        {
            ShopName = file.ShopName;
            if (!string.IsNullOrWhiteSpace(ShopName))
                ShopTemplate = shopStorage.GetShopMapping(ShopName);
            if (file.SheetList == null)
                return;
            foreach (var page in file.SheetList)
            {
                logger.Log($"{page.SheetName}");
                ProcessPage(page);
            }
            ShopTemplate = null;
        }

        protected abstract void ProcessPage(IExcelSheet page);
    }
}
