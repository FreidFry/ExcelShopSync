using System.Globalization;
using System.Resources;
using Core.Interfaces.Common;

namespace Localization;

public class LocalizationService : ILocalizationService
{
    private readonly Dictionary<string, ResourceManager> _cache = [];

    public string GetString(string resourceFile, string key)
    {
        var rm = GetManager(resourceFile);
        return rm.GetString(key, CultureInfo.CurrentUICulture)
               ?? rm.GetString(key, CultureInfo.InvariantCulture)
               ?? $"[{key}]";
    }

    public string GetErrorString(string key) => GetString("Errors", key);

    public string GetMessageString(string key) => GetString("MessagesBox", key);

    private ResourceManager GetManager(string baseName)
    {
        if (!_cache.TryGetValue(baseName, out var rm))
        {
            rm = LocalizationResourceCatalog.GetManager(baseName);
            _cache[baseName] = rm;
        }

        return rm;
    }
}
