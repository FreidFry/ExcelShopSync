using Core.Entity;
using Core.Interfaces.Shop;

namespace Business.Factories
{
    public class ShopTemplateFactory : IShopTemplateFactory
    {
        public ShopTemplate Create() => new();
    }
}
