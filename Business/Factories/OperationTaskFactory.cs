using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Business.Extensions;
using Business.Services;
using Business.Services.Reports;
using Core.Attributes;
using Core.Interfaces.Common;
using Core.Interfaces.Operations;
using Core.Reports;
using Microsoft.Extensions.DependencyInjection;

namespace Business.Factories
{
    public class OperationTaskFactory(
        IServiceScopeFactory scopeFactory,
        ILocalizationService localizationService,
        ILogger logger,
        IDialogService dialogService
    ) : IOperationTaskFactory
    {
        // Операции создаются заново в отдельном scope на каждый запуск, чтобы их
        // состояние (Errors, кэши зависимостей) не переходило между запусками.
        private Dictionary<string, IExecuteOperation>? _tasksMap;

        private static Dictionary<string, IExecuteOperation> BuildTasksMap(
            IEnumerable<IExecuteOperation> executeOperations
        ) =>
            executeOperations
                .Select(t => new { Task = t, Attr = t.GetType().GetCustomAttribute<TaskAttribute>() })
                .Where(x => x.Attr != null)
                .ToDictionary(x => x.Attr!.Name, x => x.Task);

        public IExecuteOperation? CreateTask(string taskName) =>
            _tasksMap != null && _tasksMap.TryGetValue(taskName, out var task) ? task : null;

        public Task ExecuteOperations(Visual parent) =>
            RunInScopeAsync(tasksToRun => tasksToRun.AddOperationTask(parent, this));

        public Task ExecuteOperations(List<string> tasks) =>
            ExecuteOperations(tasks, null, CancellationToken.None);

        public Task ExecuteOperations(
            List<string> tasks,
            IProgress<RunProgress>? progress,
            CancellationToken cancellationToken
        ) =>
            RunInScopeAsync(
                tasksToRun => tasksToRun.AddOperationTask(tasks, this),
                progress,
                cancellationToken
            );

        private async Task RunInScopeAsync(
            Action<List<IExecuteOperation>> selectTasks,
            IProgress<RunProgress>? progress = null,
            CancellationToken cancellationToken = default
        )
        {
            using var scope = scopeFactory.CreateScope();
            _tasksMap = BuildTasksMap(scope.ServiceProvider.GetServices<IExecuteOperation>());
            try
            {
                List<IExecuteOperation> selected = [];
                selectTasks(selected);
                await RunAsync(SortByOrder(selected), scope.ServiceProvider, progress, cancellationToken);
            }
            finally
            {
                _tasksMap = null;
            }
        }

        /// <summary>
        /// Порядок выполнения задаётся <see cref="TaskAttribute.Order"/> (по возрастанию),
        /// а не порядком флажков в окне: например, наценка должна идти после переноса цен.
        /// Повторы убираются, сохранение добавляется в конце отдельно.
        /// </summary>
        internal static List<IExecuteOperation> SortByOrder(IEnumerable<IExecuteOperation> tasks) =>
            tasks
                .Where(t => GetAttribute(t)?.Name != SaveTaskName)
                .Distinct()
                .OrderBy(t => GetAttribute(t)?.Order ?? int.MaxValue)
                .ToList();

        private static TaskAttribute? GetAttribute(IExecuteOperation task) =>
            task.GetType().GetCustomAttribute<TaskAttribute>();

        private const string SaveTaskName = "SavePackages";

        private async Task RunAsync(
            List<IExecuteOperation> tasksToRun,
            IServiceProvider services,
            IProgress<RunProgress>? progress,
            CancellationToken cancellationToken
        )
        {
            HashSet<string> errors = [];

            logger.LogInfo(
                "Executes: " + string.Join(", ", tasksToRun.Select(t => t.GetType().Name))
            );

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
                var snapshot = await Task.Run(() => Try(() => reportBuilder?.Capture(), "Snapshot"));

                for (var i = 0; i < tasksToRun.Count; i++)
                {
                    var task = tasksToRun[i];
                    Report(new RunProgress(RunStage.Task, GetAttribute(task)?.Name, i + 1, tasksToRun.Count));
                    await Task.Run(() => RunTaskAsync(task, errors, cancellationToken));
                }

                Report(new RunProgress(RunStage.Report));
                report =
                    snapshot == null || reportBuilder == null
                        ? null
                        : await Task.Run(() =>
                            Try(
                                () =>
                                    reportBuilder.Build(
                                        snapshot,
                                        checkSource: tasksToRun.Any(t => t is not IncreasePricePercent),
                                        errors
                                    ),
                                "Build report"
                            )
                        );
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

            if (report != null && preview != null && !await preview.ConfirmSaveAsync(report))
            {
                logger.LogInfo("Save cancelled by user after preview.");
                await dialogService.ShowDefaultDialogAsync(
                    localizationService.GetString(ReportResource, "SaveCancelledTitle"),
                    localizationService.GetString(ReportResource, "SaveCancelledText")
                );
                return;
            }

            // «Найти отсутствующие»: подсвечиваем такие артикулы прямо в файле перед сохранением.
            if (report != null && tasksToRun.Any(t => t is FindMissingProducts))
            {
                var fileStorage = services.GetService<Core.Interfaces.Storage.IFileStorage>();
                if (fileStorage != null)
                    logger.LogInfo($"Highlighted missing: {MissingHighlighter.Apply(report, fileStorage.Target)}");
            }

            var saveTask = CreateTask(SaveTaskName);
            Report(new RunProgress(RunStage.Saving));
            if (saveTask != null)
                await RunTaskAsync(saveTask, errors, CancellationToken.None);

            var reportPaths = WriteReports(report, saveTask, services, errors);

            if (errors.Count == 0)
            {
                logger.LogInfo("Finish without errors.");
                var title = localizationService.GetMessageString("Finish");
                var msg = localizationService.GetMessageString("FinishText");
                await dialogService.ShowDefaultDialogAsync(title, msg + ReportsText(reportPaths));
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
                    $"{msg}\n" + string.Join("\n", errors) + ReportsText(reportPaths)
                );
            }
        }

        private const string ReportResource = "RunReport";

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
            IExecuteOperation? saveTask,
            IServiceProvider services,
            HashSet<string> errors
        )
        {
            var writer = services.GetService<RunReportWriter>();
            if (report == null || writer == null || saveTask is not SavePackages save)
                return [];

            foreach (var error in save.Errors)
                if (!report.Errors.Contains(error))
                    report.Errors.Add(error);

            try
            {
                return writer.Write(report, save.SavedPaths);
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

        private T? Try<T>(Func<T?> action, string what)
            where T : class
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
                return null;
            }
        }

        public bool HasCheckedCheckbox(Visual parent)
        {
            foreach (var child in parent.GetVisualChildren())
            {
                switch (child)
                {
                    case CheckBox { IsChecked: true }:
                    case not null when HasCheckedCheckbox(child):
                        return true;
                }
            }
            return false;
        }

        public bool HasCheckedCheckbox(int count)
        {
            return count > 0;
        }
    }
}
