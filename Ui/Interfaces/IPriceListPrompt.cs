using Core.Interfaces.Excel;

namespace Ui.Interfaces;

/// <summary>При запуске предлагает проверить и отметить колонки прайс-листов, которые ещё не размечены.</summary>
public interface IPriceListPrompt
{
    /// <param name="sources">Открытые источники. Новая разметка сразу применяется к ним.</param>
    /// <returns><c>false</c> — пользователь отказался, запускать нельзя.</returns>
    Task<bool> CheckAsync(IEnumerable<IExcelFile> sources);
}
