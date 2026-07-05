using Business.Factories;
using Business.Persistence.Model;
using Business.Services;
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
using LocalDataBaseModule;
using Ui.AppConfigs;
using LocalDataBaseModule;
using Ui.Factories;
using Ui.Interfaces;
using Ui.Services;
using LocalDataBaseModule.Data;
using LocalDataBaseModule.Persistance;
using LocalDataBaseModule.Services;
using LocalDataBaseModule.Wrappers;
using Microsoft.Extensions.DependencyInjection;
using Business.Services.Common;
using Localization;

namespace Tests
{
    internal static class TestServicesDI
    {
        public static void AddDependencyInjection(this IServiceCollection services)
        {
            #region Singleton

            #region Sotorages

            services.AddSingleton<IFileStorage, FileStorage>();
            services.AddSingleton<IFileManager, FileManager>();
            services.AddSingleton<IProductStorage, ProductStorage>();
            services.AddSingleton<IShopStorage, ShopStorage>();
            services.AddSingleton<ISqliteDbContext, SqliteDbContext>();
            services.AddSingleton<IAppSettings, AppSettings>();

            #endregion

            services.AddSingleton<IColumnMappingStorage, ColumnMappingStorage>();
            services.AddSingleton<ILocalizationService, LocalizationService>();
            services.AddSingleton<IWindowProvider, WindowProvider>();

            services.AddSingleton<IDataBaseInitializer, DbCreateManager>();

            services.AddSingleton<ILogger, Logger>();

            #endregion

            services.AddScoped<IFileProvider, FileProvider>();

            #region Models

            services.AddScoped<IExcelFile, ExcelFile>();
            services.AddScoped<IExcelSheet, ExcelPage>();
            services.AddScoped<IShopTemplate, ShopTemplate>();

            #endregion

            services.AddTransient<IConfigurationManager, ConfigManager>();

            services.AddScoped<ILanguageIdentifier, LanguageIdentifier>();
            services.AddScoped<IGetProductManager, ProductImporterSelector>();
            services.AddScoped<IFetchPriceListProduct, FetchProductPriceList>();
            services.AddScoped<IFetchMarketProduct, MarketProductImporter>();

            #region DataBase

            services.AddScoped<IDatabaseUpdateManager, SqliteUpdateManager>();
            services.AddScoped<IDataReaderWrapper, SqliteDataReaderWrapper>();
            services.AddScoped<IDatabaseSearcher, DatabaseSearcher>();

            #endregion

            #region Executes

            services.AddScoped<IExecuteOperation, SyncPrice>();
            services.AddScoped<SyncPrice>();
            services.AddScoped<IExecuteOperation, SyncQuantity>();
            services.AddScoped<SyncQuantity>();
            services.AddScoped<IExecuteOperation, SyncAvailability>();
            services.AddScoped<SyncAvailability>();
            services.AddScoped<IExecuteOperation, SyncDiscount>();
            services.AddScoped<SyncDiscount>();
            services.AddScoped<IExecuteOperation, SyncDiscountDate>();
            services.AddScoped<SyncDiscountDate>();
            services.AddScoped<IExecuteOperation, IncreasePricePercent>();
            services.AddScoped<IncreasePricePercent>();
            services.AddScoped<IExecuteOperation, SavePackages>();
            services.AddScoped<SavePackages>();
            services.AddScoped<IExecuteOperation, FindMissingProducts>();
            services.AddScoped<FindMissingProducts>();

            #endregion

            #region Factory
            services.AddTransient<IExcelFileFactory, ExcelFileFactory>();
            services.AddTransient<IExcelPageFactory, ExcelPageFactory>();
            services.AddTransient<IOperationTaskFactory, OperationTaskFactory>();
            services.AddTransient<IUpdateManagerFactory, UpdateManagerFactory>();

            services.AddScoped<IShopTemplateFactory, ShopTemplateFactory>();

            services.AddScoped<IDialogService, DialogTest>();

            services.AddSingleton<IWindowPresenter, WindowPresenter>();
            services.AddTransient<DataBaseViewer>();

            #endregion
        }
    }
}
