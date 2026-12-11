using System.Collections.ObjectModel;
using System.Globalization;
using Core.Consts;
using Core.Entity;
using ReactiveUI;
using Ui.Extensions;

namespace Ui.ModelView.Models.ShopManager;

/// <summary>
/// Открытый на редактирование шаблон. Сам <see cref="ShopTemplate"/> не уведомляет об изменениях,
/// поэтому окно работает с этой моделью, а шаблон собирается из неё при сохранении (<see cref="Build"/>).
/// </summary>
public class ShopTemplateEditor : ReactiveObject
{
    private readonly Func<string, string> _localize;
    private readonly Action _onChanged;

    private string _name;
    private string? _dateFormat;

    /// <param name="localize">Строка окна по ключу.</param>
    /// <param name="onChanged">Вызывается на каждую правку пользователя.</param>
    public ShopTemplateEditor(ShopTemplate template, Func<string, string> localize, Action onChanged)
    {
        _localize = localize;
        _onChanged = () =>
        {
            this.RaisePropertyChanged(nameof(Summary));
            onChanged();
        };
        _name = template.Name;
        _dateFormat = string.IsNullOrEmpty(template.DataFormat) ? null : template.DataFormat;

        var texts = new ColumnFieldTexts(
            localize("NotUsed"),
            localize("ArticleRequired"),
            localize("HeaderMissing")
        );
        ColumnField Field(string key, string labelKey, string? value, bool required = false) =>
            new(key, localize(labelKey), value?.Trim(), required, texts, _onChanged);
        StatusField Status(string key) =>
            new(key, localize(key), template.AvailabilityMap.GetValueOrDefault(key), _onChanged);

        Article = Field(ConstColumn.Article, "Article", template.Article, required: true);
        Columns =
        [
            Field(ConstColumn.Price, "Price", template.Price),
            Field(ConstColumn.PriceOld, "OldPrice", template.OldPrice),
            Field(ConstColumn.Availability, "Availability", template.Availability),
            Field(ConstColumn.Quantity, "Quantity", template.Quantity),
        ];
        Discounts =
        [
            Field(ConstColumn.Discount, "Discount", template.Discount),
            Field(ConstColumn.DiscountFrom, "DiscountStart", template.DiscountDateStart),
            Field(ConstColumn.DiscountTo, "DiscountEnd", template.DiscountDateEnd),
        ];
        Statuses =
        [
            Status(ConstAvailability.InStock),
            Status(ConstAvailability.OnOrder),
            Status(ConstAvailability.OutOfStock),
            Status(ConstAvailability.ReadyToGo),
        ];

        Headers.AddRange(template.UnmappedHeaders);
        UpdateHeaders();
    }

    public ColumnField Article { get; }
    public IReadOnlyList<ColumnField> Columns { get; }
    public IReadOnlyList<ColumnField> Discounts { get; }
    public IReadOnlyList<StatusField> Statuses { get; }

    /// <summary>Заголовки, по которым программа узнаёт файл этого магазина.</summary>
    public ObservableCollection<string> Headers { get; } = [];

    private IEnumerable<ColumnField> AllColumns => [Article, .. Columns, .. Discounts];

    public string Name
    {
        get => _name;
        set => this.RaiseAndSetIfChanged(ref _name, value);
    }

    public bool HasHeaders => Headers.Count > 0;

    public string HeadersTitle => $"{_localize("AllColumnList")} ({Headers.Count})";

    /// <summary>«Заполнено колонок: 5 из 8» — видно, насколько шаблон готов, не листая страницу.</summary>
    public string Summary =>
        string.Format(
            _localize("Summary"),
            AllColumns.Count(c => c.Value is not null),
            AllColumns.Count()
        );

    public string? DateFormat
    {
        get => _dateFormat;
        set
        {
            var normalized = string.IsNullOrEmpty(value) ? null : value;
            if (normalized == _dateFormat)
                return;
            this.RaiseAndSetIfChanged(ref _dateFormat, normalized);
            this.RaisePropertyChanged(nameof(DatePreview));
            this.RaisePropertyChanged(nameof(IsDateInvalid));
            _onChanged();
        }
    }

    public bool IsDateInvalid => DateFormat is not null && FormatToday() is null;

    /// <summary>Сегодняшняя дата в этом формате — чтобы сразу было видно, что получится в файле.</summary>
    public string? DatePreview =>
        DateFormat is null ? null
        : FormatToday() is { } today ? string.Format(_localize("DatePreview"), today)
        : _localize("DateInvalid");

    public void ReplaceHeaders(IEnumerable<string> headers)
    {
        List<string> list = [.. headers.Distinct()];
        Headers.Clear();
        Headers.AddRange(list);
        UpdateHeaders();
        _onChanged();
    }

    public void RemoveHeader(string header)
    {
        if (!Headers.Remove(header))
            return;
        UpdateHeaders();
        _onChanged();
    }

    public ShopTemplate Build()
    {
        string? Value(string key) => AllColumns.First(c => c.Key == key).Value;

        return new ShopTemplate
        {
            Name = Name,
            UnmappedHeaders = [.. Headers],
            AvailabilityMap = Statuses.ToDictionary(s => s.Key, s => s.Value),
            DataFormat = DateFormat,
            Article = Value(ConstColumn.Article),
            Price = Value(ConstColumn.Price),
            OldPrice = Value(ConstColumn.PriceOld),
            Availability = Value(ConstColumn.Availability),
            Quantity = Value(ConstColumn.Quantity),
            Discount = Value(ConstColumn.Discount),
            DiscountDateStart = Value(ConstColumn.DiscountFrom),
            DiscountDateEnd = Value(ConstColumn.DiscountTo),
        };
    }

    private void UpdateHeaders()
    {
        foreach (var column in AllColumns)
            column.SetHeaders(Headers);
        this.RaisePropertyChanged(nameof(HasHeaders));
        this.RaisePropertyChanged(nameof(HeadersTitle));
    }

    private string? FormatToday()
    {
        try
        {
            return DateTime.Now.ToString(DateFormat, CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
