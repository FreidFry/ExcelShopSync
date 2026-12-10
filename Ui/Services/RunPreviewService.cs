using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Core.Interfaces.Common;
using Core.Reports;
using Ui.Interfaces;
using Ui.Windows;

namespace Ui.Services
{
    /// <summary>Окно предпросмотра изменений запуска; вызывается из фонового потока, поэтому через диспетчер.</summary>
    public class RunPreviewService(IWindowProvider windowProvider, ILocalizationService localization)
        : IRunPreviewService
    {
        public Task<bool> ConfirmSaveAsync(RunReport report) =>
            Dispatcher.UIThread.InvokeAsync(async () =>
            {
                var window = new RunPreviewWindow(report, localization);
                var owner =
                    windowProvider.GetActiveWindow()
                    ?? (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

                // Без владельца ShowDialog невозможен — показываем обычное окно и ждём его закрытия.
                if (owner == null)
                {
                    var closed = new TaskCompletionSource();
                    window.Closed += (_, _) => closed.TrySetResult();
                    window.Show();
                    await closed.Task;
                    return window.Confirmed;
                }

                await window.ShowDialog(owner);
                return window.Confirmed;
            });
    }
}
