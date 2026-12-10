using Business.Services;
using Business.Services.Common;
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
using Core.Services;
using LocalDataBaseModule.Data;
using LocalDataBaseModule.Persistance;
using LocalDataBaseModule.Services;
using LocalDataBaseModule.Wrappers;
using Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Enums;
using Ui.Factories;
using Ui.Interfaces;
using Ui.ModelView.View;
using Ui.Services;
using Ui.Windows;
using WPFAboutF4Labs;

namespace Ui.AppConfigs
{
    public static class DependencyInjection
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
            services.AddSingleton<SessionStateStore>();
            services.AddSingleton<ILocalizationService, LocalizationService>();
            services.AddSingleton<IWindowProvider, WindowProvider>();
            services.AddSingleton<IAppPathsProvider, AppPathsProvider>();
            services.AddSingleton<IShopProvider, ShopProvider>();

            services.AddSingleton<IDataBaseInitializer, DbCreateManager>();

            services.AddSingleton<ILogger, Logger>();

            services.AddHostedService<ShopStorageHostedService>();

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
            services.AddScoped<IDialogService, DialogService>();
            services.AddScoped<IGuideService, GuideService>();

            #region DataBase

            services.AddScoped<IProductLinkStore, ProductLinkStore>();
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
            services.AddSingleton<IRunPreviewService, RunPreviewService>();

            #endregion

            #region Factory
            services.AddTransient<IUpdateManagerFactory, UpdateManagerFactory>();

            services.AddTransient<IMessagesService<IMsBox<ButtonResult>>, Messages>();
            services.AddTransient<IMessagesCustomService<IMsBox<string>, MessageBoxCustomParams>, Messages>();
            #endregion

            services.AddSingleton<IWindowPresenter, WindowPresenter>();
            services.AddTransient<IMainWindowNavigation, MainWindowNavigation>();
            services.AddTransient<IUnknownShopPrompt, UnknownShopPrompt>();
            services.AddTransient<IFileDetailsService, FileDetailsService>();

            services.AddTransient<ISettingViewModel, SettingViewModel>();
            services.AddTransient<IEditLoadFilesModel, EditLoadFilesViewModel>();
            services.AddTransient<IShopManagerViewModel, ShopManagerViewModel>();
            services.AddTransient<IMainViewModel, MainViewModel>();
            services.AddTransient<ProductLinksViewModel>();

            #region UI
            services.AddTransient<ILocalizationManager, LocalizationManager>();
            services.AddTransient<CheckConnectionWindow>();
            services.AddTransient<F4LabsAboutWindow>();
            services.AddTransient<EditLoadFilesWindow>();
            services.AddTransient<SettingWindow>();
            services.AddTransient<MainWindow>();
            services.AddTransient<ShopManagerWindow>();
            services.AddTransient<ProductLinksWindow>();
            #endregion
        }
    }
}
