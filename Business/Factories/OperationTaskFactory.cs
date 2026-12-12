using Business.Extensions;
using Business.Pipeline;
using Business.Services;
using Business.Services.Reports;
using Core.Exceptions;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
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
            var selected = catalog.InRunOrder(tasks);
            // До пропуска: работу пропущенной зависимости делает та операция, из-за которой её пропустили.
            if (catalog.FindUnselectedDependency(selected) is var (operation, dependency))
                throw new AppException(
                    string.Format(
                        localizationService.GetErrorString("TaskDependencyNotSelected"),
                        localizationService.GetTitle(operation),
                        localizationService.GetTitle(dependency)
                    )
                );

            var operations = OperationGraph.RemoveSkipped(selected);
            if (operations.Count < selected.Count)
                logger.LogInfo("Skipped, done by other tasks: " + string.Join(", ", selected.Except(operations).Select(o => o.Id)));

            using var scope = scopeFactory.CreateScope();
            await RunAsync(operations, scope.ServiceProvider, progress, cancellationToken);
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
            var pipeline = services.GetRequiredService<ITaskPipeline>();
            // Предпросмотр необязателен: без регистрации в DI файлы сохраняются сразу.
            var preview = services.GetService<IRunPreviewService>();

            // Тяжёлая часть идёт вне UI-потока, чтобы окно не зависало и кнопка
            // «Остановить» срабатывала. Сохранение остаётся в UI-потоке: оно показывает диалоги.
            var stage = new RunProgress(RunStage.Preparing);
            void Report(RunProgress value)
            {
                stage = value;
                progress?.Report(value);
            }

            RunReport report;
            try
            {
                using var context = RunContext.Begin(
                    cancellationToken,
                    (row, count) => progress?.Report(stage with { Row = row, RowCount = count })
                );

                Report(new RunProgress(RunStage.Preparing));
                await Task.Run(() => pipeline.Prepare(operations));

                if (!SkipUnknownShops(services, errors))
                {
                    await dialogService.ShowDefaultDialogAsync(
                        localizationService.GetMessageString("FinishWithProblems"),
                        string.Join("\n", errors)
                    );
                    return;
                }

                report = await Task.Run(() => pipeline.Process(errors, Report));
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
            catch (RunCancelledException)
            {
                logger.LogInfo("Run cancelled by user in a question.");
                await ShowSaveCancelledAsync();
                return;
            }

            if (preview != null && !await ConfirmAsync(preview, report))
            {
                logger.LogInfo("Save cancelled by user after preview.");
                await ShowSaveCancelledAsync();
                return;
            }

            var saveTask = services.GetRequiredService<SavePackages>();
            using (logger.MeasureTime("Final edits before saving"))
                saveTask.ChangedFiles = report
                    .Changes.Select(c => c.FilePath)
                    .Concat(pipeline.Operations.SelectMany(o => o.BeforeSave(report)))
                    .ToHashSet();
            Report(new RunProgress(RunStage.Saving));
            await SaveAsync(saveTask, errors);

            var reportPaths = WriteReports(report, saveTask, services, errors);
            var details =
                UnchangedText(saveTask.Unchanged) + ReportsText(reportPaths) + TimeText(report.WorkTime, saveTask.SaveTime);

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

        private async Task<bool> ConfirmAsync(IRunPreviewService preview, RunReport report)
        {
            using (logger.MeasureTime("Preview (waiting for the user)"))
                return await preview.ConfirmSaveAsync(report);
        }

        private const string ReportResource = "RunReport";

        private Task ShowSaveCancelledAsync() =>
            dialogService.ShowDefaultDialogAsync(
                localizationService.GetString(ReportResource, "SaveCancelledTitle"),
                localizationService.GetString(ReportResource, "SaveCancelledText")
            );

        private string UnchangedText(List<IExcelFile> files) =>
            files.Count == 0
                ? string.Empty
                : "\n\n"
                    + string.Format(
                        localizationService.GetString(ReportResource, "NotChanged"),
                        string.Join(", ", files.Select(f => f.FileName))
                    );

        private async Task SaveAsync(SavePackages save, HashSet<string> errors)
        {
            const string name = nameof(SavePackages);
            logger.LogInfo($"Start {name}");
            try
            {
                await save.Execute();
            }
            catch (Exception ex)
            {
                logger.LogError($"{name} failed: {ex}");
                save.Errors.Add($"[{name}] {ex.Message}");
            }
            errors.UnionWith(save.Errors);
            logger.LogInfo($"Finish {name}");
        }

        private List<string> WriteReports(
            RunReport report,
            SavePackages save,
            IServiceProvider services,
            HashSet<string> errors
        )
        {
            var writer = services.GetService<RunReportWriter>();
            if (writer == null)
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
                using (logger.MeasureTime("Write reports"))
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

        private string TimeText(TimeSpan work, TimeSpan save) =>
            "\n\n"
            + string.Format(
                localizationService.GetString(ReportResource, "TimeFinal"),
                localizationService.GetDuration(work + save),
                localizationService.GetDuration(save)
            );

        private string ReportsText(List<string> paths) =>
            paths.Count == 0
                ? string.Empty
                : "\n\n" + localizationService.GetString(ReportResource, "ReportSaved") + "\n" + string.Join("\n", paths);
    }
}
