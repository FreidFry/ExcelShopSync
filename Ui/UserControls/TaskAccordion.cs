using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Ui.UserControls;

/// <summary>
/// Список задач как аккордеон: раскрытыми могут быть подпункты только одной задачи —
/// той, по которой щёлкнули последней. Щелчок по подпункту внутри панели её не закрывает.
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
        // Задача-владелец: сама строка или задача, в чьей панели лежит подпункт.
        var owner = row.GetVisualAncestors().OfType<CheckBoxTaskRowControl>().LastOrDefault() ?? row;
        foreach (var other in container.GetVisualDescendants().OfType<CheckBoxTaskRowControl>())
            if (other != owner && other.HasSubOptions)
                other.IsExpanded = false;
    }
}
