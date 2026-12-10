using Core.Interfaces.DataBase;
using LocalDataBaseModule.Data;
using LocalDataBaseModule.Persistance;
using LocalDataBaseModule.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LocalDataBaseModule
{
    public static class ProductLinksModule
    {
        /// <summary>Регистрирует базу связей. Одна регистрация для приложения и тестов.</summary>
        public static void AddProductLinks(this IServiceCollection services)
        {
            services.AddSingleton<LinksDatabase>();
            services.AddSingleton<IProductLinkImporter, LegacyLinksImporter>();
            services.AddSingleton<IDataBaseInitializer, DbCreateManager>();
            services.AddScoped<IProductLinkStore, ProductLinkStore>();
            services.AddScoped<IDatabaseSearcher, DatabaseSearcher>();
        }
    }
}
