using Core.Entity;

namespace Core.Services
{
    public interface IShopProvider
    {
        ShopTemplate? Load(string shopPath);
    }
}