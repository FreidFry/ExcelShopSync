using System.Text.Json.Serialization;
using Avalonia.Styling;
using Core.Enums;
using Core.Helpers;
using Core.Interfaces.Common;

namespace Core;

public class AppSettings(IAppPathsProvider appPathsProvider) : IAppSettings
{
    // Для десериализации: путь к БД по умолчанию потом подставляет CopyFrom.
    [JsonConstructor]
    internal AppSettings() : this(null!) { }

    private string _languageCode = "";

    /// <summary>Код культуры; пустая строка — язык системы. Хранится строкой, а не enum, ради читаемого JSON.</summary>
    public string LanguageCode
    {
        get => _languageCode;
        set => _languageCode = value ?? string.Empty;
    }

    [JsonIgnore]
    public LanguaguesEnum.SupportedLanguagues Language
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_languageCode))
                return LanguaguesEnum.SupportedLanguagues.Automatic;
            return EnumHelper.GetEnumValueFromAttribute(_languageCode);
        }
        set =>
            _languageCode =
                value == LanguaguesEnum.SupportedLanguagues.Automatic
                    ? string.Empty
                    : value.GetLangCode();
    }

    public string DataBasePath { get; set; } = DefaultDataBasePath(appPathsProvider);

    public bool CreateNewFileWhileSave { get; set; } = true;

    public bool AutoCheckUpdate { get; set; } = true;
    // «Ещё не проверяли»: с сегодняшней датой автопроверка откладывалась при каждом запуске.
    public DateTime LastUpdateCheck { get; set; } = DateTime.MinValue;
    public ThemeVariant ThemeVariant { get; set; } = ThemeVariant.Default;

    public event Action? SettingsChanged;

    /// <summary>
    /// Копирует значения из <paramref name="other"/> и сообщает подписчикам об изменении.
    /// Пустой путь к БД заменяется путём по умолчанию, тема приводится к встроенным значениям.
    /// </summary>
    public void CopyFrom(IAppSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);

        LanguageCode = other.LanguageCode;
        DataBasePath = string.IsNullOrWhiteSpace(other.DataBasePath)
            ? DefaultDataBasePath(appPathsProvider)
            : other.DataBasePath;
        CreateNewFileWhileSave = other.CreateNewFileWhileSave;
        AutoCheckUpdate = other.AutoCheckUpdate;
        LastUpdateCheck = other.LastUpdateCheck;
        ThemeVariant = NormalizeTheme(other.ThemeVariant);

        SettingsChanged?.Invoke();
    }

    private static string DefaultDataBasePath(IAppPathsProvider? paths) =>
        paths?.AppStorageRootPath ?? string.Empty;

    // После чтения из JSON тема — новый объект с тем же ключом; возвращаем встроенный.
    private static ThemeVariant NormalizeTheme(ThemeVariant? theme) =>
        theme?.Key?.ToString() switch
        {
            nameof(ThemeVariant.Light) => ThemeVariant.Light,
            nameof(ThemeVariant.Dark) => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
}
