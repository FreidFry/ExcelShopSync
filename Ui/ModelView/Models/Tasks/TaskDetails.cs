using Ui.Interfaces;

namespace Ui.ModelView.Models.Tasks;

/// <summary>Содержимое раскрывающейся панели задачи: своя настройка и подпункты.</summary>
public sealed record TaskDetails(ITaskEditor? Editor, IReadOnlyList<TaskItem> Items);
