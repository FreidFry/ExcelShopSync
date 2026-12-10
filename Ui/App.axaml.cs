using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Business.Extensions.Dependency;
using Core.Enums;
using Core.Interfaces;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ui.AppConfigs;
using Ui.Interfaces;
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

            RegisterGlobalExceptionLogging();
        }

        // Необработанные исключения раньше завершали приложение без следа в логе.
        private void RegisterGlobalExceptionLogging()
        {
            var logger = _serviceProvider.GetRequiredService<ILogger>();

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                logger.LogError($"Unhandled exception (terminating: {e.IsTerminating}): {e.ExceptionObject}");

            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                logger.LogError($"Unobserved task exception: {e.Exception}");
                e.SetObserved();
            };
        }

        /// <summary>Ошибка внутри команды: пишем в лог и сообщаем пользователю, приложение продолжает работать.</summary>
        public void HandleCommandError(Exception exception)
        {
            // Отмена диалога или запуска — не ошибка.
            if (exception is OperationCanceledException)
                return;

            _serviceProvider.GetRequiredService<ILogger>().LogError($"Command failed: {exception}");
            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    var localization = _serviceProvider.GetRequiredService<ILocalizationService>();
                    await _serviceProvider
                        .GetRequiredService<IDialogService>()
                        .ShowDefaultDialogAsync(
                            localization.GetErrorString("UnknownErrorTitle"),
                            localization.GetErrorString("UnknownErrorText"),
                            MyIcon.Error
                        );
                }
                catch (Exception ex)
                {
                    _serviceProvider.GetRequiredService<ILogger>().LogError($"Command error dialog failed: {ex}");
                }
            });
        }

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                ApplyRuntimeSettings(_configurationManager.Current);
                _configurationManager.OnSettingsApplied += ApplyRuntimeSettings;
                _configurationManager.OnSettingsApplied += _ => InitializeDatabase();

                var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
                desktop.MainWindow = mainWindow;

                // Раньше сервисы запускались блокирующим ожиданием в UI-потоке до появления
                // окна. Теперь — асинхронно после открытия окна, и сообщения (например,
                // «нет шаблонов магазинов») получают окно-владельца.
                mainWindow.Opened += OnMainWindowOpened;
            }
            base.OnFrameworkInitializationCompleted();
        }

        private async void OnMainWindowOpened(object? sender, EventArgs e)
        {
            if (sender is MainWindow window)
                window.Opened -= OnMainWindowOpened;

            try
            {
                await StartHostedServicesAsync();
            }
            catch (Exception ex)
            {
                _serviceProvider.GetRequiredService<ILogger>().LogError($"Startup services failed: {ex}");
            }

            try
            {
                // После сервисов: диалоги обновления не должны перебивать сообщения о шаблонах.
                var updater = _serviceProvider.GetRequiredService<IUpdateManagerFactory>().Create();
                await updater.ReportPreviousUpdateAsync();
                await updater.CheckOnStartupAsync();
            }
            catch (Exception ex)
            {
                _serviceProvider.GetRequiredService<ILogger>().LogError($"Startup update check failed: {ex}");
            }
        }

        private async Task StartHostedServicesAsync()
        {
            foreach (var service in _serviceProvider.GetServices<IHostedService>())
                await service.StartAsync(CancellationToken.None);

            // Таблица сопоставлений и колонки магазинов нужны синхронизации,
            // а не только окну БД. Магазины к этому моменту уже загружены.
            InitializeDatabase();
        }

        // Вызывается и при смене папки БД в настройках: новая база может быть пустой.
        private void InitializeDatabase()
        {
            try
            {
                _serviceProvider.GetRequiredService<IDataBaseInitializer>().InitializeDatabase();
            }
            catch (Exception ex)
            {
                _serviceProvider
                    .GetRequiredService<ILogger>()
                    .LogError($"Database initialization failed: {ex.Message}");
            }
        }

        private void ApplyRuntimeSettings(IAppSettings settings)
        {
            CultureInfo culture;
            try
            {
                culture = new CultureInfo(settings.LanguageCode ?? string.Empty);
            }
            catch (CultureNotFoundException)
            {
                // Повреждённый код языка в settings.json не должен ронять запуск.
                culture = CultureInfo.InvariantCulture;
            }
            _localizationManager.SetCulture(culture);

            if (settings.ThemeVariant != null)
            {
                RequestedThemeVariant = settings.ThemeVariant;
            }
        }
    }
}
