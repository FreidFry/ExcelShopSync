using System.ComponentModel;

namespace Ui.Windows
{
    /// <summary>Список «показать только…» над таблицей предпросмотра.</summary>
    public abstract class PreviewFilter(string name) : INotifyPropertyChanged
    {
        private string? _selected;

        /// <summary>Для программ чтения с экрана: сам список подписи не имеет.</summary>
        public string Name => name;

        /// <summary>Пункты; первый — «все».</summary>
        public IReadOnlyList<string> Options { get; protected init; } = [];

        /// <summary>Выбирать есть из чего.</summary>
        public bool IsVisible => Options.Count > 2;

        public bool IsActive => Options.Count > 0 && Selected != Options[0];

        public string? Selected
        {
            get => _selected;
            set
            {
                // Список при пересоздании сбрасывает выбор в null — это не действие пользователя.
                if (value == null || _selected == value)
                    return;
                _selected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public void Reset() => Selected = Options[0];
    }

    /// <inheritdoc cref="PreviewFilter" />
    public sealed class PreviewFilter<T> : PreviewFilter
    {
        private readonly Dictionary<string, Func<T, bool>> _choices = [];

        /// <param name="all">Подпись пункта «все».</param>
        /// <param name="choices">Пункты; те, под которые ничего не подходит, не показываются.</param>
        public PreviewFilter(IReadOnlyCollection<T> items, string all, IEnumerable<(string Text, Func<T, bool> Matches)> choices)
            : base(all)
        {
            List<string> options = [all];
            foreach (var (text, matches) in choices)
            {
                var count = items.Count(matches);
                if (count == 0)
                    continue;
                // Одинаковые подписи (файлы с одним именем из разных папок) различаем пробелом на конце.
                var option = $"{text} ({count})";
                while (_choices.ContainsKey(option))
                    option += " ";
                _choices.Add(option, matches);
                options.Add(option);
            }
            Options = options;
            Selected = all;
        }

        /// <summary>По пункту на каждое встретившееся значение, частые — сверху.</summary>
        public static PreviewFilter<T> By(
            IReadOnlyCollection<T> items,
            string all,
            Func<T, string?> key,
            Func<T, string> text
        ) =>
            new(
                items,
                all,
                items
                    .Where(i => !string.IsNullOrEmpty(key(i)))
                    .GroupBy(i => key(i))
                    .OrderByDescending(g => g.Count())
                    .Select(g => (text(g.First()), (Func<T, bool>)(i => key(i) == g.Key)))
                    .ToList()
            );

        public bool Matches(T item) => !IsActive || _choices[Selected!](item);
    }
}
