using Avalonia.Controls;

namespace Ui.Interfaces;

/// <summary>
/// Создание окон через DI и показ поверх активного окна. Показанные окна регистрируются
/// в <see cref="IWindowProvider"/>, чтобы диалоги знали своего владельца.
/// </summary>
public interface IWindowPresenter
{
    TWindow Create<TWindow>()
        where TWindow : class;

    void Show(Window window);

    Task ShowDialogAsync(Window window, CancellationToken cancellationToken = default);

    Window? GetActiveWindow();
}
