using System.Diagnostics;
using System.Globalization;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;
using Core.Interfaces.ViewModels;
using Core.Properties;
using Ui.AppConfigs;
using Ui.Extensions;
using Ui.Interfaces;
using Ui.ModelView.Base;
using Ui.Windows;

namespace Ui.ModelView.View
{
    public class MainViewModel(
        IFileManager fileManager,
        IOperationTaskFactory taskFactory,
        IMainWindowNavigation mainWindowNavigation,
        IWindowPresenter windowPresenter,
        IUpdateManagerFactory updateManagerFactory,
        ILocalizationService localizationService,
        IDialogService dialogService,
        IGuideService guideService,
        ILogger logger,
        ProductProcessingOptions options,
        SessionStateStore sessionStore,
        IFileStorage fileStorage,
        IUnknownShopPrompt unknownShopPrompt
    ) : ViewModelBase, IMainViewModel
    {
        #region Commands

        private RelayCommand? _showDbManagerCommand;
        public RelayCommand ShowDbManagerCommand =>
            _showDbManagerCommand ??= new(_ => mainWindowNavigation.ShowDatabaseViewer());

        private RelayCommand? _showAboutCommand;
        public RelayCommand ShowAboutCommand =>
            _showAboutCommand ??= new(_ => mainWindowNavigation.ShowAbout());

        private RelayCommand? _showEditLoadFilesCommand;
        public RelayCommand ShowEditLoadFilesCommand =>
            _showEditLoadFilesCommand ??= new(_ => mainWindowNavigation.ShowEditLoadFiles());

        private RelayCommand? _showSettingsCommand;
        public RelayCommand ShowSettingsCommand =>
            _showSettingsCommand ??= new(_ => mainWindowNavigation.ShowSettings());
        private RelayCommand? _showGuideCommand;
        public RelayCommand ShowGuideCommand => _showGuideCommand ??= new(_ => guideService.Open());

        private AsyncRelayCommands? _getTargetFilesCommand;
        public AsyncRelayCommands GetTargetFilesCommand =>
            _getTargetFilesCommand ??= new(async _ => await GetTargetFilesAsync());

        private AsyncRelayCommands? _getSourceFilesCommand;
        public AsyncRelayCommands GetSourceFilesCommand =>
            _getSourceFilesCommand ??= new(async _ => await GetSourceFilesAsync());

        private AsyncRelayCommands? _checkForUpdatesCommand;
        public AsyncRelayCommands CheckForUpdatesCommand =>
            _checkForUpdatesCommand ??= new(async _ => await CheckForUpdates());

        private AsyncRelayCommands? _executeTasksCommand;
        public AsyncRelayCommands ExecuteTasksCommand =>
            _executeTasksCommand ??= new(async _ => await ExecuteTasks());

        private RelayCommand? _stopCommand;
        public RelayCommand StopCommand => _stopCommand ??= new(_ => StopRun());

        private RelayCommand? _checkBoxChanged;
        public RelayCommand CheckBoxChanged =>
            _checkBoxChanged ??= new(param =>
            {
                if (param is not TaskToggleParameter toggle)
                    return;
                CheckBoxChange(toggle.IsChecked, toggle.PropertyName);
            });

        #endregion

        #region Fields

        private string _increasePercentTextBox = string.Empty;
        private List<string> _tasksToRun = [];

        #endregion

        #region Properties

        private int ActiveExecutes => EffectiveTasks.Count;

        /// <summary>
        /// Задачи-подпункты и их основная задача: подпункт выполняется, только пока основная
        /// включена, но его выбор запоминается и при выключенной основной.
        /// </summary>
        private static readonly Dictionary<string, string> SubTaskParents = new()
        {
            [nameof(ProductProcessingOptions.ShouldZeroMissingStock)] =
                nameof(ProductProcessingOptions.ShouldFindMissingProducts),
        };

        /// <summary>Задачи, которые реально запустятся: без подпунктов выключенных задач.</summary>
        public List<string> EffectiveTasks =>
            [.. TasksToRun.Where(t => !SubTaskParents.TryGetValue(t, out var parent) || TasksToRun.Contains(parent))];

        private string? _priceSummary;
        /// <summary>Сводка подпунктов «Перенести цены» для строки задачи.</summary>
        public string? PriceSummary
        {
            get => _priceSummary;
            private set => SetProperty(ref _priceSummary, value);
        }

        private string? _markupSummary;
        /// <summary>Сводка подпунктов наценки: «+10% · округление».</summary>
        public string? MarkupSummary
        {
            get => _markupSummary;
            private set => SetProperty(ref _markupSummary, value);
        }

        private string? _missingSummary;
        /// <summary>Сводка подпунктов «Найти отсутствующие».</summary>
        public string? MissingSummary
        {
            get => _missingSummary;
            private set => SetProperty(ref _missingSummary, value);
        }
        public string IncreasePercentTextBox
        {
            get => _increasePercentTextBox;
            set
            {
                if (SetProperty(ref _increasePercentTextBox, value))
                    UpdatePercentState();
            }
        }

        private bool _isRunning;
        public bool IsRunning
        {
            get => _isRunning;
            private set
            {
                if (SetProperty(ref _isRunning, value))
                {
                    OnPropertyChanged(nameof(IsIdle));
                    OnPropertyChanged(nameof(CanRun));
                }
            }
        }

        public bool IsIdle => !IsRunning;

        /// <summary>Можно ли нажать «Выполнить»: не идёт запуск и процент наценки корректен.</summary>
        public bool CanRun => !IsRunning && !IsPercentInvalid;

        private bool _isPercentInvalid;
        public bool IsPercentInvalid
        {
            get => _isPercentInvalid;
            private set
            {
                if (SetProperty(ref _isPercentInvalid, value))
                    OnPropertyChanged(nameof(CanRun));
            }
        }

        private string? _percentErrorText;
        public string? PercentErrorText
        {
            get => _percentErrorText;
            private set => SetProperty(ref _percentErrorText, value);
        }

        private string _progressText = string.Empty;
        public string ProgressText
        {
            get => _progressText;
            private set => SetProperty(ref _progressText, value);
        }

        private double _progressValue;
        public double ProgressValue
        {
            get => _progressValue;
            private set => SetProperty(ref _progressValue, value);
        }

        private bool _isProgressIndeterminate = true;
        public bool IsProgressIndeterminate
        {
            get => _isProgressIndeterminate;
            private set => SetProperty(ref _isProgressIndeterminate, value);
        }

        private CancellationTokenSource? _runCancellation;
        public List<string> TasksToRun
        {
            get => _tasksToRun;
            set { SetProperty(ref _tasksToRun, value); }
        }

        #endregion

        #region Relay Commands

        public async Task GetTargetFilesAsync()
        {
            var before = fileManager.TargetPaths.ToList();
            await fileManager.AddTargetPathAsync();
            FileNameExtensions.SetLastPath(TargetStatusKey, fileManager.TargetPaths);
            // Сразу говорим, если магазин файла не узнан, — а не после запуска, который ничего не изменит.
            await unknownShopPrompt.CheckPathsAsync([.. fileManager.TargetPaths.Except(before)]);
        }

        public async Task GetSourceFilesAsync()
        {
            await fileManager.AddSourcePathAsync();
            FileNameExtensions.SetLastPath(SourceStatusKey, fileManager.SourcePaths);
        }

        // Ключи подписей с именами файлов на карточках главного окна (StatusKey в разметке).
        private const string TargetStatusKey = "TargetLb";
        private const string SourceStatusKey = "SourceLb";

        public IReadOnlyCollection<string> RestoreSession()
        {
            var state = sessionStore.Load();

            foreach (var task in state.Tasks.Distinct())
                CheckBoxChange(true, task);

            if (state.IncreasePercent != null)
                IncreasePercentTextBox = state.IncreasePercent;

            // Файлы, которые с тех пор удалили или переместили, просто пропускаем.
            RestorePaths(state.TargetPaths, fileManager.TargetPaths, TargetStatusKey);
            RestorePaths(state.SourcePaths, fileManager.SourcePaths, SourceStatusKey);

            List<string> selected = [.. TasksToRun];
            if (options.ShouldRoundPrices)
                selected.Add(nameof(ProductProcessingOptions.ShouldRoundPrices));
            return selected;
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
            var tasks = new List<string>(TasksToRun);
            if (options.ShouldRoundPrices)
                tasks.Add(nameof(ProductProcessingOptions.ShouldRoundPrices));

            sessionStore.Save(
                new SessionState
                {
                    Tasks = tasks,
                    IncreasePercent = IncreasePercentTextBox,
                    TargetPaths = [.. fileManager.TargetPaths],
                    SourcePaths = [.. fileManager.SourcePaths],
                }
            );
        }

        public async Task CheckForUpdates()
        {
            var process = true;
            var showProgress = false;

            var window = windowPresenter.Create<CheckConnectionWindow>();
            window.CancelToken += (_, _) => process = false;
            await Task.Delay(1000);
            var task = window.CheckGitHubConnection(window.TimerBlock, window.ProgressBar);
            var owner = windowPresenter.GetActiveWindow();
            await Task.Delay(1000);
            while (process)
            {
                if (task.IsCompleted)
                    break;
                if (showProgress)
                    if (owner != null)
                        await window.ShowDialog(owner);
                    else
                        window.Show();
                await Task.Delay(100);
            }
            if (!await task)
                return;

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

        public void CheckBoxChange(bool? isChecked, string? propertyName)
        {
            if (string.IsNullOrEmpty(propertyName) || !options.TrySetFlag(propertyName, isChecked == true))
                return;

            // Округление — параметр, а не отдельная задача.
            if (propertyName == nameof(ProductProcessingOptions.ShouldRoundPrices))
            {
                UpdateSummaries();
                return;
            }

            // Раньше имя добавлялось и при снятии флажка: задача запускалась, хотя была
            // выключена, а повторное включение запускало её дважды (двойная наценка).
            if (isChecked == true)
            {
                if (!TasksToRun.Contains(propertyName))
                    TasksToRun.Add(propertyName);
            }
            else
            {
                TasksToRun.Remove(propertyName);
            }

            UpdatePercentState();
        }

        /// <summary>
        /// Разбирает процент наценки: «10» и «110» означают +10%, «250» — +150% и т.д.
        /// </summary>
        public static bool TryParsePercent(string? text, out decimal input, out decimal multiplier)
        {
            multiplier = 1;
            return decimal.TryParse(
                    text?.Trim().Replace(',', '.'),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out input
                ) && ProductProcessingOptions.TryGetPriceMultiplier(input, out multiplier);
        }

        // Ошибку показываем, только когда наценка выбрана: пустое поле без неё — норма.
        private void UpdatePercentState()
        {
            var invalid = options.ShouldIncreasePrices && !TryParsePercent(IncreasePercentTextBox, out _, out _);
            IsPercentInvalid = invalid;
            PercentErrorText = invalid
                ? string.Format(localizationService?.GetErrorString("InvalidPercentText") ?? "{0}", IncreasePercentTextBox)
                : null;
            UpdateSummaries();
        }

        // Сводки показываются справа от задачи и меняют вид её флажка (см. CheckBoxTaskRowControl).
        private void UpdateSummaries()
        {
            string L(string key) => localizationService?.GetString("MainWindow", key) ?? key;
            var rounded = options.ShouldRoundPrices ? L("SummaryRounded") : null;

            PriceSummary = rounded;

            string? percent = null;
            if (TryParsePercent(IncreasePercentTextBox, out _, out var multiplier))
                percent = "+" + ((multiplier - 1) * 100).ToString("0.##", CultureInfo.CurrentCulture) + "%";
            MarkupSummary = Join(percent, rounded);

            MissingSummary = TasksToRun.Contains(nameof(ProductProcessingOptions.ShouldZeroMissingStock))
                ? L("SummaryOutOfStock")
                : null;
        }

        private static string? Join(params string?[] parts)
        {
            var text = string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));
            return text.Length == 0 ? null : text;
        }

        public void StopRun() => _runCancellation?.Cancel();

        private static readonly Dictionary<string, string> TaskLabelKeys = new()
        {
            [nameof(ProductProcessingOptions.ShouldSyncPrices)] = "SyncPrice",
            [nameof(ProductProcessingOptions.ShouldIncreasePrices)] = "IncreasePricePercent",
            [nameof(ProductProcessingOptions.ShouldSyncAvailability)] = "SyncAvailability",
            [nameof(ProductProcessingOptions.ShouldSyncQuantities)] = "SyncQuantity",
            [nameof(ProductProcessingOptions.ShouldSyncDiscounts)] = "SyncDiscount",
            [nameof(ProductProcessingOptions.ShouldSyncDiscountDate)] = "DiscountDate",
            [nameof(ProductProcessingOptions.ShouldFindMissingProducts)] = "FindMissing",
            [nameof(ProductProcessingOptions.ShouldZeroMissingStock)] = "ZeroMissingStock",
        };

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

            var label = progress.TaskName != null && TaskLabelKeys.TryGetValue(progress.TaskName, out var key)
                ? localizationService.GetString("MainWindow", key)
                : progress.TaskName ?? string.Empty;
            var text = string.Format(R("ProgressTask"), label, progress.TaskIndex, progress.TaskCount);
            if (progress.RowCount > 0)
                text += " — " + string.Format(R("ProgressRows"), progress.Row, progress.RowCount);
            ProgressText = text;

            // Доля: завершённые задачи плюс пройденная часть текущего листа.
            var part = progress.RowCount > 0 ? (double)progress.Row / progress.RowCount : 0;
            IsProgressIndeterminate = false;
            ProgressValue = progress.TaskCount > 0 ? (progress.TaskIndex - 1 + part) / progress.TaskCount * 100 : 0;
        }

        public async Task ExecuteTasks()
        {
            if (IsRunning)
                return;

            try
            {
                if (!taskFactory.HasCheckedCheckbox(ActiveExecutes))
                {
                    var message = localizationService.GetString("MainWindow", "NoSetExecute_");
                    var title = localizationService.GetString("MainWindow", "NoSetExecuteTitle_");
                    await dialogService.ShowDefaultDialogAsync(title, message, MyIcon.Error);
                    return;
                }

                if (!await PreparePriceIncreaseAsync())
                    return;

                SaveSession();
                await RunAsync();
            }
            catch (Exception exception)
            {
                logger.LogError(exception.ToString());
            }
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
                await Task.Run(() =>
                {
                    using var context = Business.Extensions.RunContext.Begin(cancellation.Token);
                    fileManager.InitializeAllFiles();
                });
                // Файлы могли выбрать в прошлой сессии, до появления шаблона. Если шаблон создали сейчас,
                // файлы уже открыты со старым определением магазина — запуск надо повторить.
                if (await unknownShopPrompt.CheckFilesAsync(fileStorage.Target))
                    return;
                await taskFactory.ExecuteOperations(EffectiveTasks, progress, cancellation.Token);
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
        }

        /// <summary>
        /// Считает множитель наценки из поля ввода до запуска (раньше значение бралось
        /// только после первого запуска, и первый запуск цену не менял).
        /// </summary>
        private async Task<bool> PreparePriceIncreaseAsync()
        {
            options.PriceIncreaseMultiplier = 1;
            if (!options.ShouldIncreasePrices)
                return true;

            if (!TryParsePercent(IncreasePercentTextBox, out var input, out var multiplier))
            {
                var title = localizationService.GetErrorString("InvalidPercent");
                var msg = string.Format(localizationService.GetErrorString("InvalidPercentText"), IncreasePercentTextBox);
                await dialogService.ShowDefaultDialogAsync(title, msg, MyIcon.Error);
                return false;
            }

            if (input > ProductProcessingOptions.ConfirmIncreaseAbove)
            {
                var title = localizationService.GetMessageString("Confirm");
                var msg = string.Format(
                    localizationService.GetMessageString("ConfirmText"),
                    input.ToString(CultureInfo.InvariantCulture)
                );
                // Раньше «Да» превращало наценку в ×0.01, то есть цены падали в 100 раз.
                if (!await dialogService.QuestionDialogAsync(title, msg, MyIcon.Question))
                    return false;
            }

            options.PriceIncreaseMultiplier = multiplier;
            return true;
        }
    }
}
