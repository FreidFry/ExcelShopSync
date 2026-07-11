using Avalonia.Styling;
using Core.Enums;

namespace Core.Interfaces.Common;

public interface IAppSettings
{
    void SaveSettings(IAppSettings settings);

    string LanguageCode { get; set; }

    LanguaguesEnum.SupportedLanguagues Language { get; set; }

    string DataBasePath { get; set; }

    bool CreateNewFileWhileSave { get; set; }

    bool AutoCheckUpdate { get; set; }

    DateTime LastUpdateCheck { get; set; }

    event Action? SettingsChanged;

    ThemeVariant ThemeVariant { get; set; }
}
