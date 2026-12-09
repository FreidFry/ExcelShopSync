using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.Storage;
using Core.Interfaces.Shop;
using Microsoft.Extensions.Hosting;

namespace Business.Services.Storage
{
    public class ShopStorageHostedService(
        ILocalizationService localizationService,
        IDialogService dialogService,
        IColumnMappingStorage columnMappingStorage,
        IAppPathsProvider appPathsProvider,
        IShopProvider shopProvider) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            var result = new List<ShopTemplate>();

            Directory.CreateDirectory(appPathsProvider.ShopDirectoryPath);

            var shopJsons = Directory.GetFiles(appPathsProvider.ShopDirectoryPath, "*.json").ToList();

            foreach (var shopJson in shopJsons)
            {
                var shop = shopProvider.Load(shopJson);
                if (shop == null)
                    continue;
                result.Add(shop);
                columnMappingStorage.AddColumn(shop);
            }

            if (result.Count < 1)
            {
                var title = localizationService.GetErrorString("NoFetchShops");
                var msg = localizationService.GetErrorString("NoFetchShopsText");
                _ = dialogService.ShowDefaultDialogAsync(title, msg);
            }

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
