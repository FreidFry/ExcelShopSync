using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.ViewModels;
using Ui.Interfaces;
using Ui.Windows;

namespace Ui.Services;

public class UnknownShopPrompt(
    IExcelFileFactory excelFileFactory,
    IWindowPresenter windowPresenter,
    IDialogService dialogService,
    ILocalizationService localizationService,
    ILogger logger
) : IUnknownShopPrompt
{
    private sealed record UnknownFile(string FileName, IReadOnlyCollection<string> Headers);

    public async Task CheckPathsAsync(IReadOnlyCollection<string> paths)
    {
        if (paths.Count == 0)
            return;

        // Открытие книги может занять время — не держим UI-поток.
        var unknown = await Task.Run(() =>
        {
            List<UnknownFile> result = [];
            foreach (var path in paths)
            {
                IExcelFile? file = null;
                try
                {
                    file = excelFileFactory.Create(path);
                    if (Find(file) is { } found)
                        result.Add(found);
                }
                catch (Exception ex)
                {
                    // Файл не открылся — об этом скажет сам запуск; здесь только проверка магазина.
                    logger.LogWarning($"Shop check skipped for {Path.GetFileName(path)}: {ex.Message}");
                }
                finally
                {
                    (file as IDisposable)?.Dispose();
                }
            }
            return result;
        });

        await OfferAsync(unknown);
    }

    public async Task<bool> CheckFilesAsync(IEnumerable<IExcelFile> files)
    {
        var unknown = files.Select(Find).OfType<UnknownFile>().ToList();
        return await OfferAsync(unknown);
    }

    // Пустое имя магазина — заголовки не совпали ни с одним шаблоном.
    private static UnknownFile? Find(IExcelFile file)
    {
        if (!string.IsNullOrEmpty(file.ShopName))
            return null;

        var headers = file.SheetList
            .Select(sheet => sheet.UnmappedHeaders)
            .FirstOrDefault(h => h is { Count: > 0 })
            ?.Keys.ToList() ?? [];
        return new UnknownFile(file.FileName, headers);
    }

    /// <returns><c>true</c>, если создан хотя бы один шаблон.</returns>
    private async Task<bool> OfferAsync(IReadOnlyList<UnknownFile> unknown)
    {
        var created = false;
        foreach (var file in unknown)
        {
            logger.LogWarning($"Shop not detected for target file {file.FileName}");

            var title = localizationService.GetMessageString("UnknownShopTitle");
            var text = string.Format(localizationService.GetMessageString("UnknownShopText"), file.FileName);
            if (file.Headers.Count == 0)
            {
                // Без заголовков создавать шаблон не из чего — только предупреждаем.
                await dialogService.ShowDefaultDialogAsync(title, text, MyIcon.Warning);
                continue;
            }

            var question = text + "\n\n" + localizationService.GetMessageString("UnknownShopCreate");
            if (!await dialogService.QuestionDialogAsync(title, question, MyIcon.Warning))
                continue;

            var window = windowPresenter.Create<ShopManagerWindow>();
            if (window.DataContext is not IShopManagerViewModel vm)
                continue;
            // Окно открываем, только если шаблон создан: в нём остаётся указать, какая колонка что значит.
            if (!await vm.CreateShopFromHeadersAsync(file.Headers))
                continue;
            created = true;
            await windowPresenter.ShowDialogAsync(window);
        }
        return created;
    }
}
