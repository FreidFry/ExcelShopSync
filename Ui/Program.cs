using Avalonia;
using ReactiveUI.Avalonia;
using Ui.AppConfigs;

namespace Ui;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    private static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure<App>()
            .UsePlatformDetect()
            .UseReactiveUI(builder =>
                // Ошибки команд (ReactiveCommand) без этого обработчика завершали бы приложение.
                builder.WithExceptionHandler(
                    new CommandExceptionObserver(ex => (Application.Current as App)?.HandleCommandError(ex))
                )
            )
            .WithInterFont()
            .LogToTrace();
}
