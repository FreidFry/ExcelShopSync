using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Ui.UserControls;

/// <summary>
/// Список задач как аккордеон: раскрытыми могут быть подпункты только одной задачи —
/// той, по которой щёлкнули последней. Щелчок по подпункту внутри панели её не закрывает.
/// Ещё держит в согласии строки с одинаковым Tag (округление есть у двух задач цены).
/// </summary>
public static class TaskAccordion
{
    public static void Attach(Control container) =>
        container.AddHandler(
            CheckBoxTaskRowControl.ActivatedEvent,
            (_, e) =>
            {
                if (e.Source is CheckBoxTaskRowControl row)
                    OnActivated(container, row);
            }
        );

    private static void OnActivated(Control container, CheckBoxTaskRowControl row)
    {
        var rows = container.GetVisualDescendants().OfType<CheckBoxTaskRowControl>().ToList();

        // Задача-владелец: сама строка или задача, в чьей панели лежит подпункт.
        var owner = row.GetVisualAncestors().OfType<CheckBoxTaskRowControl>().LastOrDefault() ?? row;
        foreach (var other in rows)
            if (other != owner && other.HasSubOptions)
                other.IsExpanded = false;

        var tag = row.Tag?.ToString();
        if (string.IsNullOrEmpty(tag))
            return;
        foreach (var twin in rows)
            if (twin != row && twin.Tag?.ToString() == tag)
                twin.IsChecked = row.IsChecked;
    }
}
