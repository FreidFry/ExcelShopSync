using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Core.Interfaces;
using Core.Interfaces.Common;
using HotAvalonia;
using HotAvalonia.IO;
using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
using System.Runtime.CompilerServices;
using Ui.AppConfigs;
using Ui.Windows;

namespace Ui
{
    public class App : Application
    {
        private readonly ServiceProvider _serviceProvider;
        private readonly ILocalizationManager _localizationManager;
        private readonly IAppSettings _appSettings;

        public App()
        {
            var services = new ServiceCollection();
            services.AddDependencyInjection();
            
            _appSettings = new ConfigManager().Load();
            services.AddSingleton(_appSettings);
            
            _serviceProvider = services.BuildServiceProvider();
            _localizationManager = _serviceProvider.GetRequiredService<ILocalizationManager>();
        }
        
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var culture = new CultureInfo(_appSettings.LanguageCode);
                _localizationManager.SetCulture(culture);
                
                // Создание главного окна
                var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
                desktop.MainWindow = mainWindow;
            }

            base.OnFrameworkInitializationCompleted();
        }

    }
}
