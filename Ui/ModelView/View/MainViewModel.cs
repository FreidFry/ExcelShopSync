using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;
using Core.Interfaces.ViewModels;
using Core.Operations;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Ui.AppConfigs;
using Ui.Extensions;
using Ui.Interfaces;
using Ui.ModelView.Base;
using Ui.ModelView.Models.Tasks;

namespace Ui.ModelView.View
{
    public partial class MainViewModel(
        IFileManager fileManager,
        IOperationTaskFactory taskFactory,
        IMainWindowNavigation mainWindowNavigation,
        IUpdateManagerFactory updateManagerFactory,
        ILocalizationService localizationService,
        IDialogService dialogService,
        IGuideService guideService,
        ILogger logger,
        TaskList tasks,
        SessionStateStore sessionStore,
        IFileStorage fileStorage,
        IUnknownShopPrompt unknownShopPrompt,
        IPriceListPrompt priceListPrompt
    ) : ViewModelBase, IMainViewModel
    {
        #region Commands

        // Команды генерирует [ReactiveCommand]: метод Xxx (или XxxAsync) даёт свойство XxxCommand.

        [ReactiveCommand]
        private void ShowDbManager() => mainWindowNavigation.ShowDatabaseViewer();

        [ReactiveCommand]
        private void ShowAbout() => mainWindowNavigation.ShowAbout();

        [ReactiveCommand]
        private void ShowEditTargetFiles() => mainWindowNavigation.ShowEditLoadFiles(FileTagEnum.Target);

        [ReactiveCommand]
        private void ShowEditSourceFiles() => mainWindowNavigation.ShowEditLoadFiles(FileTagEnum.Source);

        [ReactiveCommand]
        private void ShowSettings() => mainWindowNavigation.ShowSettings();

        [ReactiveCommand]
        private void ShowGuide() => guideService.Open();

        #endregion

        #region Properties

        /// <summary>Список задач: что показать, что выбрано, можно ли запускать.</summary>
        public TaskList Tasks => tasks;

        private bool _isRunning;
        public bool IsRunning
        {
            get => _isRunning;
            private set
            {
                if (_isRunning == value)
                    return;
                this.RaiseAndSetIfChanged(ref _isRunning, value);
                this.RaisePropertyChanged(nameof(IsIdle));
            }
        }

        public bool IsIdle => !IsRunning;

        [Reactive]
        public partial string ProgressText { get; private set; } = string.Empty;

        [Reactive]
        public partial double ProgressValue { get; private set; }

        [Reactive]
        public partial bool IsProgressIndeterminate { get; private set; } = true;

        private CancellationTokenSource? _runCancellation;

        #endregion

        #region Relay Commands

        [ReactiveCommand]
        public async Task GetTargetFilesAsync()
        {
            var before = fileManager.TargetPaths.ToList();
            await fileManager.AddTargetPathAsync();
            FileNameExtensions.SetLastPath(TargetStatusKey, fileManager.TargetPaths);
            // Сразу говорим, если магазин файла не узнан, — а не после запуска, который ничего не изменит.
            await unknownShopPrompt.CheckPathsAsync([.. fileManager.TargetPaths.Except(before)]);
        }

        [ReactiveCommand]
        public async Task GetSourceFilesAsync()
        {
            await fileManager.AddSourcePathAsync();
            FileNameExtensions.SetLastPath(SourceStatusKey, fileManager.SourcePaths);
        }

        // Ключи подписей с именами файлов на карточках главного окна (StatusKey в разметке).
        private const string TargetStatusKey = "TargetLb";
        private const string SourceStatusKey = "SourceLb";

        public void RestoreSession()
        {
            var state = sessionStore.Load();
            Tasks.Restore(state);

            // Файлы, которые с тех пор удалили или переместили, просто пропускаем.
            RestorePaths(state.TargetPaths, fileManager.TargetPaths, TargetStatusKey);
            RestorePaths(state.SourcePaths, fileManager.SourcePaths, SourceStatusKey);
        }

        private static void RestorePaths(List<string> saved, List<string> current, string statusKey)
        {
            foreach (var path in saved.Where(File.Exists))
                if (!current.Contains(path))
                    current.Add(path);
            FileNameExtensions.SetLastPath(statusKey, current);
        }

        public void SaveSession()
        {
            var state = new SessionState
            {
                TargetPaths = [.. fileManager.TargetPaths],
                SourcePaths = [.. fileManager.SourcePaths],
            };
            Tasks.Save(state);
            sessionStore.Save(state);
        }

        [ReactiveCommand]
        public async Task CheckForUpdates()
        {
            var updater = updateManagerFactory.Create();
            if (!await updater.CheckUpdateAsync(true))
                return;
            if (updater.CheckVersion())
            {
                var title = localizationService.GetMessageString("UpdatesAvailableTitle");
                var msg = localizationService.GetMessageString("UpdatesAvailableText");
                var result = await dialogService.QuestionDialogAsync(title, msg);
                if (result)
                    await updater.UpdateAppAsync();
                return;
            }
            var titleNo = localizationService.GetMessageString("ThisVersionLatestTitle");
            var msgNo = localizationService.GetMessageString("ThisVersionLatestText");
            await dialogService.ShowDefaultDialogAsync(titleNo, msgNo);
        }
        #endregion

        [ReactiveCommand]
        public void StopRun() => _runCancellation?.Cancel();

        private void ShowProgress(RunProgress progress)
        {
            string R(string key) => localizationService.GetString("RunReport", key);

            if (progress.Stage != RunStage.Task)
            {
                IsProgressIndeterminate = true;
                ProgressText = progress.Stage switch
                {
                    RunStage.Loading => R("ProgressLoading"),
                    RunStage.Preparing => R("ProgressPreparing"),
                    RunStage.Report => R("ProgressReport"),
                    _ => R("ProgressSaving"),
                };
                return;
            }

            var label = Tasks.GetTitle(progress.TaskName ?? string.Empty);
            var text = string.Format(R("ProgressTask"), label, progress.TaskIndex, progress.TaskCount);
            if (progress.RowCount > 0)
                text += " — " + string.Format(R("ProgressRows"), progress.Row, progress.RowCount);
            ProgressText = text;

            // Доля: завершённые задачи плюс пройденная часть текущего листа.
            var part = progress.RowCount > 0 ? (double)progress.Row / progress.RowCount : 0;
            IsProgressIndeterminate = false;
            ProgressValue = progress.TaskCount > 0 ? (progress.TaskIndex - 1 + part) / progress.TaskCount * 100 : 0;
        }

        [ReactiveCommand]
        public async Task ExecuteTasks()
        {
            if (IsRunning)
                return;

            if (Tasks.Effective.Count == 0)
            {
                var message = localizationService.GetString("MainWindow", "NoSetExecute_");
                var title = localizationService.GetString("MainWindow", "NoSetExecuteTitle_");
                await dialogService.ShowDefaultDialogAsync(title, message, MyIcon.Error);
                return;
            }

            // Наценка берёт цены из самого файла, остальным задачам нужен источник.
            var missing =
                fileManager.TargetPaths.Count == 0 ? "NoTargetFiles"
                : fileManager.SourcePaths.Count == 0 && Tasks.Effective.Any(id => id != OperationIds.IncreasePrices)
                    ? "NoSourceFiles"
                : null;
            if (missing != null)
            {
                await dialogService.ShowDefaultDialogAsync(
                    localizationService.GetErrorString("NoFilesTitle"),
                    localizationService.GetErrorString(missing),
                    MyIcon.Warning
                );
                return;
            }

            if (!await Tasks.PrepareRunAsync())
                return;

            SaveSession();
            // Ошибки не ловим: их покажет и запишет в лог общий обработчик команд (App.HandleCommandError).
            await RunAsync();
        }

        private async Task RunAsync()
        {
            using var cancellation = new CancellationTokenSource();
            _runCancellation = cancellation;
            IsRunning = true;
            var progress = new Progress<RunProgress>(ShowProgress);
            ShowProgress(new RunProgress(RunStage.Loading));
            try
            {
                // Загрузка файлов и прайсов тоже вне UI-потока и тоже останавливается.
                await OpenFilesAsync();
                // Файлы могли выбрать в прошлой сессии, до появления шаблона. Если шаблон создали сейчас,
                // файлы уже открыты со старым определением магазина — открываем их заново.
                if (await unknownShopPrompt.CheckFilesAsync(fileStorage.Target))
                {
                    fileManager.ClearAfterComplete();
                    await OpenFilesAsync();
                }
                // До чтения товаров: от магазина зависит, какие колонки источника читать.
                if (!await unknownShopPrompt.ChooseShopsAsync(fileStorage.Target, fileStorage.Source))
                {
                    logger.LogInfo("Run cancelled by user while choosing shops.");
                    return;
                }
                if (!await priceListPrompt.CheckAsync(fileStorage.Source))
                {
                    logger.LogInfo("Run cancelled by user while checking price lists.");
                    return;
                }
                await Task.Run(() =>
                {
                    using var context = Business.Extensions.RunContext.Begin(cancellation.Token);
                    fileManager.LoadProducts();
                });
                await taskFactory.ExecuteOperations(Tasks.Effective, progress, cancellation.Token);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                logger.LogInfo("Run stopped by user while loading files.");
                await dialogService.ShowDefaultDialogAsync(
                    localizationService.GetString("RunReport", "RunStoppedTitle"),
                    localizationService.GetString("RunReport", "RunStoppedText")
                );
            }
            finally
            {
                // Раньше при ошибке файлы оставались загруженными и следующий запуск
                // добавлял их ещё раз.
                fileManager.ClearAfterComplete();
                _runCancellation = null;
                IsRunning = false;
                ProgressText = string.Empty;
                ProgressValue = 0;
            }

            Task OpenFilesAsync() =>
                Task.Run(() =>
                {
                    using var context = Business.Extensions.RunContext.Begin(cancellation.Token);
                    fileManager.OpenFiles();
                });
        }
    }
}
