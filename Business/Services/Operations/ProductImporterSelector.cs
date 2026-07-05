using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;

namespace Business.Services.Operations
{
    /// <summary>
    /// Selects the appropriate product importer depending on the source file type.
    /// </summary>
    public class ProductImporterSelector(
        IFileStorage fileStorage,
        IFetchPriceListProduct fromPrice,
        IFetchMarketProduct fromSources)
        : IGetProductManager
    {
        /// <inheritdoc />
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
