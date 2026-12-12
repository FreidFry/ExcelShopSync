using Core.Operations;
using Core.Properties;
using ReactiveUI;
using Ui.AppConfigs;
using Ui.Interfaces;
using Ui.ModelView.Base;

namespace Ui.ModelView.Models.Tasks;

/// <summary>
/// Список задач главного окна. Строится по описаниям операций (<see cref="OperationCatalog"/>),
/// поэтому новая операция появляется в окне без правки разметки.
/// </summary>
public sealed class TaskList : ViewModelBase
{
    private readonly OperationCatalog _catalog;
    private readonly IReadOnlyList<ITaskEditor> _editors;
    private readonly Dictionary<string, TaskItem> _items = [];

    public TaskList(OperationCatalog catalog, ProductProcessingOptions options, IEnumerable<ITaskEditor> editors)
    {
        _catalog = catalog;
        _editors = [.. editors];

        Groups =
        [
            .. catalog
                .Operations.Where(o => o.ParentIds.Count == 0)
                .GroupBy(o => o.GroupKey)
                .Select(g => new TaskGroup(g.Key, [.. g.Select(CreateTask)])),
        ];

        foreach (var item in _items.Values)
            item.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(TaskItem.IsChecked))
                    options.SetSelected(item.Id, item.IsChecked);
                else if (e.PropertyName == nameof(TaskItem.HasError))
                    this.RaisePropertyChanged(nameof(CanRun));
            };
    }

    public IReadOnlyList<TaskGroup> Groups { get; }

    /// <summary>Нет ли ошибок в настройках выбранных задач.</summary>
    public bool CanRun => _items.Values.All(i => !i.HasError);

    /// <summary>Отмеченные задачи (без параметров), в том числе подпункты выключенных задач.</summary>
    public List<string> Selected =>
        [.. _catalog.Operations.Where(o => _items[o.Id].IsChecked).Select(o => o.Id)];

    /// <summary>
    /// Задачи для запуска. Подпункт выполняется, только пока включена основная задача (хотя бы одна из них),
    /// но его выбор запоминается и при выключенной основной.
    /// </summary>
    public List<string> Effective =>
        [
            .. _catalog
                .Operations.Where(o =>
                    _items[o.Id].IsChecked && (o.ParentIds.Count == 0 || o.ParentIds.Any(id => _items[id].IsChecked))
                )
                .Select(o => o.Id),
        ];

    /// <summary>Нужны ли источники задачам, которые выполнятся: пропущенная другой задачей их не требует.</summary>
    public bool NeedsSource => OperationGraph.RemoveSkipped(_catalog.InRunOrder(Effective)).Any(o => o.NeedsSource);

    public TaskItem? Find(string id) => _items.GetValueOrDefault(id);

    /// <summary>Применяет настройки запускаемых задач. false — пользователь отменил запуск.</summary>
    public async Task<bool> PrepareRunAsync()
    {
        var tasks = Effective;
        foreach (var editor in _editors.Where(e => tasks.Contains(e.OperationId)))
            if (!await editor.PrepareRunAsync())
                return false;
        return true;
    }

    public void Restore(SessionState state)
    {
        foreach (var editor in _editors)
            if (state.TaskValues.TryGetValue(editor.OperationId, out var value))
                editor.Value = value;

        // Задачи, которых больше нет, просто пропускаем.
        foreach (var id in state.Tasks)
            if (Find(id) is { } item)
                item.IsChecked = true;
    }

    public void Save(SessionState state)
    {
        state.Tasks = [.. _items.Values.Where(i => i.IsChecked).Select(i => i.Id)];
        state.TaskValues = _editors.ToDictionary(e => e.OperationId, e => e.Value);
    }

    private TaskItem CreateTask(OperationInfo info)
    {
        List<TaskItem> subItems =
        [
            .. info.Options.Select(CreateOption),
            .. _catalog.SubOperations(info.Id).Select(CreateSubTask),
        ];
        var editor = _editors.FirstOrDefault(e => e.OperationId == info.Id);
        var details = editor == null && subItems.Count == 0 ? null : new TaskDetails(editor, subItems);
        return _items[info.Id] = new TaskItem(
            info.Id,
            info.TitleKey,
            info.DescriptionKey,
            info.SummaryKey,
            details
        );
    }

    // Общий подпункт (округление у двух задач цены) — один объект: строки переключаются вместе.
    private TaskItem CreateSubTask(OperationInfo info) =>
        _items.TryGetValue(info.Id, out var existing)
            ? existing
            : _items[info.Id] = new TaskItem(
                info.Id,
                info.SubTitleKey ?? info.TitleKey,
                info.DescriptionKey,
                info.SummaryKey
            );

    private TaskItem CreateOption(OperationOption option) =>
        _items.TryGetValue(option.Id, out var existing)
            ? existing
            : _items[option.Id] = new TaskItem(
                option.Id,
                option.TitleKey,
                option.DescriptionKey,
                option.SummaryKey
            );
}
