using Business.Extensions;
using Business.Objects;
using Business.Services;
using Business.Services.Common;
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
using LocalDataBaseModule;
using Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Dto;
using Ui.Factories;
using Ui.Interfaces;
using Ui.ModelView.Models.Tasks;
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
            // Один экземпляр настроек: его загружает и обновляет ConfigManager.
            services.AddSingleton<IAppSettings>(sp =>
                sp.GetRequiredService<IConfigurationManager>().Current
            );

            #endregion

            services.AddSingleton<Core.Properties.ProductProcessingOptions>();
            services.AddSingleton<SessionStateStore>();
            services.AddSingleton<ILocalizationService, LocalizationService>();
            services.AddSingleton<IWindowProvider, WindowProvider>();
            services.AddSingleton<IAppPathsProvider, AppPathsProvider>();
            services.AddSingleton<IShopProvider, ShopProvider>();

            services.AddSingleton<ILogger, Logger>();
            services.AddSingleton<LegacyDataImporter>();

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

            services.AddProductLinks();

            #endregion

            #region Executes

            services.AddOperations();
            services.AddPriceLists();
            services.AddTransient<ITaskEditor, MarkupEditor>();
            services.AddTransient<TaskList>();

            // Отчёт о запуске (сбор изменений и запись .xlsx).
            services.AddScoped<Business.Services.Reports.RunReportBuilder>();
            services.AddScoped<Business.Services.Reports.RunReportWriter>();
            services.AddSingleton<IRunPreviewService, RunPreviewService>();
            services.AddSingleton<IQuestionDialog, QuestionDialog>();

            #endregion

            #region Factory
            services.AddTransient<IUpdateManagerFactory, UpdateManagerFactory>();

            services.AddTransient<IMessagesCustomService<IMsBox<string>, MessageBoxCustomParams>, Messages>();
            #endregion

            services.AddSingleton<IWindowPresenter, WindowPresenter>();
            services.AddTransient<IMainWindowNavigation, MainWindowNavigation>();
            services.AddTransient<IUnknownShopPrompt, UnknownShopPrompt>();
            // Один на всё время работы: помнит, с какими прайс-листами пользователь уже согласился.
            services.AddSingleton<IPriceListPrompt, PriceListPrompt>();
            services.AddTransient<IFileDetailsService, FileDetailsService>();

            services.AddTransient<ISettingViewModel, SettingViewModel>();
            services.AddTransient<IEditLoadFilesModel, EditLoadFilesViewModel>();
            services.AddTransient<IShopManagerViewModel, ShopManagerViewModel>();
            services.AddTransient<IMainViewModel, MainViewModel>();
            services.AddTransient<ProductLinksViewModel>();

            #region UI
            services.AddTransient<ILocalizationManager, LocalizationManager>();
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
