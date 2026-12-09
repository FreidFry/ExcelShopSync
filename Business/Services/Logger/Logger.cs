using System.Runtime.CompilerServices;
using System.Text;
using Core.Interfaces.Common;

namespace Business.Services.Logger
{
    public class Logger : ILogger
    {
        private const int MaxLogFiles = 5;

        private readonly object _writeLock = new();
        private readonly string _logFilePath;

        public Logger(IAppPathsProvider appPathsProvider)
        {
            // Логи в папке пользователя: папка программы может быть недоступна для записи
            // (Program Files), а текущая рабочая папка зависит от способа запуска.
            _logFilePath = Init(Path.Combine(appPathsProvider.AppStorageRootPath, "Logs"));
        }

        private static string Init(string logDirectory)
        {
            Directory.CreateDirectory(logDirectory);

            // Удаляем старые логи по имени (в нём дата), оставляя место для нового.
            var logFiles = Directory
                .GetFiles(logDirectory, "Log_*.log")
                .OrderBy(Path.GetFileName, StringComparer.Ordinal)
                .ToList();
            while (logFiles.Count >= MaxLogFiles)
            {
                try
                {
                    File.Delete(logFiles[0]);
                }
                catch (IOException)
                {
                    // Файл занят другим экземпляром приложения: пропускаем.
                }
                logFiles.RemoveAt(0);
            }

            // Два экземпляра, запущенные в одну секунду, раньше падали на FileMode.CreateNew.
            var stamp = DateTime.Now.ToString("yy-MM-dd HH-mm-ss");
            var logPath = Path.Combine(logDirectory, $"Log_{stamp}.log");
            for (var i = 2; File.Exists(logPath); i++)
                logPath = Path.Combine(logDirectory, $"Log_{stamp}_{i}.log");

            return logPath;
        }

        public void Log(string message, string? pref = null)
        {
            var logEntry = $"{pref} [{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";

            try
            {
                lock (_writeLock)
                    File.AppendAllText(_logFilePath, logEntry + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Ошибка при записи в лог: " + ex.Message);
            }
        }

        public void LogError(
            string message,
            [CallerMemberName] string member = "",
            [CallerFilePath] string file = ""
        ) => Log("ERROR: " + message, $"{Path.GetFileNameWithoutExtension(file)}.{member}");

        public void LogInfo(string message) => Log("INFO: " + message);

        public void LogWarning(
            string message,
            [CallerMemberName] string member = "",
            [CallerFilePath] string file = ""
        ) => Log("WARNING: " + message, $"{Path.GetFileNameWithoutExtension(file)}.{member}");
    }
}
