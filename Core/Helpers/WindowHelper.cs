using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace Core.Helpers;

public static class WindowHelper
{
    /// <summary>Главное окно приложения — владелец для диалогов, когда своего окна под рукой нет.</summary>
    public static Window? GetActiveWindow()
    {
        if (
            Application.Current?.ApplicationLifetime
            is IClassicDesktopStyleApplicationLifetime desktop
        )
            return desktop.MainWindow!;
        return null;
    }
}
