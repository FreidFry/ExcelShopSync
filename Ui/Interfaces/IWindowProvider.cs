using Avalonia.Controls;

namespace Ui.Interfaces
{
    public interface IWindowProvider
    {
        Window? GetActiveWindow();
        void RegisterWindow(Window window);
        void UnregisterWindow(Window window);
    }
}
