using Core.Entity;
using Core.Interfaces.Shop;
using Newtonsoft.Json;

namespace Core.Services
{
    public class ShopProvider : IShopProvider
    {
        public ShopTemplate? Load(string shopPath)
        {
            using var reader = File.OpenText(shopPath);
            using var jsonReader = new JsonTextReader(reader);

            var serilizer = new JsonSerializer();

            var shop = serilizer.Deserialize<ShopTemplate>(jsonReader);
            if (shop == null) return null;

            // В старых файлах имени внутри нет — берём его из имени файла.
            if (string.IsNullOrEmpty(shop.Name))
            {
                shop.Name = Path.GetFileNameWithoutExtension(shopPath);
            }
            return shop;
        }

    }
}
