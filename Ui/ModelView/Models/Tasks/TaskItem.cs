using Localization;
using ReactiveUI;
using Ui.Interfaces;
using Ui.ModelView.Base;

namespace Ui.ModelView.Models.Tasks;

/// <summary>Группа задач с заголовком.</summary>
public sealed class TaskGroup : ViewModelBase
{
    private readonly string? _titleKey;

    public TaskGroup(string? titleKey, IReadOnlyList<TaskItem> items)
    {
        _titleKey = titleKey;
        Items = items;
        Loc.Instance.PropertyChanged += (_, _) => this.RaisePropertyChanged(nameof(Title));
    }

    public string? Title => _titleKey == null ? null : Loc.Instance[_titleKey];

    public IReadOnlyList<TaskItem> Items { get; }
}

/// <summary>Содержимое раскрывающейся панели задачи: своя настройка и подпункты.</summary>
public sealed record TaskDetails(ITaskEditor? Editor, IReadOnlyList<TaskItem> Items);

/// <summary>Строка списка задач: задача, её подпункт или параметр-флажок.</summary>
public sealed class TaskItem : ViewModelBase
{
    private readonly string _titleKey;
    private readonly string? _descriptionKey;
    private readonly string? _summaryKey;
    private bool _isChecked;

    public TaskItem(
        string id,
        string titleKey,
        string? descriptionKey = null,
        string? summaryKey = null,
        TaskDetails? details = null
    )
    {
        Id = id;
        _titleKey = titleKey;
        _descriptionKey = descriptionKey;
        _summaryKey = summaryKey;
        Details = details;

        // Подпункты и настройка меняют вид строки самой задачи: сводку, флажок, ошибку.
        foreach (var item in details?.Items ?? [])
            item.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(IsChecked))
                    RaiseState();
            };
        if (details?.Editor != null)
            details.Editor.PropertyChanged += (_, _) => RaiseState();

        // Ключи известны только во время работы, поэтому {local:Loc} тут не подходит.
        Loc.Instance.PropertyChanged += (_, _) =>
        {
            this.RaisePropertyChanged(nameof(Title));
            this.RaisePropertyChanged(nameof(Description));
            RaiseState();
        };
    }

    public string Id { get; }

    /// <summary>null — раскрывать у задачи нечего.</summary>
    public TaskDetails? Details { get; }

    public string Title => Loc.Instance[_titleKey];

    public string? Description => Text(_descriptionKey);

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked == value)
                return;
            this.RaiseAndSetIfChanged(ref _isChecked, value);
            RaiseState();
        }
    }

    /// <summary>Включена, но не все её подпункты.</summary>
    public bool IsPartial => IsChecked && Details?.Items.Any(i => !i.IsChecked) == true;

    /// <summary>Сводка настройки и включённых подпунктов: «+10% · округление».</summary>
    public string? Summary
    {
        get
        {
            if (Details == null)
                return null;
            IEnumerable<string?> parts =
            [
                Details.Editor?.Summary,
                .. Details.Items.Where(i => i.IsChecked).Select(i => Text(i._summaryKey)),
            ];
            var text = string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));
            return text.Length == 0 ? null : text;
        }
    }

    // Ошибку показываем, только когда задача выбрана: пустое поле без неё — норма.
    public string? ErrorText => IsChecked ? Details?.Editor?.ErrorText : null;

    public bool HasError => ErrorText != null;

    private static string? Text(string? key) => key == null ? null : Loc.Instance[key];

    private void RaiseState()
    {
        this.RaisePropertyChanged(nameof(IsPartial));
        this.RaisePropertyChanged(nameof(Summary));
        this.RaisePropertyChanged(nameof(ErrorText));
        this.RaisePropertyChanged(nameof(HasError));
    }
}
