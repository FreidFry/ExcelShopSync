using Business.Factories;
using Business.Services;
using Business.Services.Common;
using Business.Services.Excel;
using Business.Services.Logger;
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
using LocalDataBaseModule.Data;
using LocalDataBaseModule.Persistance;
using LocalDataBaseModule.Services;
using LocalDataBaseModule.Wrappers;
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
            services.AddSingleton<ISqliteDbContext, SqliteDbContext>();
            // Один экземпляр настроек: его загружает и обновляет ConfigManager.
            services.AddSingleton<IAppSettings>(sp =>
                sp.GetRequiredService<IConfigurationManager>().Current
            );

            #endregion

            services.AddSingleton<IColumnMappingStorage, ColumnMappingStorage>();
            services.AddSingleton<Core.Properties.ProductProcessingOptions>();
            services.AddSingleton<ILocalizationService, LocalizationService>();
            services.AddSingleton<IWindowProvider, WindowProvider>();
            services.AddSingleton<IAppPathsProvider, AppPathsProvider>();
            services.AddSingleton<IShopProvider, ShopProvider>();

            services.AddSingleton<IDataBaseInitializer, DbCreateManager>();

            services.AddSingleton<ILogger, Logger>();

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

            services.AddScoped<IProductLinkStore, ProductLinkStore>();
            services.AddScoped<IFileDetailsReader, FileDetailsReader>();
            services.AddScoped<IDataReaderWrapper, SqliteDataReaderWrapper>();
            services.AddScoped<IDatabaseSearcher, DatabaseSearcher>();

            #endregion

            #region Executes

            services.AddScoped<IExecuteOperation, SyncPrice>();
            services.AddScoped<IExecuteOperation, SyncQuantity>();
            services.AddScoped<IExecuteOperation, SyncAvailability>();
            services.AddScoped<IExecuteOperation, SyncDiscount>();
            services.AddScoped<IExecuteOperation, SyncDiscountDate>();
            services.AddScoped<IExecuteOperation, IncreasePricePercent>();
            services.AddScoped<IExecuteOperation, SavePackages>();
            services.AddScoped<IExecuteOperation, FindMissingProducts>();
            services.AddScoped<IExecuteOperation, ZeroMissingStock>();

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

            services.AddSingleton<IWindowPresenter, WindowPresenter>();
            services.AddTransient<IUnknownShopPrompt, UnknownShopPrompt>();
            services.AddTransient<IFileDetailsService, FileDetailsService>();

            #endregion
        }
    }
}
