using System.Globalization;
using System.Text.RegularExpressions;
using Localization;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace Ui.ModelView.Models.ShopManager;

/// <summary>
/// Конструктор формата даты: подбирает его по дате из файла магазина, собирает по частям или берёт готовый.
/// Сам формат хранит <see cref="ShopTemplateEditor"/>.
/// </summary>
public partial class DateFormatBuilder : ReactiveObject
{
    private static readonly string[] ReadyFormats =
    [
        "dd.MM.yyyy",
        "dd.MM.yyyy HH:mm",
        "yyyy-MM-dd",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss",
        "dd/MM/yyyy",
        "MM/dd/yyyy",
        "yyyyMMdd",
    ];

    private readonly Func<string, string> _localize;
    private readonly Func<string?> _getFormat;
    private readonly Action<string?> _setFormat;

    private string? _sample;

    public DateFormatBuilder(Func<string, string> localize, Func<string?> getFormat, Action<string?> setFormat)
    {
        _localize = localize;
        _getFormat = getFormat;
        _setFormat = setFormat;

        Parts =
        [
            new("dd", localize("PartDay")),
            new("MM", localize("PartMonth")),
            new("yyyy", localize("PartYear")),
            new("HH", localize("PartHour")),
            new("mm", localize("PartMinute")),
            new("ss", localize("PartSecond")),
            new("d", localize("PartDayShort")),
            new("M", localize("PartMonthShort")),
            new("yy", localize("PartYearShort")),
        ];
        Separators =
        [
            new(".", "."),
            new("-", "-"),
            new("/", "/"),
            new(":", ":"),
            new(" ", localize("PartSpace")),
            new("T", "T"),
        ];
        Ready = [.. ReadyFormats.Select(f => new DateFormatOption(f, DateTime.Now.ToString(f, CultureInfo.InvariantCulture)))];
    }

    public IReadOnlyList<DateFormatPart> Parts { get; }
    public IReadOnlyList<DateFormatPart> Separators { get; }
    public IReadOnlyList<DateFormatOption> Ready { get; }

    [Reactive]
    public partial bool IsOpen { get; set; }

    /// <summary>Форматы, подошедшие к образцу, если их несколько; единственный сразу становится форматом шаблона.</summary>
    [Reactive]
    public partial IReadOnlyList<DateFormatOption> Candidates { get; private set; } = [];

    /// <summary>Что удалось понять по образцу.</summary>
    [Reactive]
    public partial string? SampleHint { get; private set; }

    /// <summary>Дата, скопированная пользователем из файла магазина.</summary>
    public string? Sample
    {
        get => _sample;
        set
        {
            if (value == _sample)
                return;
            this.RaiseAndSetIfChanged(ref _sample, value);
            DetectFormat();
        }
    }

    private void DetectFormat()
    {
        var formats = DateFormatAnalyzer.Detect(Sample);
        Candidates = formats.Count > 1 ? [.. formats.Select(f => new DateFormatOption(f, Meaning(f)))] : [];
        if (formats.Count == 1)
            _setFormat(formats[0]);

        SampleHint =
            string.IsNullOrWhiteSpace(Sample) ? null
            : formats.Count == 0 ? _localize("SampleUnknown")
            : formats.Count == 1 ? string.Format(_localize("SampleFound"), Meaning(formats[0]))
            : _localize("SampleAmbiguous");
    }

    // Дата словами на языке программы: по ней сразу видно, где день, а где месяц.
    private string Meaning(string format) =>
        DateTime
            .ParseExact(Sample!.Trim(), format, CultureInfo.InvariantCulture)
            .ToString("D", Loc.Instance.Culture);

    [ReactiveCommand]
    private void Toggle() => IsOpen = !IsOpen;

    [ReactiveCommand]
    private void Append(string text) => _setFormat(_getFormat() + text);

    [ReactiveCommand]
    private void Use(string format) => _setFormat(format);

    [ReactiveCommand]
    private void RemoveLast() => _setFormat(LastPart().Replace(_getFormat() ?? string.Empty, string.Empty, 1));

    [ReactiveCommand]
    private void Clear() => _setFormat(null);

    // Последняя часть целиком: «yyyy», текст в кавычках или один знак.
    [GeneratedRegex(@"('[^']*'|([A-Za-z])\2*|.)$")]
    private static partial Regex LastPart();
}
