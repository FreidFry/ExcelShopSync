using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Business.Extensions.Dependency;
using Core.Interfaces;
using Core.Interfaces.Common;
using Microsoft.Extensions.DependencyInjection;
using Ui.AppConfigs;
using Ui.Windows;

namespace Ui
{
    public class App : Application
    {
        private readonly ServiceProvider _serviceProvider;
        private readonly ILocalizationManager _localizationManager;
        private readonly IConfigurationManager _configurationManager;

        public App()
        {
            var services = new ServiceCollection();
            services.AddDependencyInjection();
            services.AddFactoriesDependency();

            _serviceProvider = services.BuildServiceProvider();

            _configurationManager = _serviceProvider.GetRequiredService<IConfigurationManager>();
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
                var initialSettings = _configurationManager.Load();
                ApplyRuntimeSettings(initialSettings);
                _configurationManager.OnSettingsApplied += ApplyRuntimeSettings;

                var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
                desktop.MainWindow = mainWindow;
            }
            base.OnFrameworkInitializationCompleted();
        }

        private void ApplyRuntimeSettings(IAppSettings settings)
        {
            var culture = new CultureInfo(settings.LanguageCode);
            _localizationManager.SetCulture(culture);

            if (settings.ThemeVariant != null)
            {
                RequestedThemeVariant = settings.ThemeVariant;
            }
        }
    }
}
