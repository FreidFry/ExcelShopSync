using Business.Extensions;
using Business.Services;
using Business.Services.Reports;
using Core.Enums;
using Core.Exceptions;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.DataBase;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;
using Core.Operations;
using Core.Reports;
using Microsoft.Extensions.DependencyInjection;

namespace Business.Factories
{
    public class OperationTaskFactory(
        IServiceScopeFactory scopeFactory,
        OperationCatalog catalog,
        ILocalizationService localizationService,
        ILogger logger,
        IDialogService dialogService
    ) : IOperationTaskFactory
    {
        // Операции создаются заново в отдельном scope на каждый запуск, чтобы их
        // состояние (Errors, кэши зависимостей) не переходило между запусками.
        public Task ExecuteOperations(IReadOnlyList<string> tasks) =>
            ExecuteOperations(tasks, null, CancellationToken.None);

        public async Task ExecuteOperations(
            IReadOnlyList<string> tasks,
            IProgress<RunProgress>? progress,
            CancellationToken cancellationToken
        )
        {
            using var scope = scopeFactory.CreateScope();
            await RunAsync(catalog.InRunOrder(tasks), scope.ServiceProvider, progress, cancellationToken);
        }

        /// <summary>
        /// Убирает из запуска файлы, магазин которых не узнан: без шаблона неизвестно, какие колонки
        /// менять, поэтому такой файл не обрабатывается и не сохраняется.
        /// </summary>
        /// <returns><c>false</c> — обрабатывать больше нечего.</returns>
        private bool SkipUnknownShops(IServiceProvider services, HashSet<string> errors)
        {
            var targets = services.GetRequiredService<IFileStorage>().Target;
            var unknown = targets.Where(file => string.IsNullOrEmpty(file.ShopName)).ToList();
            foreach (var file in unknown)
            {
                targets.Remove(file);
                var error = string.Format(localizationService.GetErrorString("ErrorNoShopName"), file.FileName);
                logger.LogWarning(error);
                errors.Add(error);
                (file as IDisposable)?.Dispose();
            }
            return unknown.Count == 0 || targets.Count > 0;
        }

        private async Task RunAsync(
            List<OperationInfo> operations,
            IServiceProvider services,
            IProgress<RunProgress>? progress,
            CancellationToken cancellationToken
        )
        {
            HashSet<string> errors = [];
            List<IExecuteOperation> tasksToRun =
            [
                .. operations.Select(o => services.GetRequiredKeyedService<IExecuteOperation>(o.Id)),
            ];

            logger.LogInfo(
                "Executes: " + string.Join(", ", tasksToRun.Select(t => t.GetType().Name))
            );

            if (!SkipUnknownShops(services, errors))
            {
                await dialogService.ShowDefaultDialogAsync(
                    localizationService.GetMessageString("FinishWithProblems"),
                    string.Join("\n", errors)
                );
                return;
            }

            // Наценка берёт цены из самого файла: ни источники, ни связи ей не нужны.
            var usesSources = tasksToRun.Any(t => t is not IncreasePricePercent);
            if (usesSources)
            {
                await Task.Run(() =>
                    services.GetRequiredService<IDatabaseSearcher>().EnsureAvailable(localizationService)
                );
                // Обычно это значит, что в источнике не узнаны заголовки. «Снять с наличия» скажет об этом сама.
                var emptySources = tasksToRun.Any(t => t is ZeroMissingStock)
                    ? []
                    : services.GetRequiredService<IProductStorage>().EmptySources;
                foreach (var file in emptySources)
                    errors.Add(string.Format(localizationService.GetString(ReportResource, "EmptySource"), file));
            }

            // Отчёт и предпросмотр необязательны: без регистрации в DI запуск идёт как раньше.
            var reportBuilder = services.GetService<RunReportBuilder>();
            var preview = services.GetService<IRunPreviewService>();

            // Тяжёлая часть идёт вне UI-потока, чтобы окно не зависало и кнопка
            // «Остановить» срабатывала. Сохранение остаётся в UI-потоке: оно показывает диалоги.
            var stage = new RunProgress(RunStage.Preparing);
            void Report(RunProgress value)
            {
                stage = value;
                progress?.Report(value);
            }

            RunReport? report;
            try
            {
                using var context = RunContext.Begin(
                    cancellationToken,
                    (row, count) => progress?.Report(stage with { Row = row, RowCount = count })
                );

                Report(new RunProgress(RunStage.Preparing));
                var snapshot = await Task.Run(() => Prepare(() => reportBuilder?.Capture(), "Snapshot"));

                for (var i = 0; i < tasksToRun.Count; i++)
                {
                    var task = tasksToRun[i];
                    Report(new RunProgress(RunStage.Task, operations[i].Id, i + 1, tasksToRun.Count));
                    await Task.Run(() => RunTaskAsync(task, errors, cancellationToken));
                }

                Report(new RunProgress(RunStage.Report));
                report =
                    snapshot == null || reportBuilder == null
                        ? null
                        : await Task.Run(() =>
                            Prepare(
                                () =>
                                    reportBuilder.Build(
                                        snapshot,
                                        checkSource: usesSources,
                                        errors,
                                        operations
                                    ),
                                "Build report"
                            )
                        );
                // Отчёт добавляет свои ошибки (нет колонки, нет значений): без них итог был бы «без ошибок».
                if (report != null)
                    errors.UnionWith(report.Errors);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Файлы ещё не сохранены: изменения существуют только в памяти и отбрасываются.
                logger.LogInfo("Run stopped by user before saving.");
                await dialogService.ShowDefaultDialogAsync(
                    localizationService.GetString(ReportResource, "RunStoppedTitle"),
                    localizationService.GetString(ReportResource, "RunStoppedText")
                );
                return;
            }

            if (
                !await ConfirmMassRemovalAsync(tasksToRun)
                || report != null && preview != null && !await preview.ConfirmSaveAsync(report)
            )
            {
                logger.LogInfo("Save cancelled by user after preview.");
                await dialogService.ShowDefaultDialogAsync(
                    localizationService.GetString(ReportResource, "SaveCancelledTitle"),
                    localizationService.GetString(ReportResource, "SaveCancelledText")
                );
                return;
            }

            // «Найти отсутствующие»: подсвечиваем такие артикулы прямо в файле перед сохранением.
            var highlights = tasksToRun.Any(t => t is FindMissingProducts);
            if (report != null && highlights)
            {
                var fileStorage = services.GetService<Core.Interfaces.Storage.IFileStorage>();
                if (fileStorage != null)
                    logger.LogInfo($"Highlighted missing: {MissingHighlighter.Apply(report, fileStorage.Target)}");
            }

            var saveTask = services.GetRequiredService<SavePackages>();
            if (report != null)
                saveTask.ChangedFiles = report
                    .Changes.Select(c => c.FilePath)
                    .Concat(
                        report.Skipped.Where(s => highlights && s.Reason == SkipReason.NotFoundInSource).Select(s => s.FilePath)
                    )
                    .ToHashSet();
            Report(new RunProgress(RunStage.Saving));
            await RunTaskAsync(saveTask, errors, CancellationToken.None);

            var reportPaths = WriteReports(report, saveTask, services, errors);
            var details = UnchangedText(saveTask.Unchanged) + ReportsText(reportPaths);

            if (errors.Count == 0)
            {
                logger.LogInfo("Finish without errors.");
                var title = localizationService.GetMessageString("Finish");
                var msg = localizationService.GetMessageString("FinishText");
                await dialogService.ShowDefaultDialogAsync(title, msg + details);
            }
            else
            {
                logger.LogInfo("Finish with errors:");
                var title = localizationService.GetMessageString("FinishWithProblems");
                var msg = localizationService.GetMessageString("FinishWithProblemsText");
                foreach (var error in errors)
                    logger.LogWarning(error);
                await dialogService.ShowDefaultDialogAsync(
                    title,
                    $"{msg}\n" + string.Join("\n", errors) + details
                );
            }
        }

        private const string ReportResource = "RunReport";

        /// <returns><c>false</c> — пользователь увидел, что с продажи снимается слишком много, и отказался.</returns>
        private async Task<bool> ConfirmMassRemovalAsync(IEnumerable<IExecuteOperation> tasks)
        {
            var line = localizationService.GetString(ReportResource, "MassRemovalFile");
            var files = tasks
                .OfType<ZeroMissingStock>()
                .SelectMany(t => t.MassRemovals)
                .Select(r => string.Format(line, r.FileName, r.Removed, r.Total))
                .ToList();
            return files.Count == 0
                || await dialogService.QuestionDialogAsync(
                    localizationService.GetString(ReportResource, "MassRemovalTitle"),
                    string.Format(localizationService.GetString(ReportResource, "MassRemovalText"), string.Join("\n", files)),
                    MyIcon.Warning
                );
        }

        private string UnchangedText(List<IExcelFile> files) =>
            files.Count == 0
                ? string.Empty
                : "\n\n"
                    + string.Format(
                        localizationService.GetString(ReportResource, "NotChanged"),
                        string.Join(", ", files.Select(f => f.FileName))
                    );

        private async Task RunTaskAsync(
            IExecuteOperation task,
            HashSet<string> errors,
            CancellationToken cancellationToken
        )
        {
            var taskName = task.GetType().Name;
            logger.LogInfo($"Start {taskName}");

            task.Errors.Clear();
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await task.Execute();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.LogInfo($"{taskName} stopped");
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError($"{taskName} failed: {ex}");
                task.Errors.Add($"[{taskName}] {ex.Message}");
            }

            foreach (var error in task.Errors)
                errors.Add(error);

            logger.LogInfo($"Finish {taskName}");
        }

        private List<string> WriteReports(
            RunReport? report,
            SavePackages save,
            IServiceProvider services,
            HashSet<string> errors
        )
        {
            var writer = services.GetService<RunReportWriter>();
            if (report == null || writer == null)
                return [];

            foreach (var error in save.Errors)
                if (!report.Errors.Contains(error))
                    report.Errors.Add(error);

            try
            {
                // О пропущенном сообщаем и для файла без изменений: его отчёт ложится рядом с исходным.
                var paths = new Dictionary<IExcelFile, string>(save.SavedPaths);
                foreach (var file in save.Unchanged)
                    paths[file] = file.FileLocation;
                return writer.Write(report, paths);
            }
            catch (Exception ex)
            {
                logger.LogError($"Report failed: {ex}");
                errors.Add(
                    string.Format(localizationService.GetString(ReportResource, "ReportFailed"), ex.Message)
                );
                return [];
            }
        }

        private string ReportsText(List<string> paths) =>
            paths.Count == 0
                ? string.Empty
                : "\n\n" + localizationService.GetString(ReportResource, "ReportSaved") + "\n" + string.Join("\n", paths);

        // Без снимка или отчёта пользователь не увидел бы, что изменится, поэтому запуск прерывается:
        // сохранять вслепую нельзя.
        private T Prepare<T>(Func<T> action, string what)
        {
            try
            {
                return action();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError($"{what} failed: {ex}");
                throw new AppException(
                    string.Format(localizationService.GetErrorString("PreviewFailed"), ex.Message),
                    ex
                );
            }
        }

    }
}
