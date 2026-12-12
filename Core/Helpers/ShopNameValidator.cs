namespace Core.Helpers
{
    /// <summary>
    /// Имя магазина становится именем JSON-файла и колонки в БД,
    /// поэтому оно должно быть допустимым именем файла на любой ОС.
    /// </summary>
    public static class ShopNameValidator
    {
        private const int MaxLength = 100;

        // Явный список, а не Path.GetInvalidFileNameChars(): на Linux тот содержит
        // только '\0' и '/', а шаблоны должны переноситься между системами.
        private static readonly char[] InvalidChars = ['\\', '/', ':', '*', '?', '"', '<', '>', '|'];

        private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        public static bool IsValid(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;
            if (name != name.Trim() || name.Length > MaxLength)
                return false;
            if (name.EndsWith('.'))
                return false;
            if (name.IndexOfAny(InvalidChars) >= 0 || name.Any(char.IsControl))
                return false;
            return !ReservedNames.Contains(name);
        }
    }
}
