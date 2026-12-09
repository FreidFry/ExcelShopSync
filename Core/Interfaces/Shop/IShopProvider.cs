using Core.Entity;

namespace Core.Interfaces.Shop
{
    public interface IShopProvider
    {
        ShopTemplate? Load(string shopPath);
    }
}