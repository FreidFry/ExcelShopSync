using Business.Factories;
using Business.Pipeline;
using Business.Services;
using Business.Services.Excel;
using Business.Services.PriceLists;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Operations;
using Microsoft.Extensions.DependencyInjection;
using OfficeOpenXml;

namespace Business.Extensions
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
            services.AddScoped<IFileDetailsReader, FileDetailsReader>();
        }

        /// <summary>Разметка прайс-листов.</summary>
        public static void AddPriceLists(this IServiceCollection services)
        {
            services.AddSingleton<PriceListLayouts>();
            services.AddTransient<KnownArticles>();
        }

        /// <summary>
        /// Регистрирует операцию вместе с её описанием. Этого достаточно, чтобы она появилась
        /// в списке задач и запускалась: ни окно, ни фабрику запуска править не нужно.
        /// </summary>
        public static void AddOperation<T>(this IServiceCollection services, OperationInfo info)
            where T : class, ISyncOperation
        {
            services.AddSingleton(info);
            services.AddKeyedScoped<ISyncOperation, T>(info.Id);
        }

        /// <summary>
        /// Встроенные операции. Порядок строк — порядок в окне; порядок выполнения задают зависимости
        /// в описаниях (<see cref="OperationGraph"/>), а порядок строк — только там, где зависимостей нет.
        /// </summary>
        public static void AddOperations(this IServiceCollection services)
        {
            services.AddSingleton<OperationCatalog>();

            services.AddOperation<SyncPrice>(SyncPrice.Info);
            services.AddOperation<IncreasePricePercent>(IncreasePricePercent.Info);
            services.AddOperation<RoundPrices>(RoundPrices.Info);
            services.AddOperation<SyncAvailability>(SyncAvailability.Info);
            services.AddOperation<SyncQuantity>(SyncQuantity.Info);
            services.AddOperation<SyncDiscount>(SyncDiscount.Info);
            services.AddOperation<SyncDiscountDate>(SyncDiscountDate.Info);
            services.AddOperation<FindMissingProducts>(FindMissingProducts.Info);
            services.AddOperation<ZeroMissingStock>(ZeroMissingStock.Info);

            services.AddScoped<ITaskPipeline, TaskPipeline>();
            services.AddScoped<RunQuestions>();
            services.AddScoped<RunTimings>();
            // Сохранение — не задача: фабрика всегда выполняет его последним.
            services.AddScoped<SavePackages>();
        }
    }
}
