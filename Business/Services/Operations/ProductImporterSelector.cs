using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;

namespace Business.Services.Operations
{
    /// <summary>
    /// Выбирает загрузчик для каждого источника: файл без распознанного магазина считается прайс-листом,
    /// файл известного магазина читается по его шаблону.
    /// </summary>
    public class ProductImporterSelector(
        IFileStorage fileStorage,
        IFetchPriceListProduct fromPrice,
        IFetchMarketProduct fromSources,
        IProductStorage productStorage
    ) : IGetProductManager
    {
        public void FetchAllProducts()
        {
            foreach (var file in fileStorage.Source)
            {
                var before = productStorage.AddedCount;

                if (file.ShopName == string.Empty)
                    fromPrice.FetchAllProducts(file);
                else
                    fromSources.FetchAllProducts(file);

                // Обычно это значит, что не узнаны заголовки: такому файлу нельзя верить, что товаров «нет».
                if (productStorage.AddedCount == before)
                    productStorage.EmptySources.Add(file.FileName);
            }
        }
    }
}
