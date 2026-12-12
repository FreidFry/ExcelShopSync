using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace Localization;

/// <summary>
/// Источник строк для XAML (<c>{local:Loc Файл.Ключ}</c>). Один экземпляр: при смене языка
/// <see cref="Culture"/> заставляет все привязки перечитать строки.
/// </summary>
public class Loc : INotifyPropertyChanged
{
    // Потокобезопасный: строки читают и модели списка задач, в тестах — параллельно.
    private readonly ConcurrentDictionary<string, ResourceManager> _cache = new();

    public static Loc Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Язык программы. Хранится отдельно от культуры потока: та, изменённая внутри асинхронной команды,
    /// после команды возвращается к прежней, и часть сообщений оставалась на старом языке.
    /// </summary>
    public CultureInfo Culture
    {
        get => _culture ?? CultureInfo.CurrentUICulture;
        set
        {
            _culture = value;
            Refresh();
        }
    }

    private CultureInfo? _culture;

    private void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    public string this[string fullKey]
    {
        get
        {
            var parts = fullKey.Split('.');
            if (parts.Length != 2)
                return $"[{fullKey}]";

            var rm = GetManager(parts[0]);

            return rm.GetString(parts[1], Culture)
                ?? rm.GetString(parts[1], CultureInfo.InvariantCulture)
                // Ключ в скобках вместо пустоты — чтобы потерянную строку было видно в интерфейсе.
                ?? $"[{parts[1]}]";
        }
    }

    private ResourceManager GetManager(string baseName) =>
        _cache.GetOrAdd(baseName, LocalizationResourceCatalog.GetManager);
}
