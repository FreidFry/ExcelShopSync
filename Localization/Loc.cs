using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace Localization;

/// <summary>
/// Источник строк для XAML (<c>{local:Loc Файл.Ключ}</c>). Один экземпляр: при смене языка
/// <see cref="Refresh"/> заставляет все привязки перечитать строки.
/// </summary>
public class Loc : INotifyPropertyChanged
{
    // Потокобезопасный: строки читают и модели списка задач, в тестах — параллельно.
    private readonly ConcurrentDictionary<string, ResourceManager> _cache = new();

    public static Loc Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    public string this[string fullKey]
    {
        get
        {
            var parts = fullKey.Split('.');
            if (parts.Length != 2)
                return $"[{fullKey}]";

            var rm = GetManager(parts[0]);

            return rm.GetString(parts[1], CultureInfo.CurrentUICulture)
                ?? rm.GetString(parts[1], CultureInfo.InvariantCulture)
                // Ключ в скобках вместо пустоты — чтобы потерянную строку было видно в интерфейсе.
                ?? $"[{parts[1]}]";
        }
    }

    private ResourceManager GetManager(string baseName) =>
        _cache.GetOrAdd(baseName, LocalizationResourceCatalog.GetManager);
}
