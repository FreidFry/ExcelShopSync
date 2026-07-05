using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;
using Core.Interfaces.ViewModels;
using Core.Properties;
using System.Diagnostics;
using System.Globalization;
using Ui.Interfaces;
using Ui.ModelView;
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
        ILogger logger) : ViewModelBase, IMainViewModel
    {
        #region Commands

        private RelayCommand? _showDbManagerCommand;
        public RelayCommand ShowDbManagerCommand => _showDbManagerCommand ??= new(_ => mainWindowNavigation.ShowDatabaseViewer());

        private RelayCommand? _showAboutCommand;
        public RelayCommand ShowAboutCommand => _showAboutCommand ??= new(_ => mainWindowNavigation.ShowAbout());

        private RelayCommand? _showEditLoadFilesCommand;
        public RelayCommand ShowEditLoadFilesCommand => _showEditLoadFilesCommand ??= new(_ => mainWindowNavigation.ShowEditLoadFiles());

        private RelayCommand? _showSettingsCommand;
        public RelayCommand ShowSettingsCommand => _showSettingsCommand ??= new(_ => mainWindowNavigation.ShowSettings());
        private RelayCommand? _showGuideCommand;
        public RelayCommand ShowGuideCommand => _showGuideCommand ??= new(_ => GuideWindowOpen());

        private RelayCommand? _getTargetFilesCommand;
        public RelayCommand GetTargetFilesCommand => _getTargetFilesCommand ??= new(_ => GetTargetFiles());

        private RelayCommand? _getSourceFilesCommand;
        public RelayCommand GetSourceFilesCommand => _getSourceFilesCommand ??= new(_ => GetSourceFiles());

        private AsyncRelayCommands? _checkForUpdatesCommand;
        public AsyncRelayCommands CheckForUpdatesCommand => _checkForUpdatesCommand ??= new(async _ => await CheckForUpdates());

        private AsyncRelayCommands? _executeTasksCommand;
        public AsyncRelayCommands ExecuteTasksCommand => _executeTasksCommand ??= new(async _ => await ExecuteTasks());

        private RelayCommand? _checkBoxChanged;
        public RelayCommand CheckBoxChanged => _checkBoxChanged ??= new(param =>
        {
            if (param is not TaskToggleParameter toggle) return;
            CheckBoxChange(toggle.IsChecked, toggle.PropertyName);
        });

        #endregion

        #region Fields

        private int _activeExecutes;
        private string _increasePercentTextBox = string.Empty;
        private List<string> _tasksToRun = new();

        #endregion

        #region Properties

        private int ActiveExecutes { get; set; }
        public string IncreasePercentTextBox
        {
            get => _increasePercentTextBox;
            set
            {
                SetProperty(ref _increasePercentTextBox, value);
            }
        }
        public List<string> TasksToRun
        {
            get => _tasksToRun;
            set
            {
                SetProperty(ref _tasksToRun, value);
            }
        }

        #endregion

        #region Relay Commands

        private void GuideWindowOpen()
        {
            var psi = new ProcessStartInfo()
            {
                FileName = SelectGuidePage(),
                UseShellExecute = true
            };
            try
            {
                Process.Start(psi);
            }
            catch
            {
                dialogService.ShowDefaultDialogAsync("Error", "Cannot open guide page.");
                logger.LogError($"Guide files not found. (maybe moved or delete) exist status: {psi.FileName} {File.Exists(psi.FileName)}");
            }
        }
        public void GetTargetFiles()
        {
            fileManager.AddTargetPath();
        }
        public void GetSourceFiles()
        {
            fileManager.AddSourcePath();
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
                if (task.IsCompleted) break;
                if (showProgress)
                    if (owner != null) await window.ShowDialog(owner);
                    else window.Show();
                await Task.Delay(100);
            }
            if (!await task) return;

            var updater = updateManagerFactory.Create();
            if (await updater.CheckUpdateAsync(true)) return;
            if (updater.CheckVersion())
            {
                var title = localizationService.GetMessageString("UpdatesAvailableTitle");
                var msg = localizationService.GetMessageString("UpdatesAvailableText");
                var result = await dialogService.QuestionDialogAsync(title, msg);
                if (result) await updater.UpdateAppAsync();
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

            if (await updater.CheckUpdateAsync(false) && !updater.CheckVersion()) return;

            var titleYes = localizationService.GetMessageString("UpdatesAvailableTitle");
            var msgYes = localizationService.GetMessageString("UpdatesAvailableText");
            var result = await dialogService.QuestionDialogAsync(titleYes, msgYes);
            if (result) await updater.UpdateAppAsync();
        }

        private static string SelectGuidePage()
        {
            var language = Thread.CurrentThread.CurrentCulture.Name;
            const string fileName = "Guid";
            var fileDirectory = Path.Combine(Environment.CurrentDirectory, "Web");
            var path = Path.Combine(fileDirectory, $"{fileName}.{language}.html");
            var baseFile = Path.Combine(fileDirectory, $"{fileName}.html");

            return File.Exists(path) ? path : baseFile;
        }

        public void CheckBoxChange(bool? isChecked, string? propertyName)
        {
            if (string.IsNullOrEmpty(propertyName)) return;
            var settingsType = typeof(ProductProcessingOptions);
            var prop = settingsType.GetProperty(propertyName);
            TasksToRun.Add(propertyName);
            prop?.SetValue(null, isChecked);
            if (isChecked == true) ActiveExecutes++;
            else ActiveExecutes--;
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

                await ValidateDecimalTextBox();

                fileManager.InitializeAllFiles();
                await taskFactory.ExecuteOperations(TasksToRun);
                fileManager.ClearAfterComplete();
            }
            catch (Exception exception)
            {
                Console.WriteLine(exception);
                logger.LogError(exception.Message);
            }
            finally
            {
                if (decimal.TryParse(IncreasePercentTextBox, out var increasePercentage))
                    ProductProcessingOptions.priceIncreasePercentage = increasePercentage;
            }
        }

        private async Task ValidateDecimalTextBox()
        {
            if (!ProductProcessingOptions.ShouldIncreasePrices) return;
            switch (ProductProcessingOptions.priceIncreasePercentage)
            {
                case < 100:
                    ProductProcessingOptions.priceIncreasePercentage = ProductProcessingOptions.priceIncreasePercentage / 100 + 1;
                    break;
                case >= 200:
                    {
                        var title = localizationService.GetMessageString("Confirm");
                        var msg = localizationService.GetMessageString("ConfirmText");
                        var formatedText = string.Format(msg, ProductProcessingOptions.priceIncreasePercentage.ToString(CultureInfo.InvariantCulture));

                        var result = await dialogService.QuestionDialogAsync(title, formatedText, MyIcon.Question);
                        if (result) ProductProcessingOptions.priceIncreasePercentage = 1;
                        ProductProcessingOptions.priceIncreasePercentage /= 100;
                        break;
                    }
                default:
                    ProductProcessingOptions.priceIncreasePercentage /= 100;
                    break;
            }
        }
    }
}
