using Avalonia.Controls;

namespace Ui.Interfaces;

public interface IWindowPresenter
{
    TWindow Create<TWindow>()
        where TWindow : class;

    void Show(Window window);

    Task ShowDialogAsync(Window window, CancellationToken cancellationToken = default);

    Window? GetActiveWindow();
}
