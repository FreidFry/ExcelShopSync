using Business.Factories;
using Business.Persistence.Model;
using Business.Services;
using Business.Services.Logger;
using Business.Services.Operations;
using Business.Services.Storage;
using Core;
using Core.Interfaces;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Interfaces.ViewModels;
using LocalDataBaseModule;
using Ui.Windows;
using WPFAboutF4Labs;
using LocalDataBaseModule.Data;
using LocalDataBaseModule.Persistance;
using LocalDataBaseModule.Services;
using LocalDataBaseModule.Wrappers;
using Microsoft.Extensions.DependencyInjection;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Enums;
using Core.Interfaces.ViewModels;
using Ui.Factories;
using Ui.Interfaces;
using Localization;
using Ui.ModelView.View;
using Ui.Services;
using WPFAboutF4Labs;
using Business.Services.Common;

namespace Ui.AppConfigs
{
    public static class DependencyInjection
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
            services.AddScoped<IDialogService, DialogService>();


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

            services.AddTransient<IMessagesService<IMsBox<ButtonResult>>, Messages>();
            services.AddTransient<IMessagesCustomService<IMsBox<string>, MessageBoxCustomParams>, Messages>();
            #endregion

            services.AddSingleton<IWindowPresenter, WindowPresenter>();
            services.AddTransient<IMainWindowNavigation, MainWindowNavigation>();

            services.AddTransient<ISettingViewModel, SettingViewModel>();
            services.AddTransient<IEditLoadFilesModel, EditLoadFilesViewModel>();
            services.AddTransient<IShopManagerViewModel, ShopManagerViewModel>();
            services.AddTransient<IMainViewModel, MainViewModel>();

            #region UI
            services.AddTransient<ILocalizationManager, LocalizationManager>();
            services.AddTransient<CheckConnectionWindow>();
            services.AddTransient<F4LabsAboutWindow>();
            services.AddTransient<EditLoadFilesWindow>();
            services.AddTransient<SettingWindow>();
            services.AddTransient<MainWindow>();
            services.AddTransient<ShopManagerWindow>();
            services.AddTransient<DataBaseViewer>();
            #endregion

        }
    }
}
