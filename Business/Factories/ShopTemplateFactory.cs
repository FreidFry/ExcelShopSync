using Core.Interfaces.Shop;
using Microsoft.Extensions.DependencyInjection;

namespace Business.Factories
{
    public class ShopTemplateFactory(IServiceProvider serviceProvider) : IShopTemplateFactory
    {
        public IShopTemplate Create()
        {
            var shopTemplate = serviceProvider.GetRequiredService<IShopTemplate>();
            return shopTemplate;
        }
    }
}
