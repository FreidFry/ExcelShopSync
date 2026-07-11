using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace Core.Helpers;

public static class WindowHelper
{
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
