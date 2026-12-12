using System.Collections;
using System.Collections.ObjectModel;
using System.Data.Common;
using Avalonia.Collections;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.DataBase;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Microsoft.EntityFrameworkCore;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Ui.Extensions;
using Ui.ModelView.Base;
using Ui.ModelView.Models.ProductLinks;

namespace Ui.ModelView.View
{
    /// <summary>
    /// Таблица связей артикулов. Каждая правка пишется в базу сразу, как только ячейка
    /// закончена; если записать нельзя, значение возвращается прежним.
    /// </summary>
    public partial class ProductLinksViewModel : ViewModelBase
    {
        private const string Resource = "ProductLinksWindow";

        private readonly IProductLinkStore _store;
        private readonly IProductLinkImporter _importer;
        private readonly IFileProvider _fileProvider;
        private readonly IDialogService _dialogService;
        private readonly ILocalizationService _localization;
        private readonly ILogger _logger;

        private string _searchText = string.Empty;

        public ProductLinksViewModel(
            IDataBaseInitializer dataBaseInitializer,
            IShopStorage shopStorage,
            IProductLinkStore store,
            IProductLinkImporter importer,
            IFileProvider fileProvider,
            IDialogService dialogService,
            ILocalizationService localization,
            ILogger logger
        )
        {
            _store = store;
            _importer = importer;
            _fileProvider = fileProvider;
            _dialogService = dialogService;
            _localization = localization;
            _logger = logger;

            // При запуске база могла не открыться — без таблиц окну показывать нечего.
            dataBaseInitializer.InitializeDatabase();
            Shops = shopStorage.GetShopNames();
            LoadRows();
            View = new DataGridCollectionView(Rows) { Filter = IsVisible };
            Refresh();
        }

        public IReadOnlyList<string> Shops { get; }

        /// <summary>Все строки; в таблице показывается <see cref="View"/> — они же с учётом поиска.</summary>
        public ObservableCollection<LinkRow> Rows { get; } = [];

        public DataGridCollectionView View { get; }

        /// <summary>Без шаблонов магазинов связывать не с чем.</summary>
        public bool HasNoShops => Shops.Count == 0;

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText == (value ?? string.Empty))
                    return;
                RowsChanging?.Invoke();
                this.RaiseAndSetIfChanged(ref _searchText, value ?? string.Empty);
                View.Refresh();
                Refresh();
            }
        }

        [Reactive]
        public partial string CountText { get; private set; } = string.Empty;

        /// <summary>Текст посреди пустой таблицы; <c>null</c> — таблица не пуста.</summary>
        [Reactive]
        public partial string? EmptyText { get; private set; }

        [Reactive]
        public partial string? Status { get; private set; }

        /// <summary>Выделенная строка — новую нужно показать и сразу начать в ней ввод.</summary>
        [Reactive]
        public partial LinkRow? SelectedRow { get; set; }

        /// <summary>Набор строк сейчас изменится: окно должно закончить правку ячейки.</summary>
        public event Action? RowsChanging;

        /// <summary>Добавлена пустая строка.</summary>
        public event Action<LinkRow>? RowAdded;

        [ReactiveCommand]
        private void Add()
        {
            RowsChanging?.Invoke();
            // С поиском пустая строка не прошла бы фильтр.
            SearchText = string.Empty;
            var row = Rows.FirstOrDefault(r => r.IsNew);
            if (row == null)
            {
                row = new LinkRow(0, null, Shops.Select(shop => (shop, (string?)null)), OnEdited);
                // DataGrid путает строки, когда новую вставляют поверх видимых, — пусть построит их заново.
                Rows.Insert(0, row);
                View.Refresh();
                Refresh();
            }
            Status = L("NewRowHint");
            SelectedRow = row;
            RowAdded?.Invoke(row);
        }

        // Тип параметра — IList: команда получает SelectedItems таблицы как есть.
        [ReactiveCommand]
        private async Task RemoveAsync(IList? selected)
        {
            List<LinkRow> rows = [.. selected?.OfType<LinkRow>() ?? []];
            if (rows.Count == 0)
                return;

            // Пустую новую строку терять не жалко — не спрашиваем.
            var isBlank = rows.All(r => r.IsNew && r.Cells.All(c => c.Value is null));
            if (!isBlank)
            {
                var question =
                    rows.Count == 1
                        ? string.Format(L("DeleteOneText"), rows[0].Master.Value)
                        : string.Format(L("DeleteManyText"), rows.Count);
                if (!await _dialogService.QuestionDialogAsync(L("DeleteTitle"), question, MyIcon.Warning))
                    return;
            }

            RowsChanging?.Invoke();
            Status = null;
            foreach (var row in rows)
            {
                if (!row.IsNew && !TrySave(() => _store.Delete(row.Id)))
                    break;
                Rows.Remove(row);
            }
            View.Refresh();
            Refresh();
        }

        /// <summary>Добавляет связи из файла прежней версии программы.</summary>
        [ReactiveCommand]
        private async Task ImportAsync()
        {
            var path = await _fileProvider.PickDatabaseFilePath();
            if (path == null)
                return;

            // Недописанную правку надо сохранить: строки сейчас перечитаются из базы.
            RowsChanging?.Invoke();
            try
            {
                var result = await Task.Run(() => _importer.ImportFile(path));
                if (result == null)
                {
                    Status = L("ImportNothing");
                    return;
                }
                Rows.Clear();
                LoadRows();
                View.Refresh();
                Refresh();
                Status = string.Format(
                    L(result.Conflicts == 0 ? "Imported" : "ImportedWithConflicts"),
                    result.Products,
                    result.Articles,
                    result.Conflicts
                );
            }
            catch (Exception ex) when (IsDatabaseError(ex))
            {
                var message = ex.GetBaseException().Message;
                _logger.LogError($"Product links not imported: {message}");
                Status = string.Format(L("ImportError"), message);
            }
        }

        private void LoadRows() =>
            Rows.AddRange(
                _store
                    .Load(Shops)
                    .Select(link => new LinkRow(
                        link.Id,
                        link.MasterArticle,
                        Shops.Select(shop => (shop, link.ShopArticles[shop])),
                        OnEdited
                    ))
            );

        private void OnEdited(LinkRow row, LinkCell cell, string? previous)
        {
            Status = null;
            if (cell.IsMaster)
                SaveMaster(row, cell, previous);
            else if (row.IsNew)
                Status = L("NewRowHint");
            else if (TrySave(() => _store.SetShopArticle(row.Id, cell.Shop!, cell.Value)))
                WarnAboutDuplicate(row, cell);
            else
                cell.SetSilently(previous);
        }

        private void SaveMaster(LinkRow row, LinkCell cell, string? previous)
        {
            if (cell.Value is not { } article)
            {
                cell.SetSilently(previous);
                Status = L("MasterRequired");
                return;
            }
            // Основной артикул в базе уникален; говорим об этом словами, а не ошибкой SQLite.
            if (Rows.Any(r => r != row && r.Master.Value == article))
            {
                cell.SetSilently(previous);
                Status = string.Format(L("MasterExists"), article);
                return;
            }

            var saved = row.IsNew
                ? TrySave(() => row.Id = _store.Add(article, row.Cells.Skip(1).ToDictionary(c => c.Shop!, c => c.Value)))
                : TrySave(() => _store.SetMasterArticle(row.Id, article));
            if (!saved)
                cell.SetSilently(previous);
        }

        // Два товара с одним артикулом магазина: поиск возьмёт только один из них.
        private void WarnAboutDuplicate(LinkRow row, LinkCell cell)
        {
            if (cell.Value is not { } article)
                return;
            var other = Rows.FirstOrDefault(r =>
                r != row && r.Cells.Any(c => c.Shop == cell.Shop && c.Value == article)
            );
            if (other != null)
                Status = string.Format(L("DuplicateLink"), article, other.Master.Value);
        }

        private bool TrySave(Action save)
        {
            try
            {
                save();
                return true;
            }
            catch (Exception ex) when (IsDatabaseError(ex))
            {
                var message = ex.GetBaseException().Message;
                _logger.LogError($"Product link not saved: {message}");
                Status = string.Format(L("SaveError"), message);
                return false;
            }
        }

        // Ошибку записи EF оборачивает в DbUpdateException, а чтения — отдаёт как есть.
        private static bool IsDatabaseError(Exception ex) => ex is DbUpdateException or DbException;

        private bool IsVisible(object item) =>
            _searchText.Length == 0
            || item is LinkRow row
                && row.Cells.Any(c =>
                    c.Value?.Contains(_searchText.Trim(), StringComparison.CurrentCultureIgnoreCase) == true
                );

        private void Refresh()
        {
            CountText =
                _searchText.Length == 0
                    ? string.Format(L("Count"), Rows.Count)
                    : string.Format(L("CountFiltered"), View.Count, Rows.Count);
            EmptyText =
                View.Count > 0 ? null
                : Rows.Count > 0 ? L("NothingFound")
                : L(HasNoShops ? "NoShops" : "Empty");
        }

        private string L(string key) => _localization.GetString(Resource, key);
    }
}
