using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Core.Enums;
using Core.Helpers;
using Core.Interfaces.Common;
using Core.Interfaces.ViewModels;
using Ui.Interfaces;
using Ui.ModelView.Base;
using Ui.Windows;

namespace Ui.ModelView.View
{
    public class SettingViewModel(
        IConfigurationManager configurationManager,
        ILogger logger,
        IWindowPresenter windowPresenter,
        IStorageProvider? storageProvider = null
    ) : ViewModelBase, ISettingViewModel
    {
        private readonly IAppSettings _newSettings = configurationManager.Load();
        private IStorageProvider? _storageProvider = storageProvider;

        public void SetStorageProvider(IStorageProvider storageProvider)
        {
            _storageProvider ??= storageProvider;
        }

        #region Properties

        public bool CreateNewFileWhileSave
        {
            get => _newSettings.CreateNewFileWhileSave;
            set
            {
                if (_newSettings.CreateNewFileWhileSave == value)
                    return;
                _newSettings.CreateNewFileWhileSave = value;
                OnPropertyChanged(nameof(CreateNewFileWhileSave));
            }
        }

        public ThemeVariant ThemeVariant
        {
            get => _newSettings.ThemeVariant;
            set
            {
                if (_newSettings.ThemeVariant == value)
                    return;
                _newSettings.ThemeVariant = value;
                OnPropertyChanged(nameof(ThemeVariant));
            }
        }

        /// <summary>Индекс темы для списка в окне: 0 — как в системе, 1 — светлая, 2 — тёмная.</summary>
        public int SelectedThemeIndex
        {
            get =>
                ThemeVariant?.Key?.ToString() switch
                {
                    nameof(ThemeVariant.Light) => 1,
                    nameof(ThemeVariant.Dark) => 2,
                    _ => 0,
                };
            set
            {
                ThemeVariant = value switch
                {
                    1 => ThemeVariant.Light,
                    2 => ThemeVariant.Dark,
                    _ => ThemeVariant.Default,
                };
                OnPropertyChanged(nameof(SelectedThemeIndex));
            }
        }

        public bool AutoCheckUpdate
        {
            get => _newSettings.AutoCheckUpdate;
            set
            {
                if (_newSettings.AutoCheckUpdate == value)
                    return;
                _newSettings.AutoCheckUpdate = value;
                OnPropertyChanged(nameof(AutoCheckUpdate));
            }
        }

        public LanguaguesEnum.SupportedLanguagues[] Languages { get; } =
            EnumHelper.GetEnums<LanguaguesEnum.SupportedLanguagues>();

        public LanguaguesEnum.SupportedLanguagues SelectedLanguage
        {
            get => _newSettings.Language;
            set
            {
                if (_newSettings.Language == value)
                    return;
                _newSettings.Language = value;
                OnPropertyChanged(nameof(SelectedLanguage));
            }
        }

        public string DataBasePath
        {
            get => _newSettings.DataBasePath;
            set
            {
                if (_newSettings.DataBasePath == value)
                    return;
                _newSettings.DataBasePath = value;
                OnPropertyChanged(nameof(DataBasePath));
            }
        }

        #endregion

        #region Relay Commands

        private AsyncRelayCommands? _selectDataBasePathCommand;
        public AsyncRelayCommands SelectDataBasePathCommand =>
            _selectDataBasePathCommand ??= new(async _ => await SelectDataBasePathAsync());

        private AsyncRelayCommands? _openShopManagerCommand;
        public AsyncRelayCommands OpenShopManagerCommand =>
            _openShopManagerCommand ??= new(async _ => await OpenShopManagerAsync());

        private AsyncRelayCommands? _applyCommand;
        public AsyncRelayCommands ApplyCommand =>
            _applyCommand ??= new(async _ => await ApplyAsync());

        private RelayCommand? _checkBoxChanged;
        public RelayCommand CheckBoxChanged =>
            _checkBoxChanged ??= new(param =>
            {
                if (param is not TaskToggleParameter toggle)
                    return;
                ApplySettingToggle(toggle.IsChecked, toggle.PropertyName);
            });

        #endregion

        #region Methods

        private async Task SelectDataBasePathAsync()
        {
            if (_storageProvider == null)
            {
                logger.LogError("StorageProvider is not set in SettingViewModel.");
                return;
            }

            var options = new FolderPickerOpenOptions
            {
                Title = "Select a Folder",
                AllowMultiple = false,
            };

            var folders = await _storageProvider.OpenFolderPickerAsync(options);

            if (folders.Count > 0)
            {
                DataBasePath = folders[0].Path.LocalPath;
            }
        }

        private async Task OpenShopManagerAsync()
        {
            var shopManagerWindow = windowPresenter.Create<ShopManagerWindow>();
            await windowPresenter.ShowDialogAsync(shopManagerWindow);
        }

        private async Task ApplyAsync()
        {
            configurationManager.SaveSettings(_newSettings);
        }

        private void ApplySettingToggle(bool? isChecked, string? propertyName)
        {
            if (string.IsNullOrEmpty(propertyName) || isChecked is null)
                return;

            switch (propertyName)
            {
                case nameof(CreateNewFileWhileSave):
                    CreateNewFileWhileSave = isChecked.Value;
                    break;
                case nameof(AutoCheckUpdate):
                    AutoCheckUpdate = isChecked.Value;
                    break;
            }
        }

        #endregion
    }
}
