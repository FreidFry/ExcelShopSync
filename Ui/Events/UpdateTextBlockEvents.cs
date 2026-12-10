using Avalonia.Controls;

namespace Ui.Events
{
    /// <summary>
    /// Обновление текста TextBlock по ключу из любого места кода (например, имя выбранного файла),
    /// без ссылки на сам контрол.
    /// </summary>
    public static class UpdateTextBlockEvents
    {
        public static event Action<string, string>? OnTextUpdate;

        public static void UpdateText(string key, string? newText)
        {
            OnTextUpdate?.Invoke(key, newText ?? string.Empty);
        }

        public static void RegistrationTextBlockEvent(string key, TextBlock textBlock)
        {
            OnTextUpdate += (targetKey, text) =>
            {
                if (targetKey == key)
                    textBlock.Text = text;
            };
        }
    }
}
