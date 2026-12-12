using Business.Pipeline;
using Business.Services.Reports;
using Core.Interfaces.Common;
using Core.Interfaces.Storage;
using Core.Operations;
using Core.Reports;

namespace Business.Services
{
    /// <summary>
    /// «Найти отсутствующие». Сам поиск делает отчёт о запуске (артикулы, которых нет
    /// в источниках, и строки без артикула попадают в предпросмотр и в отчёт .xlsx),
    /// а при выбранной задаче такие артикулы ещё и подсвечиваются в файле магазина
    /// (<see cref="MissingHighlighter"/>). Раньше результат писался в missing.txt
    /// на рабочий стол.
    /// </summary>
    public class FindMissingProducts(IFileStorage fileStorage, ILocalizationService localizationService, ILogger logger)
        : ISyncOperation
    {
        public static OperationInfo Info { get; } =
            new(OperationIds.FindMissingProducts, "MainWindow.FindMissing")
            {
                DescriptionKey = "MainWindow.FindMissingHint",
                Columns = [],
                GroupKey = "MainWindow.GroupCheck",
            };

        public List<string> Errors { get; } = [];

        public bool Start()
        {
            // Без источников не с чем сравнивать: иначе все артикулы считались бы отсутствующими.
            if (fileStorage.Source.Count == 0)
                Errors.Add(localizationService.GetString("RunReport", "FindMissingNoSource"));
            return true;
        }

        public Action<RowContext>? OpenSheet(SheetContext sheet) => null;

        public IEnumerable<string> BeforeSave(RunReport report)
        {
            logger.LogInfo($"Highlighted missing: {MissingHighlighter.Apply(report, fileStorage.Target)}");
            return report.Skipped.Where(s => s.Reason == SkipReason.NotFoundInSource).Select(s => s.FilePath);
        }
    }
}
