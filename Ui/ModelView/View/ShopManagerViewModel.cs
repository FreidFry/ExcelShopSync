using System.Collections.ObjectModel;
using Avalonia.Interactivity;
using Business.Models;
using Business.Services.Excel;
using Core.Entity;
using Core.Enums;
using Core.Helpers;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Interfaces.ViewModels;
using DynamicData;
using LocalDataBaseModule.Persistance;
using Microsoft.Data.Sqlite;
using Ui.Interfaces;
using Ui.ModelView.Base;
using Ui.Windows;

namespace Ui.ModelView.View
{
    public class ShopManagerViewModel : ViewModelBase, IShopManagerViewModel
    {
        private readonly IShopStorage _shopStorage;
        private readonly ILogger _logger;
        private readonly IFileProvider _fileProvider;
        private readonly ILocalizationService _localizationService;
        private readonly ISqliteDbContext _sqliteDbContext;
        private readonly IDialogService _dialogService;
        private readonly IWindowProvider _windowProvider;
        private readonly IExcelPageService _excelPageService;

        #region Fields

        private bool _shopChanged;
        private bool _isInitialized;
        private bool _shouldShowMessage;
        private string? _previousShopName;
        private string? _selectedShopName;

        private ShopTemplate? _currentShop;
        private readonly ObservableCollection<string?> _shopHeaders = [];
        private readonly ObservableCollection<string> _allShopList = [];

        #endregion

        #region Properties
        private string WindowName { get; }

        public ObservableCollection<string> AllShopList
        {
            get => _allShopList;
        }

        public ObservableCollection<string?> ShopHeaders
        {
            get => _shopHeaders;
        }

        public bool ShopChanged
        {
            get => _shopChanged;
            set => SetProperty(ref _shopChanged, value);
        }

        public bool IsInitialized
        {
            get => _isInitialized;
            set => SetProperty(ref _isInitialized, value);
        }

        public bool ShouldShowMessage
        {
            get => _shouldShowMessage;
            set => SetProperty(ref _shouldShowMessage, value);
        }

        public string? PreviousShop
        {
            get => _previousShopName;
            set => SetProperty(ref _previousShopName, value);
        }

        public string? SelectedShop
        {
            get => _selectedShopName;
            set
            {
                PreviousShop = _selectedShopName;
                if (SetProperty(ref _selectedShopName, value))
                    ShopChange(value);
            }
        }

        public ShopTemplate? CurrentShop
        {
            get => _currentShop;
            private set => SetProperty(ref _currentShop, value);
        }

        #endregion

        public ShopManagerViewModel(
            IShopStorage shopStorage,
            ILogger logger,
            IFileProvider fileProvider,
            ILocalizationService localizationService,
            ISqliteDbContext sqliteDbContext,
            IWindowProvider windowProvider,
            IDialogService dialogService,
            IExcelPageService excelPageService
        )
        {
            _shopStorage = shopStorage;
            _logger = logger;
            _fileProvider = fileProvider;
            _localizationService = localizationService;
            _sqliteDbContext = sqliteDbContext;
            _dialogService = dialogService;
            _windowProvider = windowProvider;
            _excelPageService = excelPageService;

            // Строки окна лежат в ShopManagerWindow.resx — имя файла выводим из имени модели.
            WindowName = GetType()
                .Name.Replace("viewmodel", "Window", StringComparison.OrdinalIgnoreCase);

            #region Initialize Commands

            CreateShopCommand = new AsyncRelayCommands(async _ => await CreateShopAsync());
            RenameShopCommand = new AsyncRelayCommands(async _ => await RenameShopAsync());
            RemoveShopCommand = new AsyncRelayCommands(async _ => await DropShopAsync());
            SaveShopCommand = new AsyncRelayCommands(async _ => await SaveShopAsync());
            LoadShopCommand = new AsyncRelayCommands(async param =>
            {
                if (param is not string shopName)
                    return;
                await LoadShopAsync(shopName);
            });
            RemoveSelectedHeadersCommand = new AsyncRelayCommands(async param =>
            {
                if (param is not IList<object> needRemove)
                    return;
                var needRemoveStrings = needRemove.OfType<string>().ToArray();
                await RemoveSelectedHeadersAsync(needRemoveStrings);
            });

            #endregion

            InitializeShopSelector();
        }

        private void InitializeShopSelector()
        {
            AllShopList.Clear();
            AllShopList.AddRange(_shopStorage.GetShopNames());
        }

        public async Task<bool> TryCloseAsync()
        {
            if (ShopChanged)
                await SaveShopAsync();

            if (ShouldShowMessage)
            {
                var title = _localizationService.GetString(WindowName, "ConfirmSaveTitle");
                var msg = _localizationService.GetString(WindowName, "ConfirmSaveText");

                var confirmClose = await _dialogService.QuestionDialogAsync(title, msg);
                if (!confirmClose)
                    return false;
                ShouldShowMessage = false;
            }
            return true;
        }

        #region Relay Commands

        public AsyncRelayCommands CreateShopCommand { get; }

        public Task CreateShopAsync() => CreateShopWithHeadersAsync(null);

        public Task<bool> CreateShopFromHeadersAsync(IReadOnlyCollection<string> headers) =>
            CreateShopWithHeadersAsync(headers);

        private async Task<bool> CreateShopWithHeadersAsync(IReadOnlyCollection<string>? headers)
        {
            string shopName = string.Empty;
            #region Initialize Message

            var buttons = new[]
            {
                _localizationService.GetString(WindowName, "CreateButton"),
                _localizationService.GetString(WindowName, "CancelButton"),
            };
            var title = _localizationService.GetString(WindowName, "CreateNewShopTitle");
            var msg = _localizationService.GetString(WindowName, "CreateNewShopText");

            #endregion

            try
            {
                shopName = (
                    await _dialogService.RequiredReturnValueDialogAsync<string>(
                        title,
                        msg,
                        buttons
                    )
                )?.Trim() ?? string.Empty;
                if (!await EnsureValidShopNameAsync(shopName))
                    return false;
                if (_shopStorage.ShopExists(shopName))
                    throw new IOException();

                // Заголовки файла сразу попадают в шаблон: по ним файл этого магазина будет узнаваться.
                var shop = new ShopTemplate { Name = shopName, UnmappedHeaders = [.. headers ?? []] };

                _shopStorage.SaveShopTemplate(shop);
                _shopStorage.AddShop(shop.Name);
                _sqliteDbContext.CreateColumn(shop.Name);
                InitializeShopSelector();
                if (headers != null)
                    SelectedShop = shop.Name;
                return true;
            }
            catch (OperationCanceledException)
            {
                _logger.LogInfo($"New shop creation ({shopName}) canceled by user.");
                return false;
            }
            catch (IOException)
            {
                _logger.LogError(
                    $"Error creating new shop template file. This name exist ({shopName!})"
                );
                return false;
            }
        }

        private async Task<bool> EnsureValidShopNameAsync(string shopName)
        {
            if (ShopNameValidator.IsValid(shopName))
                return true;

            _logger.LogWarning($"Invalid shop name entered: \"{shopName}\"");
            var title = _localizationService.GetErrorString("InvalidShopName");
            var msg = string.Format(
                _localizationService.GetErrorString("InvalidShopNameText"),
                shopName
            );
            await _dialogService.ShowDefaultDialogAsync(title, msg, MyIcon.Error);
            return false;
        }

        public AsyncRelayCommands RemoveShopCommand { get; }

        public async Task DropShopAsync()
        {
            if (CurrentShop == null)
            {
                _logger.LogWarning("Remove shop error \"CurrentShop\" is null. ");
                return;
            }
            string shopName = CurrentShop.Name;

            #region Initialize Message

            var title = _localizationService.GetString(WindowName, "DeleteShopTitle");
            var msg = _localizationService.GetString(WindowName, "DeleteShopText");

            #endregion

            try
            {
                var confirm = await _dialogService.QuestionDialogAsync(title, msg);
                if (!confirm)
                    return;
                _shopStorage.RemoveShop(shopName);
                _sqliteDbContext.DropColumn($"{Enums.Tables.ProductShopMapping}", shopName);
                InitializeShopSelector();
            }
            catch (OperationCanceledException)
            {
                _logger.LogInfo($"Remove shop ({shopName}) canceled by user.");
                return;
            }
            catch (SqliteException)
            {
                InitializeShopSelector();
            }
        }

        public AsyncRelayCommands RenameShopCommand { get; }

        public async Task RenameShopAsync()
        {
            #region Initialize Message

            var buttons = new[]
            {
                _localizationService.GetString(WindowName, "RenameButton"),
                _localizationService.GetString(WindowName, "CancelButton"),
            };
            var title = _localizationService.GetString(WindowName, "RenameShopTitle");
            var msg = _localizationService.GetString(WindowName, "RenameShopText");
            var formattedMsg = string.Format(msg, SelectedShop);

            #endregion

            string newShopName = string.Empty;
            try
            {
                newShopName = (
                    await _dialogService.RequiredReturnValueDialogAsync<string>(
                        title,
                        formattedMsg,
                        buttons
                    )
                )?.Trim() ?? string.Empty;
                if (!await EnsureValidShopNameAsync(newShopName))
                    return;
                if (_shopStorage.ShopExists(newShopName))
                    throw new IOException();

                var previousName = CurrentShop.Name;
                _shopStorage.RenameShop(previousName, newShopName);
                CurrentShop.Name = newShopName;
                try
                {
                    _sqliteDbContext.RenameColumn(
                        $"{Enums.Tables.ProductShopMapping}",
                        previousName,
                        newShopName
                    );
                }
                catch (SqliteException ex) when (ex.SqliteErrorCode == 1)
                {
                    _logger.LogWarning(
                        $"Error renaming column in database. This name does not exist ({newShopName})"
                    );
                    return;
                }
                InitializeShopSelector();
            }
            catch (OperationCanceledException)
            {
                _logger.LogInfo($"Rename shop ({newShopName}) canceled by user.");
                return;
            }
            catch (IOException)
            {
                _logger.LogError(
                    $"Error creating new shop template file. This name exist ({newShopName})"
                );
                return;
            }
        }

        public AsyncRelayCommands SaveShopCommand { get; }

        public async Task SaveShopAsync()
        {
            if (CurrentShop?.Name == null)
            {
                var msg = $"Shop save error \"CurrentShop\" is null ";
                _logger.LogError(msg);
                return;
            }

            CurrentShop.UnmappedHeaders = [.. ShopHeaders];
            await _shopStorage.UpdateShopAsync(CurrentShop);
            _shopStorage.SaveShopTemplate(CurrentShop);
            _sqliteDbContext.CreateColumn(CurrentShop.Name);
            _shopChanged = false;
            _shouldShowMessage = true;
        }

        public AsyncRelayCommands LoadShopCommand { get; }

        public async Task LoadShopAsync(string shopName)
        {
            var shopTemplate = _shopStorage.GetShopMapping(shopName);
            if (shopTemplate == null)
            {
                var msg = $"Shop load error. Shop template is null ({shopName})";
                _logger.LogError(msg);
                await _dialogService.ShowDefaultDialogAsync(
                    _localizationService.GetErrorString("Error"),
                    _localizationService.GetErrorString("ShopLoadErrorMessage")
                );
                return;
            }
            CurrentShop = shopTemplate;
            ShopHeaders.Clear();
            ShopHeaders.AddRange(CurrentShop.UnmappedHeaders);
            ShopChanged = false;
        }

        public AsyncRelayCommands RemoveSelectedHeadersCommand { get; }

        public async Task RemoveSelectedHeadersAsync(IList<string> needRemove)
        {
            ShopHeaders.Remove(needRemove);
        }

        public AsyncRelayCommands LoadHeadersFromFileCommand =>
            new(async _ => await GetHeadersWithFileAsync());

        public async Task GetHeadersWithFileAsync()
        {
            var paths = await _fileProvider.PickExcelFilePaths();
            if (paths == null)
                return;
            var file = _fileProvider.FetchExcelFile(paths.Last());

            var worksheet = file.SheetList.FirstOrDefault();
            if (worksheet == null)
                return;

            var headers = _excelPageService.GetWorksheetHeaders(worksheet);

            ShopHeaders.Clear();
            ShopHeaders.AddRange(headers);
            _shopChanged = true;
        }

        #endregion

        // Контролы шлют события изменения и при первом заполнении окна — правками считаем только то, что после OnLoaded.
        public void OnChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitialized)
                _shopChanged = true;
        }

        public void OnLoaded()
        {
            _isInitialized = true;
        }

        private async Task ShopChange(string shopName)
        {
            if (_shopChanged && shopName != PreviousShop)
            {
                const string windowName = nameof(ShopManagerWindow);
                var title = _localizationService.GetString(windowName, "UnsavedChanges");
                var msg = _localizationService.GetString(windowName, "UnsavedChangesText");

                var result = await _dialogService.QuestionDialogAsync(title, msg);
                if (!result)
                    return;
            }
            var shop = _shopStorage.GetShopMapping(shopName);
            ShopHeaders.Clear();
            ShopHeaders.Add(null);
            ShopHeaders.AddRange(shop?.UnmappedHeaders);
            CurrentShop = shop;
            _shopChanged = false;
        }
    }
}
