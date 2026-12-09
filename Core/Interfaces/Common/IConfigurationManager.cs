namespace Core.Interfaces.Common;

public interface IConfigurationManager
{
    /// <summary>Текущие настройки приложения: один экземпляр на всё приложение.</summary>
    IAppSettings Current { get; }

    /// <summary>Копия текущих настроек для редактирования (например, в окне настроек).</summary>
    IAppSettings Load();

    void SaveSettings(IAppSettings settings);

    event Action<IAppSettings>? OnSettingsApplied;
}
