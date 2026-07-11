namespace Core.Interfaces.Common;

public interface IConfigurationManager
{
    IAppSettings Load();

    void SaveSettings(IAppSettings settings);

    event Action<IAppSettings>? OnSettingsApplied;
}
