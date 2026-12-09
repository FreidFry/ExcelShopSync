using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Styling;
using Core.Enums;
using Core.Helpers;
using Core.Interfaces.Common;

namespace Core;

public class AppSettings(IAppPathsProvider appPathsProvider) : IAppSettings
{
    [JsonConstructor]
    internal AppSettings() : this(null!) { }

    private string _languageCode = "";

    public string LanguageCode
    {
        get => _languageCode;
        set => _languageCode = value;
    }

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

    public string DataBasePath { get; set; } = appPathsProvider?.AppStorageRootPath ?? string.Empty;

    public bool CreateNewFileWhileSave { get; set; } = true;

    public bool AutoCheckUpdate { get; set; } = true;
    public DateTime LastUpdateCheck { get; set; } = DateTime.Now.Date;
    public ThemeVariant ThemeVariant { get; set; }

    public event Action? SettingsChanged;

    public void SaveSettings(IAppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings);
        File.WriteAllText(appPathsProvider.SettingsFilePath, json);
        Reload();
        SettingsChanged?.Invoke();
    }

    private void Reload()
    {
        if (!File.Exists(appPathsProvider.SettingsFilePath))
            return;

        var json = File.ReadAllText(appPathsProvider.SettingsFilePath);
        var loaded = JsonSerializer.Deserialize<AppSettings>(json);

        if (loaded is not null)
        {
            Language = loaded.Language;
            DataBasePath = string.IsNullOrEmpty(loaded.DataBasePath)
                ? appPathsProvider.AppStorageRootPath
                : loaded.DataBasePath;
            CreateNewFileWhileSave = loaded.CreateNewFileWhileSave;
            AutoCheckUpdate = loaded.AutoCheckUpdate;
            LastUpdateCheck = loaded.LastUpdateCheck;
        }
    }
}
