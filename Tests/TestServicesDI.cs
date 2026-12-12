using Business.Extensions;
using Business.Factories;
using Business.Objects;
using Business.Services;
using Business.Services.Common;
using Business.Services.Excel;
using Business.Services.Operations;
using Business.Services.Storage;
using Core;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Services;
using LocalDataBaseModule;
using Localization;
using Microsoft.Extensions.DependencyInjection;
using OfficeOpenXml;
using Ui.AppConfigs;
using Ui.Factories;
using Ui.Interfaces;
using Ui.Services;

namespace Tests
{
    internal static class TestServicesDI
    {
        public static void AddDependencyInjection(this IServiceCollection services)
        {
            #region Singleton

            #region Storages

            services.AddSingleton<IFileStorage, FileStorage>();
            services.AddSingleton<IFileManager, FileManager>();
            services.AddSingleton<IProductStorage, ProductStorage>();
            services.AddSingleton<IShopStorage, ShopStorage>();
            // Один экземпляр настроек: его загружает и обновляет ConfigManager.
            services.AddSingleton<IAppSettings>(sp =>
                sp.GetRequiredService<IConfigurationManager>().Current
            );

            #endregion

            services.AddSingleton<Core.Properties.ProductProcessingOptions>();
            services.AddSingleton<ILocalizationService, LocalizationService>();
            services.AddSingleton<IWindowProvider, WindowProvider>();
            services.AddSingleton<IAppPathsProvider, AppPathsProvider>();
            services.AddSingleton<IShopProvider, ShopProvider>();

            services.AddSingleton<ILogger, Logger>();
            services.AddSingleton<LegacyDataImporter>();

            #endregion

            services.AddScoped<IFileProvider, FileProvider>();

            #region Models

            services.AddScoped<IExcelFile, Core.Entity.ExcelFile>();
            services.AddScoped<IExcelSheet, Core.Entity.ExcelSheet>();

            #endregion

            services.AddSingleton<IConfigurationManager, ConfigManager>();

            services.AddScoped<ILanguageIdentifier, LanguageIdentifier>();
            services.AddScoped<IGetProductManager, ProductImporterSelector>();
            services.AddScoped<IFetchPriceListProduct, FetchProductPriceList>();
            services.AddScoped<IFetchMarketProduct, MarketProductImporter>();

            #region DataBase

            services.AddProductLinks();
            services.AddScoped<IFileDetailsReader, FileDetailsReader>();

            #endregion

            #region Executes

            services.AddOperations();
            services.AddPriceLists();

            // Отчёт о запуске (сбор изменений и запись .xlsx).
            services.AddScoped<Business.Services.Reports.RunReportBuilder>();
            services.AddScoped<Business.Services.Reports.RunReportWriter>();

            #endregion

            #region Factory
            services.AddTransient<IExcelFileFactory, ExcelFileFactory>();
            services.AddTransient<IExcelPageFactory<ExcelWorksheet>, ExcelPageFactory>();
            services.AddTransient<IOperationTaskFactory, OperationTaskFactory>();
            services.AddTransient<IUpdateManagerFactory, UpdateManagerFactory>();

            services.AddScoped<IShopTemplateFactory, ShopTemplateFactory>();

            services.AddScoped<IDialogService, DialogTest>();
            services.AddSingleton<IQuestionDialog>(new TestQuestionDialog());

            services.AddSingleton<IWindowPresenter, WindowPresenter>();
            services.AddTransient<IUnknownShopPrompt, UnknownShopPrompt>();
            // Один на всё время работы: помнит, с какими прайс-листами пользователь уже согласился.
            services.AddSingleton<IPriceListPrompt, PriceListPrompt>();
            services.AddTransient<IFileDetailsService, FileDetailsService>();

            #endregion
        }
    }
}
