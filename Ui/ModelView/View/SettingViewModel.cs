using Avalonia.Platform.Storage;
using Core.Enums;
using Core.Helpers;
using Core.Interfaces;
using Core.Interfaces.Common;
using Core.Interfaces.ViewModels;
using Ui.Interfaces;
using Ui.ModelView;
using Ui.ModelView.Base;
using Ui.Windows;
using Avalonia.Styling;

namespace Ui.ModelView.View
{
    public class SettingViewModel : ViewModelBase, ISettingViewModel
    {
        private readonly IConfigurationManager _configurationManager;
        private readonly ILocalizationManager _localizationManager;
        private readonly IAppSettings _settings;
        private readonly IAppSettings _newSettings;
        private readonly ILogger _logger;
        private IStorageProvider? _storageProvider;
        private readonly IWindowPresenter _windowPresenter;

        public SettingViewModel(
            IConfigurationManager configurationManager,
            ILocalizationManager localizationManager,
            IAppSettings settings,
            ILogger logger,
            IWindowPresenter windowPresenter,
            IStorageProvider? storageProvider = null)
        {
            _settings = settings;
            _configurationManager = configurationManager;
            _localizationManager = localizationManager;
            _logger = logger;
            _windowPresenter = windowPresenter;
            _storageProvider = storageProvider;

            _newSettings = _configurationManager.Load();

            #region Initialize Fields

            _createNewFileWhileSave = _newSettings.CreateNewFileWhileSave;
            _autoCheckUpdate = _newSettings.AutoCheckUpdate;
            _languages = EnumHelper.GetEnums<LanguaguesEnum.SupportedLanguagues>();
            _selectedLanguage = _newSettings.Language;
            _dataBasePath = _newSettings.DataBasePath;
            _themeVariant = _newSettings.ThemeVariant;

            #endregion

            #region Initialize Commands

            SelectDataBasePathCommand = new AsyncRelayCommands(async _ => await SelectDataBasePathAsync());
            OpenShopManagerCommand = new AsyncRelayCommands(async _ => await OpenShopManagerAsync());
            ApplyCommand = new AsyncRelayCommands(async _ => await ApplyAsync());

            #endregion
        }

        public void SetStorageProvider(IStorageProvider storageProvider)
        {
            _storageProvider ??= storageProvider;
        }

        #region Fields

        private bool _createNewFileWhileSave;
        private bool _autoCheckUpdate;
        private readonly LanguaguesEnum.SupportedLanguagues[] _languages;
        private LanguaguesEnum.SupportedLanguagues _selectedLanguage;
        private string _dataBasePath;
        private ThemeVariant _themeVariant;

        #endregion

        #region Properties

        public bool CreateNewFileWhileSave
        {
            get => _createNewFileWhileSave;
            set
            {
                if (SetProperty(ref _createNewFileWhileSave, value))
                    _newSettings.CreateNewFileWhileSave = value;
            }
        }

        public ThemeVariant ThemeVariant
        {
            get => _themeVariant;
            set
            {
                if (SetProperty(ref _themeVariant, value))
                    _newSettings.ThemeVariant = value;
            }
        }

        public bool AutoCheckUpdate
        {
            get => _autoCheckUpdate;
            set
            {
                if (SetProperty(ref _autoCheckUpdate, value))
                    _newSettings.AutoCheckUpdate = value;
            }
        }

        public LanguaguesEnum.SupportedLanguagues[] Languages
        {
            get => _languages;
        }

        public LanguaguesEnum.SupportedLanguagues SelectedLanguage
        {
            get => _selectedLanguage;
            set
            {
                if (SetProperty(ref _selectedLanguage, value) && _settings.Language != value)
                {
                    _newSettings.Language = value;
                    _shouldLangChanged = true;
                };
            }
        }

        public string DataBasePath
        {
            get => _dataBasePath;
            set
            {
                if (SetProperty(ref _dataBasePath, value))
                    _newSettings.DataBasePath = value;
            }
        }

        #endregion

        #region Relay Commands

        public AsyncRelayCommands SelectDataBasePathCommand { get; }

        public async Task SelectDataBasePathAsync()
        {
            if (_storageProvider == null)
            {
                _logger.LogError("StorageProvider is not set in SettingViewModel.");
                return;
            }

            var options = new FolderPickerOpenOptions
            {
                Title = "Select a Folder",
                AllowMultiple = false
            };

            var folders = await _storageProvider.OpenFolderPickerAsync(options);

            if (folders.Count <= 0) return;

            var selectedFolderPath = folders[0].Path.LocalPath;
            DataBasePath = selectedFolderPath;
            _newSettings.DataBasePath = selectedFolderPath;
        }

        public AsyncRelayCommands OpenShopManagerCommand { get; }

        public async Task OpenShopManagerAsync()
        {
            var shopManagerWindow = _windowPresenter.Create<ShopManagerWindow>();
            await _windowPresenter.ShowDialogAsync(shopManagerWindow);
        }

        public AsyncRelayCommands ApplyCommand { get; }

        public async Task ApplyAsync()
        {
            if (_shouldLangChanged && _settings.Language != _newSettings.Language)
                _localizationManager.SetCulture(_newSettings.LanguageCode);


            _settings.SaveSettings(_newSettings);
        }

        #endregion

        #region Flags

        private bool _shouldLangChanged;
        private bool _shouldThemeChanged;

        #endregion
    }
}
