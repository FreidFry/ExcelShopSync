using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using ReactiveUI;

namespace Ui.Windows
{
    /// <summary>Раскрывающаяся строка группы: файл, лист или артикул с несколькими записями.</summary>
    public sealed class PreviewGroup : IPreviewNode, INotifyPropertyChanged
    {
        private bool _isExpanded;
        private readonly Action<PreviewGroup> _toggled;

        internal PreviewGroup(int level, string title, List<IPreviewNode> children, bool isExpanded, Action<PreviewGroup> toggled)
        {
            Level = level;
            Title = title;
            Children = children;
            _isExpanded = isExpanded;
            _toggled = toggled;
        }

        public int Level { get; }
        public Thickness Indent => new(Level * 20, 0, 0, 0);
        public string Title { get; }
        public List<IPreviewNode> Children { get; }
        public int Count { get; init; }

        /// <summary>Что это за группа: «Файл», «Лист», «Артикул».</summary>
        public string Kind { get; init; } = string.Empty;

        /// <summary>Сколько записей внутри, например «изменений: 338».</summary>
        public string CountText { get; init; } = string.Empty;

        // Сводка для колонок таблицы: у группы артикула — номер строки и затронутые колонки.
        public string? Row { get; init; }
        public string? Column { get; init; }
        public string Percent { get; init; } = string.Empty;
        public bool IsBig { get; init; }

        // Направление наибольшего изменения: от него цвет и стрелка процента.
        public int Sign { get; init; }
        public bool IsUp => Sign > 0;
        public bool IsDown => Sign < 0;
        public bool IsFile => Level == 0;
        public bool IsSheet => Level == 1;
        public bool IsArticle => Level == 2;

        // Название файла и листа занимает всю ширину до процента; у артикула — только свою колонку.
        public int TitleSpan => Level < 2 ? 5 : 1;

        // Создаётся при первом показе строки: групп бывают тысячи, а на экране — десятки.
        public ICommand ToggleCommand => field ??= ReactiveCommand.Create(() => { IsExpanded = !IsExpanded; });

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded == value)
                    return;
                _isExpanded = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
                _toggled(this);
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
