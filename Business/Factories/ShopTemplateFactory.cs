using Core.Entity;
using Core.Interfaces.Shop;
using Microsoft.Extensions.DependencyInjection;

namespace Business.Factories
{
    public class ShopTemplateFactory(IServiceProvider serviceProvider) : IShopTemplateFactory
    {
        public ShopTemplate Create()
        {
            var shopTemplate = serviceProvider.GetRequiredService<ShopTemplate>();
            return shopTemplate;
        }
    }
}
