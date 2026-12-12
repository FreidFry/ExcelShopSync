namespace Core.Interfaces.Common;

public interface IConfigurationManager
{
    /// <summary>Текущие настройки приложения: один экземпляр на всё приложение.</summary>
    IAppSettings Current { get; }

    /// <summary>Копия текущих настроек для редактирования (например, в окне настроек).</summary>
    IAppSettings Load();

    /// <returns><c>false</c> — настройки действуют, но записать их не удалось: после перезапуска вернутся прежние.</returns>
    bool SaveSettings(IAppSettings settings);

    event Action<IAppSettings>? OnSettingsApplied;
}
