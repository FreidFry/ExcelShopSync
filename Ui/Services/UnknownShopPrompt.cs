using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.ViewModels;
using Ui.Interfaces;
using Ui.ModelView.Models;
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

    public async Task<bool> ChooseShopsAsync(IEnumerable<IExcelFile> targets, IEnumerable<IExcelFile> sources)
    {
        static bool IsAmbiguous(IExcelFile file) => file.ShopCandidates.Count > 0;

        // Источник может оказаться и обычным прайс-листом, случайно похожим на магазины.
        var priceList = localizationService.GetMessageString("ChooseShopPriceList");
        List<ShopChoice> choices =
        [
            .. targets
                .Where(IsAmbiguous)
                .Select(f => new ShopChoice(f, localizationService.GetMessageString("ChooseShopTarget"))),
            .. sources
                .Where(IsAmbiguous)
                .Select(f => new ShopChoice(f, localizationService.GetMessageString("ChooseShopSource"), priceList)),
        ];
        if (choices.Count == 0)
            return true;

        var window = new ShopChoiceWindow(choices);
        // Если приложение свёрнуто, окно показывается не модально и ShowDialogAsync возвращается сразу.
        var closed = new TaskCompletionSource();
        window.Closed += (_, _) => closed.TrySetResult();
        await windowPresenter.ShowDialogAsync(window);
        await closed.Task;
        if (!window.Confirmed)
            return false;

        foreach (var choice in choices)
        {
            if (choice.Shop is { } shop)
                excelFileFactory.AssignShop(choice.File, shop);
            logger.LogInfo($"Shop chosen by user for {choice.File.FileName}: {choice.Selected}");
        }
        return true;
    }

    // Пустое имя магазина — заголовки не совпали ни с одним шаблоном. Если подошли несколько,
    // новый шаблон не нужен: магазин выбирают при запуске (ChooseShopsAsync).
    private static UnknownFile? Find(IExcelFile file)
    {
        if (!string.IsNullOrEmpty(file.ShopName) || file.ShopCandidates.Count > 0)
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
            // Запуск продолжится сам, поэтому колонки должны быть указаны до возврата. Если приложение свёрнуто,
            // окно показывается не модально и ShowDialogAsync возвращается сразу.
            var closed = new TaskCompletionSource();
            window.Closed += (_, _) => closed.TrySetResult();
            await windowPresenter.ShowDialogAsync(window);
            await closed.Task;
        }
        return created;
    }
}
