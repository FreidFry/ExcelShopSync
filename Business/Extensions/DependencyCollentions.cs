using Business.Factories;
using Business.Pipeline;
using Business.Services;
using Business.Services.Excel;
using Business.Services.PriceLists;
using Core.Consts;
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

        /// <summary>Встроенные операции. Порядок регистрации — порядок строк в окне.</summary>
        public static void AddOperations(this IServiceCollection services)
        {
            const string prices = "MainWindow.GroupPrices";
            const string stock = "MainWindow.GroupStock";
            const string discounts = "MainWindow.GroupDiscounts";
            const string check = "MainWindow.GroupCheck";

            var round = new OperationOption(
                OperationIds.RoundPrices,
                "MainWindow.RoundUp",
                "MainWindow.RoundUpHint",
                "MainWindow.SummaryRounded"
            );

            services.AddSingleton<OperationCatalog>();

            services.AddOperation<SyncPrice>(
                new(OperationIds.SyncPrices, RunPhase.Transfer, "MainWindow.SyncPrice")
                {
                    DescriptionKey = "MainWindow.SyncPriceHint",
                    SourceColumns = [ConstColumn.Price],
                    Columns = [ConstColumn.Price],
                    GroupKey = prices,
                    Options = [round],
                }
            );
            services.AddOperation<IncreasePricePercent>(
                new(OperationIds.IncreasePrices, RunPhase.Adjust, "MainWindow.IncreasePricePercent")
                {
                    DescriptionKey = "MainWindow.IncreasePriceRowHint",
                    NeedsSource = false,
                    Columns = [ConstColumn.Price],
                    GroupKey = prices,
                    Options = [round],
                }
            );
            services.AddOperation<SyncAvailability>(
                new(OperationIds.SyncAvailability, RunPhase.Transfer, "MainWindow.SyncAvailability")
                {
                    DescriptionKey = "MainWindow.SyncAvailabilityHint",
                    SourceColumns = [ConstColumn.Availability],
                    Columns = [ConstColumn.Availability],
                    GroupKey = stock,
                }
            );
            services.AddOperation<SyncQuantity>(
                new(OperationIds.SyncQuantities, RunPhase.Transfer, "MainWindow.SyncQuantity")
                {
                    DescriptionKey = "MainWindow.SyncQuantityHint",
                    SourceColumns = [ConstColumn.Quantity],
                    Columns = [ConstColumn.Quantity],
                    GroupKey = stock,
                }
            );
            services.AddOperation<SyncDiscount>(
                new(OperationIds.SyncDiscounts, RunPhase.Transfer, "MainWindow.SyncDiscount")
                {
                    DescriptionKey = "MainWindow.SyncDiscountHint",
                    SourceColumns = [ConstColumn.Discount],
                    Columns = [ConstColumn.Discount],
                    GroupKey = discounts,
                }
            );
            services.AddOperation<SyncDiscountDate>(
                new(OperationIds.SyncDiscountDate, RunPhase.Transfer, "MainWindow.DiscountDate")
                {
                    DescriptionKey = "MainWindow.DiscountDateHint",
                    SourceColumns = [ConstColumn.DiscountFrom, ConstColumn.DiscountTo],
                    Columns = [ConstColumn.DiscountFrom, ConstColumn.DiscountTo],
                    GroupKey = discounts,
                }
            );
            services.AddOperation<FindMissingProducts>(
                new(OperationIds.FindMissingProducts, RunPhase.Check, "MainWindow.FindMissing")
                {
                    DescriptionKey = "MainWindow.FindMissingHint",
                    Columns = [],
                    GroupKey = check,
                }
            );
            services.AddOperation<ZeroMissingStock>(
                new(OperationIds.ZeroMissingStock, RunPhase.Adjust, "MainWindow.ZeroMissingStock")
                {
                    DescriptionKey = "MainWindow.ZeroMissingStockHint",
                    Columns = [ConstColumn.Availability, ConstColumn.Quantity],
                    ParentId = OperationIds.FindMissingProducts,
                    SubTitleKey = "MainWindow.ZeroMissingStockOption",
                    SummaryKey = "MainWindow.SummaryOutOfStock",
                }
            );

            services.AddScoped<ITaskPipeline, TaskPipeline>();
            // Сохранение — не задача: фабрика всегда выполняет его последним.
            services.AddScoped<SavePackages>();
        }
    }
}
