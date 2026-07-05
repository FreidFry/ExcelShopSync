using Avalonia.Threading;
using Core.Enums;
using Core.Interfaces.Common;

namespace LocalDataBaseModule.Extensions;

public class ErrorHelper(IDialogService dialogService)
{
    public void ShowError(string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _ = dialogService.ShowDefaultDialogAsync("Error", message, MyIcon.Error);
        });
    }
}
