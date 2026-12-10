using System.Collections.ObjectModel;
using System.Windows.Input;
using Business.Extensions;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Storage;
using Core.Interfaces.ViewModels;
using ReactiveUI.SourceGenerators;
using Ui.Events;
using Ui.Extensions;
using Ui.Interfaces;
using Ui.ModelView.Base;
using Ui.ModelView.Models.EditLoadFiles;

namespace Ui.ModelView.View
{
    public partial class EditLoadFilesViewModel : ViewModelBase, IEditLoadFilesModel
    {
        #region Dependency Injections

        private readonly IFileManager _fileManager;
        private readonly IFileProvider _fileProvider;
        private readonly ILocalizationService _localizationService;
        private readonly IDialogService _dialogService;
        private readonly IFileDetailsService _fileDetailsService;

        #endregion

        public EditLoadFilesViewModel(
            IFileManager fileManager,
            IFileProvider fileProvider,
            ILocalizationService localizationService,
            IDialogService dialogService,
            IFileDetailsService fileDetailsService
        )
        {
            _fileManager = fileManager;
            _fileProvider = fileProvider;
            _localizationService = localizationService;
            _dialogService = dialogService;
            _fileDetailsService = fileDetailsService;

            LoadFiles(TargetFiles, _fileManager.TargetPaths, ShowInfoFromPathCommand);
            LoadFiles(SourceFiles, _fileManager.SourcePaths, ShowInfoFromPathCommand);
        }

        #region Fields

        public ObservableCollection<ExcelFileItem> TargetFiles { get; } = [];
        public ObservableCollection<ExcelFileItem> SourceFiles { get; } = [];

        #endregion

        #region Initialize

        private static void LoadFiles(
            ObservableCollection<ExcelFileItem> observableCollection,
            IEnumerable<string> list,
            ICommand showInfoCommand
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

        [ReactiveCommand]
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

        [ReactiveCommand]
        public Task ShowInfoFromPath(string excelFilePath) => _fileDetailsService.ShowAsync(excelFilePath);

        [ReactiveCommand]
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

        [ReactiveCommand]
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

        [ReactiveCommand]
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
                items.Add(new ExcelFileItem(file) { ShowInfoCommand = ShowInfoFromPathCommand });
        }

        private static async Task RemoveItems(ObservableCollection<ExcelFileItem> items)
        {
            var remove = items.Where(i => i.IsSelectedToRemove).ToList();
            foreach (var file in remove)
                items.Remove(file);
        }
    }
}
