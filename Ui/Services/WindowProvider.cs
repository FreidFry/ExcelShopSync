using Avalonia.Controls;
using Ui.Interfaces;

namespace Ui.Services
{
    public class WindowProvider : IWindowProvider
    {
        private readonly List<Window> _windows = [];

        public void RegisterWindow(Window window)
        {
            if (!_windows.Contains(window))
                _windows.Add(window);
        }

        public void UnregisterWindow(Window window)
        {
            if (_windows.Contains(window))
                _windows.Remove(window);
        }

        // Активного окна нет, когда пользователь ушёл в другую программу, — тогда владелец верхнее из открытых.
        // Иначе сообщение о конце запуска открывалось отдельно и терялось за чужими окнами.
        public Window? GetActiveWindow()
        {
            return _windows.FirstOrDefault(w => w.IsActive) ?? _windows.LastOrDefault(w => w.IsVisible);
        }
    }
}
