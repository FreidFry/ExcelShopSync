using Business.Services.Operations;
using Business.Services.PriceLists;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Ui.Interfaces;
using Ui.ModelView.Models.PriceLists;
using Ui.Windows;

namespace Ui.Services;

public class PriceListPrompt(
    PriceListLayouts priceLists,
    IFileDetailsService fileDetails,
    IWindowPresenter windowPresenter,
    ILocalizationService localizationService
) : IPriceListPrompt
{
    // Файлы, с колонками которых пользователь уже согласился: пока файл не изменился, второй раз не спрашиваем.
    private readonly HashSet<(string Path, DateTime Changed)> _accepted = [];

    public async Task<bool> CheckAsync(IEnumerable<IExcelFile> sources)
    {
        // Файл узнанного магазина читается по шаблону.
        var files = sources.Where(f => string.IsNullOrEmpty(f.ShopName)).ToList();
        // Поиск заголовков проходит по всем строкам — не держим UI-поток.
        List<PriceListCheck> checks = await Task.Run(() => files.Select(Check).ToList());
        if (!checks.Any(IsQuestion))
            return true;

        var window = new PriceListCheckWindow(checks);
        // Если приложение свёрнуто, окно показывается не модально и ShowDialogAsync возвращается сразу.
        var closed = new TaskCompletionSource();
        window.Closed += (_, _) => closed.TrySetResult();
        await windowPresenter.ShowDialogAsync(window);
        await closed.Task;
        if (!window.Confirmed)
            return false;

        foreach (var check in checks.Where(c => c.State == PriceListState.ByHeaders))
            _accepted.Add(Key(check.File));
        return true;
    }

    private PriceListCheck Check(IExcelFile file) => new(file, State(file), EditAsync, localizationService);

    /// <summary>Есть ли о чём спрашивать.</summary>
    private bool IsQuestion(PriceListCheck check) =>
        check.State switch
        {
            PriceListState.Marked => false,
            PriceListState.ByHeaders => !_accepted.Contains(Key(check.File)),
            _ => true,
        };

    private static (string, DateTime) Key(IExcelFile file) =>
        (file.FileLocation, File.GetLastWriteTimeUtc(file.FileLocation));

    private static PriceListState State(IExcelFile file) =>
        file.PriceList is { } match ? match.NeedsCheck ? PriceListState.Moved : PriceListState.Marked
        : FetchProductPriceList.HasKnownHeaders(file) ? PriceListState.ByHeaders
        : PriceListState.Unknown;

    private async Task<PriceListState> EditAsync(IExcelFile file)
    {
        await fileDetails.ShowAsync(file.FileLocation, showData: true);
        return await Task.Run(() =>
        {
            priceLists.Apply(file);
            return State(file);
        });
    }
}
