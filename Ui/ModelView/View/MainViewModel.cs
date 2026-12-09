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
        SessionStateStore sessionStore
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

        private int ActiveExecutes => TasksToRun.Count;
        public string IncreasePercentTextBox
        {
            get => _increasePercentTextBox;
            set { SetProperty(ref _increasePercentTextBox, value); }
        }
        public List<string> TasksToRun
        {
            get => _tasksToRun;
            set { SetProperty(ref _tasksToRun, value); }
        }

        #endregion

        #region Relay Commands

        public async Task GetTargetFilesAsync()
        {
            await fileManager.AddTargetPathAsync();
            FileNameExtensions.SetLastPath(TargetStatusKey, fileManager.TargetPaths);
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

        private async Task UpdateCheckAsync()
        {
#if RELEASE
            //if (!_appSettings.AutoCheckUpdate
            //    || _appSettings.LastUpdateCheck >= DateTime.Now.Date || !await checkConnectionFactory.Create().CheckGitHubConnection()) return;
#endif

            var updater = updateManagerFactory.Create();

            if (!await updater.CheckUpdateAsync(false) || !updater.CheckVersion())
                return;

            var titleYes = localizationService.GetMessageString("UpdatesAvailableTitle");
            var msgYes = localizationService.GetMessageString("UpdatesAvailableText");
            var result = await dialogService.QuestionDialogAsync(titleYes, msgYes);
            if (result)
                await updater.UpdateAppAsync();
        }

        public void CheckBoxChange(bool? isChecked, string? propertyName)
        {
            if (string.IsNullOrEmpty(propertyName) || !options.TrySetFlag(propertyName, isChecked == true))
                return;

            // Округление — параметр, а не отдельная задача.
            if (propertyName == nameof(ProductProcessingOptions.ShouldRoundPrices))
                return;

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
        }

        public async Task ExecuteTasks()
        {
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

                fileManager.InitializeAllFiles();
                await taskFactory.ExecuteOperations(TasksToRun);
                fileManager.ClearAfterComplete();
            }
            catch (Exception exception)
            {
                logger.LogError(exception.ToString());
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

            var text = IncreasePercentTextBox?.Trim().Replace(',', '.');
            if (
                !decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var input)
                || !ProductProcessingOptions.TryGetPriceMultiplier(input, out var multiplier)
            )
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
