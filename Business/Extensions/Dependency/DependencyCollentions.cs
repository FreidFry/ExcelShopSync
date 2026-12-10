using Business.Factories;
using Business.Services.Excel;
using Business.Services.Interfaces;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Microsoft.Extensions.DependencyInjection;
using OfficeOpenXml;

namespace Business.Extensions.Dependency
{
    public static class DependencyCollentions
    {
        public static void AddFactoriesDependency(this IServiceCollection services)
        {
            services.AddTransient<IExcelFileFactory, ExcelFileFactory>();
            services.AddTransient<IExcelPageFactory<ExcelWorksheet>, ExcelPageFactory>();
            // Transient: каждый запуск создаёт свой DI-scope внутри фабрики.
            services.AddTransient<IOperationTaskFactory, OperationTaskFactory>();
            services.AddScoped<IShopTemplateFactory, ShopTemplateFactory>();
            services.AddScoped<IExcelPageService, ExcelPageService>();
            services.AddScoped<IExcelService, ExcelService>();
        }
    }
}
