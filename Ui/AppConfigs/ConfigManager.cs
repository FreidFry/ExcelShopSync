using System.Reflection;
using System.Text.Json;
using Core;
using Core.Interfaces.Common;

namespace Ui.AppConfigs;

public sealed class ConfigManager(IAppSettings defaultSettings, IAppPathsProvider appPathsProvider) : IConfigurationManager
{
    public event Action<IAppSettings>? OnSettingsApplied;

    public IAppSettings Load()
    {
        if (!File.Exists(appPathsProvider.SettingsFilePath))
            return defaultSettings;
        try
        {
            var json = File.ReadAllText(appPathsProvider.SettingsFilePath);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json);

            return loaded == null ? defaultSettings : Merge((AppSettings)defaultSettings, loaded);
        }
        catch
        {
            return defaultSettings;
        }
    }

    public void SaveSettings(IAppSettings settings)
    {
        try
        {
            var json = JsonSerializer.Serialize(
                settings,
                new JsonSerializerOptions { WriteIndented = true }
            );
            File.WriteAllText(appPathsProvider.SettingsFilePath, json);

            OnSettingsApplied?.Invoke(settings);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error saving settings: {ex.Message}");
        }
    }

    private static AppSettings Merge(AppSettings defaults, AppSettings loaded)
    {
        var result = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(defaults))!;

        foreach (
            var prop in typeof(AppSettings).GetProperties(
                BindingFlags.Public | BindingFlags.Instance
            )
        )
        {
            if (!prop.CanRead || !prop.CanWrite)
                continue;

            var loadedValue = prop.GetValue(loaded);
            var defaultValue = prop.GetValue(defaults);

            object? finalValue;

            if (loadedValue == null)
                finalValue = defaultValue;
            else if (prop.PropertyType == typeof(string))
                finalValue = string.IsNullOrWhiteSpace((string?)loadedValue)
                    ? defaultValue
                    : loadedValue;
            else
                finalValue = loadedValue;

            prop.SetValue(result, finalValue);
        }

        return result;
    }
}
