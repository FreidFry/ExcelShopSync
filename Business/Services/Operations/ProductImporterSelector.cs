using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;

namespace Business.Services.Operations
{
    public class ProductImporterSelector(
        IFileStorage fileStorage,
        IFetchPriceListProduct fromPrice,
        IFetchMarketProduct fromSources
    ) : IGetProductManager
    {
        public void FetchAllProducts()
        {
            foreach (var file in fileStorage.Source)
            {
                if (file.ShopName == string.Empty)
                {
                    fromPrice.FetchAllProducts(file);
                    continue;
                }
                fromSources.FetchAllProducts(file);
            }
        }
    }
}
