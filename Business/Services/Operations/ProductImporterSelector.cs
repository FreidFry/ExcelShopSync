using Business.Extensions;
using Core.Exceptions;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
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
        IProductStorage productStorage,
        IDatabaseSearcher databaseSearcher,
        ILocalizationService localizationService,
        ILogger logger
    ) : IGetProductManager
    {
        public void FetchAllProducts(IReadOnlySet<string> columns)
        {
            if (fileStorage.Source.Count > 0)
                databaseSearcher.EnsureAvailable(localizationService);

            // До чтения: по сдвинутой разметке товары потерялись бы, и «Снять с наличия» обнулила бы их.
            var shifted = fileStorage.Source.Where(f => f.PriceList is { NeedsCheck: true }).Select(f => f.FileName).ToList();
            if (shifted.Count > 0)
                throw new AppException(
                    string.Format(localizationService.GetErrorString("PriceListNeedsCheck"), string.Join(", ", shifted))
                );

            foreach (var file in fileStorage.Source)
            {
                var before = productStorage.AddedCount;

                try
                {
                    using var time = logger.MeasureTime($"Read products from \"{file.FileName}\"", t => file.ReadTime = t);
                    if (file.ShopName == string.Empty)
                        fromPrice.FetchAllProducts(file, columns);
                    else
                        fromSources.FetchAllProducts(file, columns);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    var text = string.Format(localizationService.GetErrorString("FileReadFailed"), file.FileName, ex.Message);
                    throw new AppException(text, ex);
                }

                // Обычно это значит, что не узнаны заголовки: такому файлу нельзя верить, что товаров «нет».
                if (productStorage.AddedCount == before)
                    productStorage.EmptySources.Add(file.FileName);
            }
        }
    }
}
