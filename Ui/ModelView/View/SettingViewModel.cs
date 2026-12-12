using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Core.Enums;
using Core.Exceptions;
using Core.Helpers;
using Core.Interfaces.Common;
using Core.Interfaces.ViewModels;
using Localization;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Ui.Interfaces;
using Ui.ModelView.Base;
using Ui.Windows;

namespace Ui.ModelView.View
{
    public partial class SettingViewModel(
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
                this.RaisePropertyChanged(nameof(CreateNewFileWhileSave));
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
                this.RaisePropertyChanged(nameof(ThemeVariant));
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
                this.RaisePropertyChanged(nameof(SelectedThemeIndex));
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
                this.RaisePropertyChanged(nameof(AutoCheckUpdate));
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
                this.RaisePropertyChanged(nameof(SelectedLanguage));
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
                this.RaisePropertyChanged(nameof(DataBasePath));
            }
        }

        #endregion

        #region Relay Commands

        [ReactiveCommand]
        private void ToggleSetting(TaskToggleParameter? toggle)
        {
            if (toggle != null)
                ApplySettingToggle(toggle.IsChecked, toggle.PropertyName);
        }

        #endregion

        #region Methods

        [ReactiveCommand]
        private async Task SelectDataBasePathAsync()
        {
            if (_storageProvider == null)
            {
                logger.LogError("StorageProvider is not set in SettingViewModel.");
                return;
            }

            var options = new FolderPickerOpenOptions
            {
                Title = Loc.Instance["MessagesBox.PickFolderTitle"],
                AllowMultiple = false,
            };

            var folders = await _storageProvider.OpenFolderPickerAsync(options);

            if (folders.Count > 0)
            {
                DataBasePath = folders[0].Path.LocalPath;
            }
        }

        [ReactiveCommand]
        private async Task OpenShopManagerAsync()
        {
            var shopManagerWindow = windowPresenter.Create<ShopManagerWindow>();
            await windowPresenter.ShowDialogAsync(shopManagerWindow);
        }

        [ReactiveCommand]
        private async Task ApplyAsync()
        {
            if (!configurationManager.SaveSettings(_newSettings))
                throw new AppException(Loc.Instance["Errors.SettingsNotSaved"]);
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
