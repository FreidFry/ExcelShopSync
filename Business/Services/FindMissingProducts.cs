using Core.Attributes;
using Core.Interfaces.Common;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;
using Core.Properties;

namespace Business.Services
{
    /// <summary>
    /// «Найти отсутствующие». Сам поиск делает отчёт о запуске (артикулы, которых нет
    /// в источниках, и строки без артикула попадают в предпросмотр и в отчёт .xlsx),
    /// а при выбранной задаче такие артикулы ещё и подсвечиваются в файле магазина
    /// (<see cref="Reports.MissingHighlighter"/>). Раньше результат писался в missing.txt
    /// на рабочий стол.
    /// </summary>
    [Task(nameof(ProductProcessingOptions.ShouldFindMissingProducts), 7)]
    public class FindMissingProducts(IFileStorage fileStorage, ILocalizationService localizationService)
        : IExecuteOperation
    {
        public List<string> Errors { get; } = [];

        public Task Execute()
        {
            // Без источников не с чем сравнивать: иначе все артикулы считались бы отсутствующими.
            if (fileStorage.Source.Count == 0)
                Errors.Add(localizationService.GetString("RunReport", "FindMissingNoSource"));
            return Task.CompletedTask;
        }
    }
}
