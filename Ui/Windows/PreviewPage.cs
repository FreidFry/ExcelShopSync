using System.Collections;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Ui.ModelView.Base;

namespace Ui.Windows
{
    /// <summary>Вкладка предпросмотра: строки таблицы и фильтры над ней.</summary>
    public abstract partial class PreviewPage : ViewModelBase
    {
        private string _search = string.Empty;

        [Reactive]
        public partial IEnumerable? Rows { get; protected set; }

        /// <summary>«Показано: 12 из 340»; пусто, пока ничего не отфильтровано.</summary>
        [Reactive]
        public partial string FoundText { get; protected set; } = string.Empty;

        [Reactive]
        public partial bool IsFiltered { get; protected set; }

        /// <summary>На вкладке есть что искать.</summary>
        public abstract bool HasItems { get; }

        public abstract IReadOnlyList<PreviewFilter> Filters { get; }

        public string Search
        {
            get => _search;
            set
            {
                if (_search == (value ?? string.Empty))
                    return;
                this.RaiseAndSetIfChanged(ref _search, value ?? string.Empty);
                Refresh();
            }
        }

        [ReactiveCommand]
        private void Reset()
        {
            foreach (var filter in Filters)
                filter.Reset();
            Search = string.Empty;
        }

        protected abstract void Refresh();
    }

    /// <inheritdoc cref="PreviewPage" />
    public sealed class PreviewPage<T> : PreviewPage
    {
        private readonly IReadOnlyList<T> _items;
        private readonly Func<IEnumerable<T>, IEnumerable> _build;
        private readonly Func<T, IEnumerable<string?>> _searchIn;
        private readonly IReadOnlyList<PreviewFilter<T>> _filters;
        private readonly string _foundFormat;

        /// <param name="build">Строки таблицы по отобранным записям.</param>
        /// <param name="searchIn">В каких текстах записи искать.</param>
        /// <param name="foundFormat">Формат «показано {0} из {1}».</param>
        public PreviewPage(
            IReadOnlyList<T> items,
            Func<IEnumerable<T>, IEnumerable> build,
            Func<T, IEnumerable<string?>> searchIn,
            IReadOnlyList<PreviewFilter<T>> filters,
            string foundFormat
        )
        {
            _items = items;
            _build = build;
            _searchIn = searchIn;
            _filters = filters;
            _foundFormat = foundFormat;
            foreach (var filter in filters)
                filter.PropertyChanged += (_, _) => Refresh();
            Refresh();
        }

        public override bool HasItems => _items.Count > 0;

        public override IReadOnlyList<PreviewFilter> Filters => _filters;

        protected override void Refresh()
        {
            var search = Search.Trim();
            var found = _items
                .Where(item =>
                    _filters.All(f => f.Matches(item))
                    && (
                        search.Length == 0
                        || _searchIn(item).Any(t => t?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true)
                    )
                )
                .ToList();

            Rows = _build(found);
            IsFiltered = search.Length > 0 || _filters.Any(f => f.IsActive);
            FoundText = IsFiltered ? string.Format(_foundFormat, found.Count, _items.Count) : string.Empty;
        }
    }
}
