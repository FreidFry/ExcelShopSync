using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Ui.ModelView.Models.ShopManager;

/// <summary>
/// Подбирает формат по образцу даты и находит в формате вероятные ошибки. Ничего не запрещает: форматы у площадок
/// бывают любые, поэтому ошибки — только подсказка.
/// </summary>
public static partial class DateFormatAnalyzer
{
    private const int MaxSampleLength = 40;

    // Порядок дня, месяца и года. Первым — привычный здесь: при неоднозначной дате он будет первым в списке.
    private static readonly string[] Orders = ["dMy", "yMd", "Mdy", "ydM"];

    // Даты без разделителей: сколько цифр — такие и форматы.
    private static readonly string[] CompactFormats =
    [
        "yyyyMMdd",
        "ddMMyyyy",
        "MMddyyyy",
        "yyyyMMddHHmmss",
        "ddMMyyyyHHmmss",
        "yyyyMMddHHmm",
        "ddMMyyyyHHmm",
        "ddMMyy",
        "yyMMdd",
    ];

    [GeneratedRegex(@"\d+|\p{L}+|.")]
    private static partial Regex Tokens();

    // Часовой пояс в конце: 2026-03-05T10:15:00+02:00.
    [GeneratedRegex(@"(?<=:\d\d(\.\d+)?)[+-]\d\d:\d\d$")]
    private static partial Regex Offset();

    // Текст в кавычках и после «\» в дате выводится как есть.
    [GeneratedRegex(@"'[^']*'?|""[^""]*""?|\\.?")]
    private static partial Regex Literal();

    /// <summary>Форматы, в которых записана дата-образец; обычно один, несколько — если день не отличить от месяца.</summary>
    public static IReadOnlyList<string> Detect(string? sample)
    {
        var text = sample?.Trim() ?? string.Empty;
        if (text.Length is 0 or > MaxSampleLength)
            return [];

        var offset = Offset().Match(text);
        var body = offset.Success ? text[..offset.Index] : text;
        var ending = offset.Success ? "zzz" : string.Empty;
        var tokens = Tokens().Matches(body).Select(m => m.Value).ToList();

        var formats = Orders
            .Select(order => BuildSeparated(tokens, order))
            .Concat(CompactFormats.Select(compact => BuildCompact(tokens, compact)))
            .OfType<string>()
            .Select(format => format + ending)
            .Distinct()
            .Where(format => Fits(text, format))
            .ToList();

        // Год впереди, а за ним день — так почти не пишут: предлагаем, только если иначе дата не читается.
        if (formats.Any(f => f.IndexOf('M') < f.IndexOf('d') || f.IndexOf('y') > 0))
            formats.RemoveAll(f => f.IndexOf('y') == 0 && f.IndexOf('d') < f.IndexOf('M'));
        return formats;
    }

    /// <summary>Ключ подсказки и её параметр или <c>null</c>, если формат выглядит обычным.</summary>
    public static (string Key, string? Value)? FindProblem(string? format)
    {
        // Одна буква — готовый формат .NET («d» — короткая дата), к нему правила ниже не относятся.
        if (string.IsNullOrWhiteSpace(format) || format.Length == 1)
            return null;

        var letters = Literal().Replace(format, string.Empty);
        bool Has(char c) => letters.Contains(c);

        // Самая частая ошибка: dd.mm.yyyy пишет в файл минуты вместо месяца.
        if (Has('m') && !Has('M'))
            return ("DateHintMinutes", null);
        // T и Z в форматах вида 2026-03-05T10:15:00Z стоят намеренно.
        if (letters.FirstOrDefault(c => char.IsAsciiLetter(c) && !"dMyHhmsftzKgFTZ".Contains(c)) is var unknown and not '\0')
            return ("DateHintLetter", unknown.ToString());
        if ((Has('H') || Has('h')) && !Has('m') && letters.IndexOf('M') != letters.LastIndexOf('M') && letters.LastIndexOf('M') > letters.IndexOfAny(['H', 'h']))
            return ("DateHintMonthTwice", null);
        if (Has('h') && !Has('H') && !Has('t'))
            return ("DateHintHalfDay", null);
        if (!Has('d') || !Has('M') || !Has('y'))
            return ("DateHintMissing", null);
        return null;
    }

    private static string? BuildSeparated(List<string> tokens, string order)
    {
        const string timeParts = "Hmsf";
        var dateNumbers = tokens.Where(t => char.IsAsciiDigit(t[0]) || IsMonthName(t)).Take(3).ToList();
        if (dateNumbers.Count < 3)
            return null;
        // «5.12.2026»: месяц из двух цифр, но день без нуля — значит, нули не пишутся вовсе.
        var noZeros =
            dateNumbers.Any(t => t.Length == 1 && char.IsAsciiDigit(t[0])) && !dateNumbers.Any(t => t.Length == 2 && t[0] == '0');

        var format = new StringBuilder();
        var part = 0;
        foreach (var token in tokens)
        {
            if (char.IsAsciiDigit(token[0]))
            {
                var role = part < 3 ? order[part]
                    : part - 3 < timeParts.Length ? timeParts[part - 3]
                    : '\0';
                part++;
                if (Digits(role, token, noZeros) is not { } digits)
                    return null;
                format.Append(digits);
            }
            else if (IsMonthName(token) && part < 3)
            {
                if (order[part++] != 'M')
                    return null;
                format.Append(token.Length == 3 ? "MMM" : "MMMM");
            }
            else if (part > 3 && token.ToUpperInvariant() is "AM" or "PM")
                format.Replace('H', 'h').Append("tt");
            else
                format.Append(Quote(token));
        }
        return part < 3 ? null : format.ToString();
    }

    // Дата — первое же число, а время может идти следом обычным образом: «20260305 10:15».
    private static string? BuildCompact(List<string> tokens, string compact)
    {
        if (tokens.Count == 0 || tokens[0].Length != compact.Length || !char.IsAsciiDigit(tokens[0][0]))
            return null;

        var format = new StringBuilder(compact);
        var time = compact.Contains('H') ? string.Empty : "Hmsf";
        var part = 0;
        foreach (var token in tokens.Skip(1))
        {
            if (!char.IsAsciiDigit(token[0]))
                format.Append(Quote(token));
            else if (part < time.Length && Digits(time[part++], token, false) is { } digits)
                format.Append(digits);
            else
                return null;
        }
        return format.ToString();
    }

    private static string? Digits(char role, string digits, bool noZeros) =>
        (role, digits.Length) switch
        {
            ('y', 4) => "yyyy",
            ('y', 2) => "yy",
            ('d' or 'M', 1 or 2) => new string(role, noZeros ? 1 : digits.Length),
            ('H' or 'm' or 's', 1 or 2) => new string(role, digits.Length),
            ('f', <= 7) => new string('f', digits.Length),
            _ => null,
        };

    private static string Quote(string token) =>
        token is "T" || !char.IsLetter(token[0]) && token is not ("'" or "\"" or "\\" or "%") ? token : $"'{token.Replace("'", "''")}'";

    private static bool IsMonthName(string token)
    {
        var names = CultureInfo.InvariantCulture.DateTimeFormat;
        return token.Length >= 3
            && names.AbbreviatedMonthNames.Concat(names.MonthNames).Contains(token, StringComparer.OrdinalIgnoreCase);
    }

    private static bool Fits(string sample, string format)
    {
        // Дату, записанную по такому формату, должно быть видно в файле точно так же, иначе формат не тот.
        var culture = CultureInfo.InvariantCulture;
        return DateTimeOffset.TryParseExact(sample, format, culture, DateTimeStyles.AssumeLocal, out var date)
            && date.Year is >= 2000 and < 2100
            && string.Equals(date.ToString(format, culture), sample, StringComparison.OrdinalIgnoreCase);
    }
}
