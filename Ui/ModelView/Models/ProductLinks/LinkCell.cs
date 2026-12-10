using ReactiveUI;

namespace Ui.ModelView.Models.ProductLinks;

/// <summary>Ячейка таблицы связей.</summary>
/// <param name="shop">Магазин; <c>null</c> — колонка основного артикула.</param>
public class LinkCell(LinkRow row, string? shop, string? value) : ReactiveObject
{
    private string? _value = string.IsNullOrWhiteSpace(value) ? null : value;

    public string? Shop { get; } = shop;
    public bool IsMaster => Shop is null;

    public string? Value
    {
        get => _value;
        set
        {
            // Пробелы по краям при вставке из Excel незаметны, но артикул с ними не найдётся.
            var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (normalized == _value)
                return;
            var previous = _value;
            SetSilently(normalized);
            row.OnEdited(this, previous);
        }
    }

    /// <summary>Меняет значение без сохранения — для возврата прежнего после неудачной правки.</summary>
    public void SetSilently(string? value)
    {
        _value = value;
        this.RaisePropertyChanged(nameof(Value));
    }
}
