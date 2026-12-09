using Core.Entity;

namespace Core.Interfaces.Shop
{
    public interface IShopStorage
    {
        ShopTemplate? GetShopMapping(string shopName);

        List<string> GetShopNames();

        bool ShopExists(string shopName);

        void SaveShopTemplate(ShopTemplate shop);

        Task UpdateShopAsync(ShopTemplate updatedShop);

        void AddShop(string shopName);

        void AddShop(ShopTemplate shop);

        event Action<string>? ShopsChanged;

        void RemoveShop(string shopName);

        void RenameShop(string oldName, string newName);
    }
}
