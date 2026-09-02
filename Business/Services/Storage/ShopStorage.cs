using Core.Entity;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Services;
using Newtonsoft.Json;

namespace Business.Services.Storage
{
    public class ShopStorage(
            IColumnMappingStorage columnMappingStorage,
            ILocalizationService localizationService,
            IDialogService dialogService,
            IAppPathsProvider appPathsProvider,
            IShopProvider shopProvider) : IShopStorage
    {
        private List<ShopTemplate> Shops { get; } = [];

        public void AddShop(string shopName)
        {
            var path = Path.Combine(appPathsProvider.AppStorageRootPath, $"{shopName}.json");
            if (!File.Exists(path))
                return;
            var shop = shopProvider.Load(path);
            if (shop == null)
                return;
            AddShop(shop);
            columnMappingStorage.AddColumn(shop);
        }

        public void RenameShop(string curretName, string newName)
        {
            var path = GetShopName(curretName);
            if (!File.Exists(path))
            {
                var title = localizationService.GetErrorString("NoShopFile");
                var msg = localizationService.GetErrorString("NoShopFileText");
                _ = dialogService.ShowDefaultDialogAsync(title, msg, MyIcon.Error);
                return;
            }

            var renamedPath = GetShopName(newName);
            if (IsFileExist(renamedPath))
                return;
            File.Move(path, renamedPath);
            var shop = shopProvider.Load(renamedPath);
            if (shop == null)
                return;
            shop.Name = newName;
            SaveShopTemplate(shop);
            ReplaceShopWithName(curretName, shop);
        }

        private bool IsFileExist(string path)
        {
            if (!path.EndsWith(".json"))
                path = GetShopName(path);
            if (File.Exists(path))
            {
                var title = localizationService.GetErrorString("ShopExist");
                var msg = localizationService.GetErrorString("ShopExistText");
                _ = dialogService.ShowDefaultDialogAsync(title, msg, MyIcon.Error);
                return true;
            }
            return false;
        }

        private string GetShopName(string name) => Path.Combine(appPathsProvider.AppStorageRootPath, $"{name}.json");

        private bool ReplaceShopWithName(string previousShop, ShopTemplate newShop)
        {
            var index = Shops.FindIndex(s => s.Name == previousShop);
            if (index == -1)
                return false;
            Shops[index] = newShop.Clone();
            return true;
        }

        public ShopTemplate? GetShopMapping(string shopName) =>
            Shops.FirstOrDefault(s => s.Name == shopName)?.Clone();

        public async Task UpdateShopAsync(ShopTemplate updatedShop)
        {
            if (ReplaceShopWithName(updatedShop.Name, updatedShop))
                return;
            var title = localizationService.GetErrorString("ShopNotFound");
            var msg = localizationService.GetErrorString("ShopNotFoundText");
            var formatedText = string.Format(msg, updatedShop.Name);

            if (await dialogService.QuestionDialogAsync(title, formatedText))
                Shops.Add(updatedShop);
        }

        public void SaveShopTemplate(ShopTemplate? shop)
        {
            if (shop == null)
                return;

            var fullShopPath = GetShopName(shop.Name);
            using var stream = new FileStream(fullShopPath, FileMode.Create);
            using var writer = new StreamWriter(stream);
            using var jsonWriter = new JsonTextWriter(writer);

            var serilazer = new JsonSerializer();

            serilazer.Serialize(jsonWriter, shop);
        }

        public List<string> GetShopNames() => Shops.Select(x => x.Name).ToList();

        public event Action<string>? ShopsChanged;

        public void AddShop(ShopTemplate shop)
        {
            Shops.Add(shop);
            ShopsChanged?.Invoke(shop.Name);
        }

        public void RemoveShop(string shopName)
        {
            var shop = Shops.First(s => s.Name == shopName);
            Shops.Remove(shop);
            var path = GetShopName(shopName);
            File.Delete(path);
            ShopsChanged?.Invoke(shopName);
        }
    }
}
