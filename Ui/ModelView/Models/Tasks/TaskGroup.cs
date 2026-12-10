using Localization;
using ReactiveUI;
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
