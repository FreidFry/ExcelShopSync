using System.Diagnostics;

namespace Setup
{
    public static class Updater
    {
        // args[0] - path to archive
        // args[1] - target directory
        // args[2] - name executable file to start after unpacking args[1]+args[2] = path to exe
        // args[3] - (optional) id of the application process to wait for
        public static void Main(string[] args)
        {
            if (args.Length < 3)
            {
                Console.WriteLine("Usage: Updater <archive> <targetDir> <executableFileName> [processId]");
                return;
            }

            var archive = args[0];
            var finalDir = args[1];
            var executable = Path.Combine(finalDir, args[2]);

            WaitForApplicationExit(args.Length > 3 ? args[3] : null);

            try
            {
                // Вид архива — по расширению, а не по ОС: так распаковка не зависит от того,
                // какой архив передало приложение.
                var isZip = archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
                UpdateInstaller.Install(archive, finalDir, isZip);

                // Архив удаляем только после успешной установки, чтобы при сбое
                // его можно было распаковать вручную.
                File.Delete(archive);
            }
            catch (Exception ex)
            {
                // Установка откатилась (или не началась): запускаем прежнюю версию,
                // а приложение при старте покажет пользователю, что обновление не удалось.
                WriteError(finalDir, UpdateInstaller.ErrorLogFileName, $"Update from {archive} failed", ex);
            }

            try
            {
                InstalledAppEntry.UpdateVersion(finalDir, executable);
            }
            catch (Exception ex)
            {
                // Отдельный файл: сама программа обновилась, устарела только надпись в списке приложений.
                WriteError(finalDir, "update-registry-error.log", "Updating the installed apps entry failed", ex);
            }

            try
            {
                Process.Start(new ProcessStartInfo { FileName = executable, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                // Отдельный файл: обновление при этом могло установиться, и приложение
                // не должно сообщать, что оно не удалось.
                WriteError(finalDir, "update-launch-error.log", $"Starting {executable} failed", ex);
            }
            Environment.Exit(0);
        }

        private static void WaitForApplicationExit(string? processId)
        {
            if (int.TryParse(processId, out var pid))
            {
                try
                {
                    using var process = Process.GetProcessById(pid);
                    process.WaitForExit(30_000);
                    return;
                }
                catch (ArgumentException)
                {
                    return; // Процесс уже завершился.
                }
            }

            // Старый вызов без id процесса: даём приложению время закрыться.
            Thread.Sleep(2000);
        }

        private static void WriteError(string targetDir, string logFileName, string message, Exception ex)
        {
            try
            {
                var logPath = Path.Combine(targetDir, logFileName);
                File.AppendAllText(
                    logPath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}:{Environment.NewLine}{ex}{Environment.NewLine}"
                );
            }
            catch
            {
                // Записать ошибку негде: просто запускаем приложение.
            }
        }
    }
}
