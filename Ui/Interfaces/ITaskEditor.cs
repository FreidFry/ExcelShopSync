using System.ComponentModel;

namespace Ui.Interfaces;

/// <summary>
/// Настройка задачи сложнее флажка (например, процент наценки). Показывается в панели
/// подпунктов; вид задаёт DataTemplate для типа реализации.
/// </summary>
public interface ITaskEditor : INotifyPropertyChanged
{
    /// <summary>Операция, к которой относится настройка.</summary>
    string OperationId { get; }

    /// <summary>Введённое значение; запоминается между запусками программы.</summary>
    string Value { get; set; }

    /// <summary>Кратко о значении для строки задачи: «+10%».</summary>
    string? Summary { get; }

    /// <summary>Что не так со значением; null — всё в порядке. С ошибкой запуск недоступен.</summary>
    string? ErrorText { get; }

    /// <summary>Перед запуском выбранной операции: применить значение. false — запуск отменён.</summary>
    Task<bool> PrepareRunAsync();
}
