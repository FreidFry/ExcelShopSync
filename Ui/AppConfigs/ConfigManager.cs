using System.Text.Json;
using Core;
using Core.Helpers;
using Core.Interfaces.Common;

namespace Ui.AppConfigs;

/// <summary>
/// Единственный владелец настроек: читает settings.json при создании, отдаёт один общий
/// экземпляр <see cref="Current"/> (он же зарегистрирован как <see cref="IAppSettings"/>)
/// и при сохранении обновляет его, чтобы изменения сразу видели все сервисы.
/// </summary>
public sealed class ConfigManager : IConfigurationManager
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private readonly IAppPathsProvider _appPathsProvider;
    private readonly ILogger _logger;
    private readonly AppSettings _current;

    public ConfigManager(IAppPathsProvider appPathsProvider, ILogger logger)
    {
        _appPathsProvider = appPathsProvider;
        _logger = logger;
        _current = new AppSettings(appPathsProvider);

        var loaded = ReadFile();
        if (loaded != null)
            _current.CopyFrom(loaded);
    }

    public event Action<IAppSettings>? OnSettingsApplied;

    public IAppSettings Current => _current;

    public IAppSettings Load()
    {
        var draft = new AppSettings(_appPathsProvider);
        draft.CopyFrom(_current);
        return draft;
    }

    public bool SaveSettings(IAppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var saved = true;
        try
        {
            // Сначала применяем к общему экземпляру (с нормализацией значений), затем пишем его.
            if (!ReferenceEquals(settings, _current))
                _current.CopyFrom(settings);

            Directory.CreateDirectory(Path.GetDirectoryName(_appPathsProvider.SettingsFilePath)!);
            var json = JsonSerializer.Serialize(_current, WriteOptions);
            SafeFile.WriteAllText(_appPathsProvider.SettingsFilePath, json);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error saving settings: {ex}");
            saved = false;
        }

        // Настройки уже применены, даже если не записались: до закрытия программы они действуют.
        try
        {
            OnSettingsApplied?.Invoke(_current);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error applying settings: {ex}");
        }
        return saved;
    }

    private AppSettings? ReadFile()
    {
        var path = _appPathsProvider.SettingsFilePath;
        if (!File.Exists(path))
            return null;

        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path));
        }
        catch (Exception ex)
        {
            _logger.LogError($"Cannot read settings, using defaults: {ex.Message}");
            SetAside(path);
            return null;
        }
    }

    // Программа должна открыться и там, где копию сохранить нельзя (например, файл занят).
    private void SetAside(string path)
    {
        try
        {
            SafeFile.SetAside(path);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Cannot keep broken settings: {ex.Message}");
        }
    }
}
