using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Ui.Interfaces;

namespace Ui.Services;

public class WindowPresenter(IServiceProvider serviceProvider, IWindowProvider windowProvider)
    : IWindowPresenter
{
    public TWindow Create<TWindow>()
        where TWindow : class => serviceProvider.GetRequiredService<TWindow>();

    public void Show(Window window)
    {
        RegisterWindowLifecycle(window);
        var owner = windowProvider.GetActiveWindow();
        if (owner != null && owner != window)
            _ = window.ShowDialog(owner);
        else
            window.Show();
    }

    public async Task ShowDialogAsync(Window window, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RegisterWindowLifecycle(window);
        var owner = windowProvider.GetActiveWindow();
        if (owner != null && owner != window)
            await window.ShowDialog(owner);
        else
            window.Show();
    }

    public Window? GetActiveWindow() => windowProvider.GetActiveWindow();

    private void RegisterWindowLifecycle(Window window)
    {
        windowProvider.RegisterWindow(window);
        window.Closed += (_, _) => windowProvider.UnregisterWindow(window);
    }
}
