using Business.Extensions;
using Business.Services.Reports;
using Core.Exceptions;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Operations;
using Core.Reports;
using Microsoft.Extensions.DependencyInjection;

namespace Business.Pipeline
{
    /// <summary>
    /// Каждая строка проходит через все задачи сразу: снимок значений → задачи по порядку (<see cref="OperationGraph"/>) → отчёт.
    /// О самих задачах не знает ничего, поэтому при добавлении новой не меняется.
    /// </summary>
    public class TaskPipeline(
        IServiceProvider services,
        IGetProductManager productManager,
        IFileStorage fileStorage,
        IProductStorage productStorage,
        IDatabaseSearcher databaseSearcher,
        IShopStorage shopStorage,
        RunReportBuilder reportBuilder,
        RunTimings timings,
        ILocalizationService localizationService,
        ILogger logger
    ) : ITaskPipeline
    {
        private IReadOnlyList<OperationInfo> _infos = [];

        public IReadOnlyList<ISyncOperation> Operations { get; private set; } = [];

        public void Prepare(IReadOnlyList<OperationInfo> operations)
        {
            _infos = operations;
            Operations = [.. operations.Select(o => services.GetRequiredKeyedService<ISyncOperation>(o.Id))];
            logger.LogInfo("Executes: " + string.Join(", ", Operations.Select(Name)));

            using (logger.MeasureTime("Read products from all sources"))
                productManager.FetchAllProducts(operations.SelectMany(o => o.SourceColumns).ToHashSet());
        }

        public RunReport Process(HashSet<string> errors, Action<RunProgress> onProgress)
        {
            try
            {
                RunReport report;
                using (logger.MeasureTime("Process all files"))
                    report = ProcessFiles(errors, onProgress);
                report.Times.AddRange(GetTimes());
                return report;
            }
            finally
            {
                // И после остановки: останавливают как раз то, что идёт слишком долго.
                foreach (var (stage, time) in timings.Stages.OrderByDescending(s => s.Value))
                    logger.LogTime($"  of which {stage}", time);
            }
        }

        private IEnumerable<StageTime> GetTimes()
        {
            string L(string key) => localizationService.GetString("RunReport", key);

            foreach (var file in fileStorage.Target.Concat(fileStorage.Source))
                yield return new StageTime(string.Format(L("TimeOpen"), file.FileName), file.OpenTime);
            foreach (var file in fileStorage.Source)
                yield return new StageTime(string.Format(L("TimeRead"), file.FileName), file.ReadTime);

            foreach (var (info, operation) in _infos.Zip(Operations))
                if (timings.Stages.TryGetValue(Name(operation), out var time))
                    yield return new StageTime(string.Format(L("TimeTask"), localizationService.GetTitle(info)), time);

            foreach (
                var (stage, key) in new[]
                {
                    (RunTimings.ProductSearch, "TimeSearch"),
                    (RunTimings.Rows, "TimeRows"),
                    (RunTimings.Report, "TimeReport"),
                    (RunTimings.Waiting, "TimeWaiting"),
                }
            )
                if (timings.Stages.TryGetValue(stage, out var time))
                    yield return new StageTime(L(key), time, stage == RunTimings.Waiting);
        }

        private RunReport ProcessFiles(HashSet<string> errors, Action<RunProgress> onProgress)
        {
            // Наценка берёт цены из самого файла: ни источники, ни связи ей не нужны.
            if (_infos.Any(o => o.NeedsSource))
                CheckSources(errors);

            BuildReport(() => reportBuilder.Begin(_infos));
            var active = Operations.Where(Start).ToList();

            var files = fileStorage.Target;
            for (var i = 0; i < files.Count; i++)
            {
                var file = files[i];
                onProgress(new RunProgress(RunStage.Processing, file.FileName, i + 1, files.Count));
                using (logger.MeasureTime($"Process \"{file.FileName}\""))
                    foreach (var page in file.SheetList)
                        timings.Measure(RunTimings.Rows, () => ProcessSheet(file, page, active));
            }

            // Без Try: задача, которая не смогла проверить итог, не должна пропустить его к сохранению.
            foreach (var operation in active)
                timings.Measure(Name(operation), operation.AfterPass);

            // Порядок ошибок — по задачам, а не по файлам.
            foreach (var operation in Operations)
            {
                errors.UnionWith(operation.Errors);
                logger.LogInfo($"Finish {Name(operation)}");
            }

            onProgress(new RunProgress(RunStage.Report));
            RunReport? report = null;
            BuildReport(() => report = reportBuilder.Build(errors));
            // Отчёт добавляет свои ошибки (нет колонки, нет значений): без них итог был бы «без ошибок».
            errors.UnionWith(report!.Errors);
            return report;
        }

        private void CheckSources(HashSet<string> errors)
        {
            databaseSearcher.EnsureAvailable(localizationService);
            if (Operations.Any(o => o.ReportsEmptySources))
                return;
            // Обычно это значит, что в источнике не узнаны заголовки.
            foreach (var file in productStorage.EmptySources)
                errors.Add(string.Format(localizationService.GetString("RunReport", "EmptySource"), file));
        }

        private bool Start(ISyncOperation operation)
        {
            RunContext.ThrowIfCancellationRequested();
            logger.LogInfo($"Start {Name(operation)}");
            var started = false;
            return Try(operation, Name(operation), () => started = timings.Measure(Name(operation), operation.Start)) && started;
        }

        private void ProcessSheet(IExcelFile file, IExcelSheet page, List<ISyncOperation> operations)
        {
            var sheet = new SheetContext(file, page, productStorage, databaseSearcher, shopStorage, timings);
            if (!sheet.HasData)
                return;

            List<(ISyncOperation Operation, Action<RowContext> Handle)> handlers = [];
            // Без артикула искать товары не по чему.
            if (sheet.ArticleColumn > 0)
                foreach (var operation in operations)
                {
                    Action<RowContext>? handle = null;
                    if (Try(operation, file.FileName, () => handle = timings.Measure(Name(operation), () => operation.OpenSheet(sheet))) && handle != null)
                        handlers.Add((operation, handle));
                }

            BuildReport(() => reportBuilder.OpenSheet(sheet));
            foreach (var rows in sheet.GetRowGroups())
            {
                BuildReport(() => reportBuilder.BeforeRows(rows));
                for (var i = 0; i < handlers.Count; i++)
                {
                    var (operation, handle) = handlers[i];
                    if (Try(operation, file.FileName, () => timings.Measure(Name(operation), () => HandleRows(handle, rows))))
                        continue;
                    // Ошибка на строке снимает с листа только эту задачу.
                    handlers.RemoveAt(i--);
                }
                BuildReport(() => reportBuilder.AfterRows(rows));
            }
            BuildReport(reportBuilder.CloseSheet);
        }

        private static void HandleRows(Action<RowContext> handle, IReadOnlyList<RowContext> rows)
        {
            foreach (var row in rows)
            {
                RunContext.ThrowIfCancellationRequested();
                handle(row);
            }
        }

        private static string Name(ISyncOperation operation) => operation.GetType().Name;

        private static bool Try(ISyncOperation operation, string context, Action action) =>
            OperationWrapper.Try(action, operation.Errors, context, Name(operation));

        // Без отчёта пользователь не увидел бы, что изменится, поэтому запуск прерывается: сохранять вслепую нельзя.
        private void BuildReport(Action action)
        {
            try
            {
                timings.Measure(RunTimings.Report, action);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError($"Build report failed: {ex}");
                throw new AppException(string.Format(localizationService.GetErrorString("PreviewFailed"), ex.Message), ex);
            }
        }
    }
}
