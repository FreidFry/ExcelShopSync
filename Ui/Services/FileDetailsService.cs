using Core.Entity;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.ViewModels;
using Ui.Interfaces;
using Ui.ModelView.View;
using Ui.Windows;

namespace Ui.Services;

public class FileDetailsService(
    IFileDetailsReader reader,
    IWindowPresenter windowPresenter,
    IDialogService dialogService,
    ILocalizationService localizationService,
    ILogger logger
) : IFileDetailsService
{
    private const string Resource = "FileDetailsWindow";

    public async Task ShowAsync(string path)
    {
        if (await ReadAsync(path) is not { } details)
            return;
        var vm = new FileDetailsViewModel(details, localizationService, OpenTemplateAsync);
        await windowPresenter.ShowDialogAsync(new FileDetailsWindow(vm));
    }

    private async Task<FileDetails?> ReadAsync(string path)
    {
        try
        {
            // Большая книга открывается секунды — не держим UI-поток.
            return await Task.Run(() => reader.Read(path));
        }
        catch (Exception ex)
        {
            logger.LogError($"Cannot read file details ({Path.GetFileName(path)}): {ex.Message}");
            await dialogService.ShowDefaultDialogAsync(
                localizationService.GetString(Resource, "OpenFailedTitle"),
                string.Format(
                    localizationService.GetString(Resource, "OpenFailedText"),
                    Path.GetFileName(path),
                    ex.Message
                ),
                MyIcon.Error
            );
            return null;
        }
    }

    /// <summary>Открывает шаблон магазина этого файла (или создаёт новый) и перечитывает файл.</summary>
    private async Task<FileDetails?> OpenTemplateAsync(FileDetails details)
    {
        var window = windowPresenter.Create<ShopManagerWindow>();
        if (window.DataContext is not IShopManagerViewModel vm)
            return null;

        if (details.ShopName != null)
        {
            vm.SelectedShop = details.ShopName;
        }
        else
        {
            var headers = details.Sheets.FirstOrDefault(s => s.Columns.Count > 0)?.Columns ?? [];
            if (!await vm.CreateShopFromHeadersAsync([.. headers.Select(c => c.Header)]))
                return null;
        }

        await windowPresenter.ShowDialogAsync(window);
        return await ReadAsync(details.Path);
    }
}
