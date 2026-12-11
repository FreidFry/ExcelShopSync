using ReactiveUI;

namespace Ui.ModelView.Models.ShopManager;

/// <summary>Как магазин записывает один из статусов наличия.</summary>
public class StatusField(string key, string label, string? value, Action onChanged) : ReactiveObject
{
    private string? _value = string.IsNullOrEmpty(value) ? null : value;
    private string? _hint;

    public string Key { get; } = key;
    public string Label { get; } = label;

    /// <summary>Замечание под полем: такое же слово уже стоит у другого статуса.</summary>
    public string? Hint
    {
        get => _hint;
        set => this.RaiseAndSetIfChanged(ref _hint, value);
    }

    public string? Value
    {
        get => _value;
        set
        {
            // Поле ввода отдаёт "" вместо null — это не правка.
            var normalized = string.IsNullOrEmpty(value) ? null : value;
            if (normalized == _value)
                return;
            this.RaiseAndSetIfChanged(ref _value, normalized);
            onChanged();
        }
    }
}
