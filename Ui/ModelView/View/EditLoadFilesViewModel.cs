using System.Collections.ObjectModel;
using Business.Extensions;
using Business.Services.Interfaces;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Storage;
using Core.Interfaces.ViewModels;
using Ui.Events;
using Ui.Extensions;
using Ui.ModelView.Base;
using Ui.ModelView.Models.EditLoadFiles;

namespace Ui.ModelView.View
{
    public class EditLoadFilesViewModel : ViewModelBase, IEditLoadFilesModel
    {
        #region Dependency Injections

        private readonly IFileManager _fileManager;
        private readonly IFileProvider _fileProvider;
        private readonly IExcelFileFactory _excelFileFactory;
        private readonly ILocalizationService _localizationService;
        private readonly IDialogService _dialogService;
        private readonly IExcelService _excelService;

        #endregion

        public EditLoadFilesViewModel(
            IFileManager fileManager,
            IFileProvider fileProvider,
            IExcelFileFactory fileFactory,
            ILocalizationService localizationService,
            IDialogService dialogService,
            IExcelService excelService
        )
        {
            _fileManager = fileManager;
            _fileProvider = fileProvider;
            _excelFileFactory = fileFactory;
            _localizationService = localizationService;
            _dialogService = dialogService;
            _excelService = excelService;

            #region Initialize Commands

            ApplyAsyncCommand = new AsyncRelayCommands(async _ => await ApplyAsync());
            ShowInfoCommand = new AsyncRelayCommands(async path =>
            {
                if (path is not string filePath)
                    return;
                await ShowInfoFromPath(filePath);
            });
            AddFileCommand = new AsyncRelayCommands(async e =>
            {
                if (e is not FileTagEnum tag)
                    return;
                await AddFile(tag);
            });
            RemoveFileCommand = new AsyncRelayCommands(async e =>
            {
                if (e is not FileTagEnum tag)
                    return;
                await RemoveFile(tag);
            });
            CancelCommand = new AsyncRelayCommands(async _ => await Cancel());

            #endregion

            LoadFiles(TargetFiles, _fileManager.TargetPaths, ShowInfoCommand);
            LoadFiles(SourceFiles, _fileManager.SourcePaths, ShowInfoCommand);
        }

        #region Fields

        public ObservableCollection<ExcelFileItem> TargetFiles { get; } = [];
        public ObservableCollection<ExcelFileItem> SourceFiles { get; } = [];

        #endregion

        #region Initialize

        private static void LoadFiles(
            ObservableCollection<ExcelFileItem> observableCollection,
            IEnumerable<string> list,
            AsyncRelayCommands showInfoCommand
        )
        {
            foreach (var filePath in list)
            {
                var item = new ExcelFileItem(filePath);
                item.ShowInfoCommand = showInfoCommand;
                observableCollection.Add(item);
            }
        }

        #endregion

        #region Relay Commands

        public AsyncRelayCommands ApplyAsyncCommand { get; }

        public async Task ApplyAsync()
        {
            var targetList = TargetFiles.Select(i => i.FilePath).ToList();
            var sourceList = SourceFiles.Select(i => i.FilePath).ToList();
            UpdateTextBlockEvents.UpdateText("TargetLb", string.Empty);
            UpdateTextBlockEvents.UpdateText("SourceLb", string.Empty);

            _fileManager.TargetPaths.Clear();
            if (targetList.Count > 0)
            {
                _fileManager.TargetPaths.AddRange(targetList);
                FileNameExtensions.SetLastPath("TargetLb", targetList);
            }
            _fileManager.SourcePaths.Clear();
            if (sourceList.Count > 0)
            {
                _fileManager.SourcePaths.AddRange(sourceList);
                FileNameExtensions.SetLastPath("SourceLb", sourceList);
            }
        }

        public AsyncRelayCommands ShowInfoCommand { get; }

        public async Task ShowInfoFromPath(string excelFilePath)
        {
            var file = _excelFileFactory.Create(excelFilePath);
            await _excelService.ShowFileDetails(file);
        }

        public AsyncRelayCommands AddFileCommand { get; }

        public async Task AddFile(FileTagEnum tag)
        {
            switch (tag)
            {
                case FileTagEnum.Target:
                    await AddItems(TargetFiles);
                    break;
                case FileTagEnum.Source:
                    await AddItems(SourceFiles);
                    break;
            }
        }

        public AsyncRelayCommands RemoveFileCommand { get; }

        public async Task RemoveFile(FileTagEnum tag)
        {
            var message = _localizationService.GetString("EditLoadFilesWindow", "DeleteWarning_");
            var title = _localizationService.GetString(
                "EditLoadFilesWindow",
                "DeleteWarningTitle_"
            );
            var remove = !await _dialogService.QuestionDialogAsync(title, message, MyIcon.Warning);
            if (remove)
                return;
            switch (tag)
            {
                case FileTagEnum.Target:
                    await RemoveItems(TargetFiles);
                    break;
                case FileTagEnum.Source:
                    await RemoveItems(SourceFiles);
                    break;
            }
        }

        public AsyncRelayCommands CancelCommand { get; }

        public async Task Cancel()
        {
            var message = _localizationService.GetString("EditLoadFilesWindow", "CloseWarning_");
            var title = _localizationService.GetString("EditLoadFilesWindow", "CloseWarningTitle_");
            await _dialogService.QuestionDialogAsync(title, message, MyIcon.Warning);
        }

        #endregion

        private async Task AddItems(ObservableCollection<ExcelFileItem> items)
        {
            var sources = await _fileProvider.PickExcelFilePaths();
            if (sources.IsNullOrEmpty())
                return;
            foreach (var file in sources.Where(file => items.All(item => item.FilePath != file)))
                // Без команды кнопка «Подробнее» у только что добавленного файла не работала.
                items.Add(new ExcelFileItem(file) { ShowInfoCommand = ShowInfoCommand });
        }

        private static async Task RemoveItems(ObservableCollection<ExcelFileItem> items)
        {
            var remove = items.Where(i => i.IsSelectedToRemove).ToList();
            foreach (var file in remove)
                items.Remove(file);
        }
    }
}
