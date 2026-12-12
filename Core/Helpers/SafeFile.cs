namespace Core.Helpers
{
    /// <summary>Запись файлов с данными пользователя так, чтобы сбой не оставил без них.</summary>
    public static class SafeFile
    {
        /// <summary>Пишет через временный файл: при сбое посередине прежний вариант остаётся целым.</summary>
        public static void WriteAllText(string path, string text)
        {
            var temp = path + ".tmp";
            File.WriteAllText(temp, text);
            File.Move(temp, path, overwrite: true);
        }

        /// <summary>
        /// Откладывает нечитаемый файл рядом как <c>.bad</c>: следующее сохранение затёрло бы его,
        /// и восстановить данные вручную было бы уже нельзя.
        /// </summary>
        public static void SetAside(string path) => File.Copy(path, path + ".bad", overwrite: true);
    }
}
