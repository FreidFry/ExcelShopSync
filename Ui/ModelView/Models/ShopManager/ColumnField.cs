using ReactiveUI;

namespace Ui.ModelView.Models.ShopManager;

/// <summary>Вариант в списке колонок: <c>Value == null</c> — «не используется».</summary>
public record HeaderOption(string? Value, string Title)
{
    public bool IsNone => Value is null;
}

/// <summary>Тексты поля колонки.</summary>
public record ColumnFieldTexts(string NotUsed, string Required, string NotInHeaders);

/// <summary>Одно поле шаблона: какой колонке файла соответствует логическое значение (артикул, цена, …).</summary>
public class ColumnField : ReactiveObject
{
    private readonly ColumnFieldTexts _texts;
    private readonly bool _isRequired;
    private readonly Action _onChanged;

    private IReadOnlyCollection<string> _headers = [];
    private HeaderOption _selected;

    public ColumnField(
        string key,
        string label,
        string? value,
        bool isRequired,
        ColumnFieldTexts texts,
        Action onChanged
    )
    {
        Key = key;
        Label = label;
        _isRequired = isRequired;
        _texts = texts;
        _onChanged = onChanged;
        // Пустая строка из старых шаблонов значит то же, что и отсутствие колонки.
        _selected = CreateOption(string.IsNullOrEmpty(value) ? null : value);
    }

    public string Key { get; }
    public string Label { get; }
    public IReadOnlyList<HeaderOption> Options { get; private set; } = [];
    public string? Value => _selected.Value;

    public HeaderOption? Selected
    {
        get => _selected;
        set
        {
            // null присылает сам список, когда ему меняют варианты. Если его принять,
            // колонка в шаблоне молча сотрётся; для «не используется» есть отдельный вариант.
            if (value is null || value == _selected)
                return;
            _selected = value;
            RaiseSelected();
            _onChanged();
        }
    }

    public string? Hint =>
        _isRequired && Value is null ? _texts.Required
        : Value is not null && _headers.Count > 0 && !_headers.Contains(Value) ? _texts.NotInHeaders
        : null;

    /// <summary>Обновляет варианты. Выбранное значение остаётся в списке, даже если такого заголовка больше нет.</summary>
    public void SetHeaders(IEnumerable<string> headers)
    {
        _headers = [.. headers];
        var value = Value;

        List<HeaderOption> options = [CreateOption(null)];
        if (value is not null && !_headers.Contains(value))
            options.Add(CreateOption(value));
        options.AddRange(_headers.Select(CreateOption));

        Options = options;
        _selected = options.First(o => o.Value == value);
        this.RaisePropertyChanged(nameof(Options));
        RaiseSelected();
    }

    private HeaderOption CreateOption(string? value) => new(value, value ?? _texts.NotUsed);

    private void RaiseSelected()
    {
        this.RaisePropertyChanged(nameof(Selected));
        this.RaisePropertyChanged(nameof(Hint));
    }
}

/// <summary>Как магазин записывает один из статусов наличия.</summary>
public class StatusField(string key, string label, string? value, Action onChanged) : ReactiveObject
{
    private string? _value = string.IsNullOrEmpty(value) ? null : value;

    public string Key { get; } = key;
    public string Label { get; } = label;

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
