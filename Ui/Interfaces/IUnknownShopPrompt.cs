using Core.Interfaces.Excel;

namespace Ui.Interfaces;

/// <summary>
/// Предупреждает о целевых файлах, магазин которых не определился (нет подходящего шаблона),
/// и предлагает создать шаблон по заголовкам файла. Без шаблона в такой файл ничего не переносится.
/// </summary>
public interface IUnknownShopPrompt
{
    /// <summary>Открывает файлы по путям и проверяет их. Для только что выбранных файлов.</summary>
    Task CheckPathsAsync(IReadOnlyCollection<string> paths);

    /// <summary>Проверяет уже открытые файлы. <c>true</c> — пользователь создал шаблон (файлы стоит открыть заново).</summary>
    Task<bool> CheckFilesAsync(IEnumerable<IExcelFile> files);

    /// <summary>
    /// Просит выбрать магазин для файлов, к которым подошли несколько шаблонов. Если таких нет, ничего не показывает.
    /// </summary>
    /// <returns><c>false</c> — пользователь отказался, запускать нельзя.</returns>
    Task<bool> ChooseShopsAsync(IEnumerable<IExcelFile> targets, IEnumerable<IExcelFile> sources);
}
