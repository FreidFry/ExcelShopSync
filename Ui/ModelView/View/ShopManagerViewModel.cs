using System.Collections.ObjectModel;
using System.Windows.Input;
using Business.Services.Excel;
using Core.Entity;
using Core.Enums;
using Core.Helpers;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Core.Interfaces.ViewModels;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Ui.Extensions;
using Ui.ModelView.Base;
using Ui.ModelView.Models.ShopManager;

namespace Ui.ModelView.View
{
    public partial class ShopManagerViewModel : ViewModelBase, IShopManagerViewModel
    {
        private const string Resource = "ShopManagerWindow";

        private readonly IShopStorage _shopStorage;
        private readonly ILogger _logger;
        private readonly IFileProvider _fileProvider;
        private readonly ILocalizationService _localizationService;
        private readonly IProductLinkStore _linkStore;
        private readonly IDialogService _dialogService;
        private readonly IExcelPageService _excelPageService;

        private string? _selectedShop;

        // Правка списка магазинов сбрасывает в нём выделение — это не выбор пользователя.
        private bool _updatingList;

        public ShopManagerViewModel(
            IShopStorage shopStorage,
            ILogger logger,
            IFileProvider fileProvider,
            ILocalizationService localizationService,
            IProductLinkStore linkStore,
            IDialogService dialogService,
            IExcelPageService excelPageService
        )
        {
            _shopStorage = shopStorage;
            _logger = logger;
            _fileProvider = fileProvider;
            _localizationService = localizationService;
            _linkStore = linkStore;
            _dialogService = dialogService;
            _excelPageService = excelPageService;

            Shops.AddRange(_shopStorage.GetShopNames());
            _selectedShop = Shops.FirstOrDefault();
            OpenShop(_selectedShop);
        }

        public ObservableCollection<string> Shops { get; } = [];

        public string? SelectedShop
        {
            get => _selectedShop;
            set
            {
                if (_updatingList || _selectedShop == value)
                    return;
                this.RaiseAndSetIfChanged(ref _selectedShop, value);
                // Ошибку (например, при сохранении прежнего шаблона) команда сама отдаёт общему обработчику.
                ((ICommand)SwitchShopCommand).Execute(value);
            }
        }

        /// <summary>Открытый шаблон; <c>null</c> — магазинов ещё нет.</summary>
        [Reactive]
        public partial ShopTemplateEditor? Editor { get; private set; }

        [Reactive]
        public partial bool HasChanges { get; private set; }

        /// <summary>Правки сохранены — сообщаем об этом внизу окна.</summary>
        [Reactive]
        public partial bool IsSaved { get; private set; }

        public async Task OfferSaveAsync()
        {
            if (!HasChanges)
                return;
            if (await _dialogService.QuestionDialogAsync(L("UnsavedChanges"), L("UnsavedChangesText")))
                await SaveAsync();
            HasChanges = false;
        }

        [ReactiveCommand]
        private async Task SwitchShopAsync(string? shopName)
        {
            await OfferSaveAsync();
            OpenShop(shopName);
        }

        #region Список магазинов

        [ReactiveCommand]
        private Task CreateShopAsync() => CreateShopFromHeadersAsync([]);

        public async Task<bool> CreateShopFromHeadersAsync(IReadOnlyCollection<string> headers)
        {
            var name = await AskShopNameAsync("CreateNewShopTitle", L("CreateNewShopText"), "CreateButton");
            if (name == null)
                return false;

            // Заголовки файла сразу попадают в шаблон: по ним файл этого магазина будет узнаваться.
            var shop = new ShopTemplate { Name = name, UnmappedHeaders = [.. headers] };
            _shopStorage.SaveShopTemplate(shop);
            _shopStorage.AddShop(shop.Name);

            UpdateList(() => Shops.Add(shop.Name));
            SelectedShop = shop.Name;
            return true;
        }

        [ReactiveCommand]
        private async Task RenameShopAsync()
        {
            if (Editor == null)
                return;

            var previousName = Editor.Name;
            var message = string.Format(L("RenameShopText"), previousName);
            var newName = await AskShopNameAsync("RenameShopTitle", message, "RenameButton");
            if (newName == null)
                return;

            _shopStorage.RenameShop(previousName, newName);
            // Файла шаблона могло не оказаться на диске — об этом хранилище уже сообщило.
            if (!_shopStorage.GetShopNames().Contains(newName))
                return;

            // Под новым именем связи не нашлись бы, и товары оказались бы «отсутствующими»: возвращаем прежнее.
            if (!await TryUpdateLinksAsync(() => _linkStore.RenameShop(previousName, newName), "LinksNotRenamed"))
            {
                _shopStorage.RenameShop(newName, previousName);
                return;
            }

            Editor.Name = newName;
            UpdateList(() => Shops[Shops.IndexOf(previousName)] = newName);
            _selectedShop = newName;
            this.RaisePropertyChanged(nameof(SelectedShop));
        }

        [ReactiveCommand]
        private async Task DropShopAsync()
        {
            if (Editor == null)
                return;

            var name = Editor.Name;
            var question = string.Format(L("DeleteShopText"), name);
            if (!await _dialogService.QuestionDialogAsync(L("DeleteShopTitle"), question, MyIcon.Warning))
                return;

            _shopStorage.RemoveShop(name);
            await TryUpdateLinksAsync(() => _linkStore.RemoveShop(name), "LinksNotRemoved");

            HasChanges = false;
            var index = Shops.IndexOf(name);
            UpdateList(() => Shops.Remove(name));
            // Открываем соседа, чтобы окно не оставалось пустым, пока магазины ещё есть.
            SelectedShop = Shops.Count == 0 ? null : Shops[Math.Clamp(index, 0, Shops.Count - 1)];
        }

        // Шаблон к этому моменту уже изменён: о недоступной базе связей сообщаем, но исключением действие не обрываем.
        private async Task<bool> TryUpdateLinksAsync(Action update, string errorKey)
        {
            try
            {
                update();
                return true;
            }
            catch (Exception ex)
            {
                var message = ex.GetBaseException().Message;
                _logger.LogError($"Product links not updated: {message}");
                await _dialogService.ShowDefaultDialogAsync(
                    _localizationService.GetErrorString("ActionFailedTitle"),
                    string.Format(L(errorKey), message),
                    MyIcon.Error
                );
                return false;
            }
        }

        /// <returns>Проверенное и свободное имя или <c>null</c>, если пользователь отказался.</returns>
        private async Task<string?> AskShopNameAsync(string titleKey, string message, string buttonKey)
        {
            string name;
            try
            {
                var answer = await _dialogService.RequiredReturnValueDialogAsync<string>(
                    L(titleKey),
                    message,
                    [L(buttonKey), L("CancelButton")]
                );
                name = answer?.Trim() ?? string.Empty;
            }
            catch (OperationCanceledException)
            {
                return null;
            }

            // Диалог закрыли крестиком.
            if (name.Length == 0)
                return null;

            if (!ShopNameValidator.IsValid(name))
            {
                _logger.LogWarning($"Invalid shop name entered: \"{name}\"");
                await _dialogService.ShowDefaultDialogAsync(
                    _localizationService.GetErrorString("InvalidShopName"),
                    string.Format(_localizationService.GetErrorString("InvalidShopNameText"), name),
                    MyIcon.Error
                );
                return null;
            }

            if (_shopStorage.ShopExists(name))
            {
                await _dialogService.ShowDefaultDialogAsync(
                    _localizationService.GetErrorString("ShopExist"),
                    _localizationService.GetErrorString("ShopExistText"),
                    MyIcon.Error
                );
                return null;
            }

            return name;
        }

        private void UpdateList(Action update)
        {
            _updatingList = true;
            try
            {
                update();
            }
            finally
            {
                _updatingList = false;
            }
        }

        #endregion

        #region Открытый шаблон

        [ReactiveCommand]
        private async Task SaveAsync()
        {
            if (Editor == null)
                return;

            var shop = Editor.Build();
            await _shopStorage.UpdateShopAsync(shop);
            _shopStorage.SaveShopTemplate(shop);
            HasChanges = false;
            IsSaved = true;
        }

        [ReactiveCommand]
        private void Revert() => OpenShop(Editor?.Name);

        [ReactiveCommand]
        private async Task LoadHeadersAsync()
        {
            var path = (await _fileProvider.PickExcelFilePaths())?.LastOrDefault();
            if (path == null || Editor == null)
                return;

            var file = _fileProvider.FetchExcelFile(path);
            try
            {
                // Первый лист может оказаться пустым (обложка, инструкция) — берём первый с заголовками.
                var headers = file.SheetList
                    .Select(_excelPageService.GetWorksheetHeaders)
                    .FirstOrDefault(h => h.Length > 0);
                if (headers != null)
                    Editor.ReplaceHeaders(headers);
            }
            finally
            {
                // Открытая книга держит файл.
                (file as IDisposable)?.Dispose();
            }
        }

        [ReactiveCommand]
        private void RemoveHeader(string header) => Editor?.RemoveHeader(header);

        private void OpenShop(string? shopName)
        {
            var shop = shopName == null ? null : _shopStorage.GetShopMapping(shopName);
            Editor = shop == null ? null : new ShopTemplateEditor(shop, L, OnEdited);
            HasChanges = false;
        }

        private void OnEdited()
        {
            HasChanges = true;
            IsSaved = false;
        }

        #endregion

        private string L(string key) => _localizationService.GetString(Resource, key);
    }
}
