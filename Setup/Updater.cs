using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.InteropServices;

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
                Directory.CreateDirectory(finalDir);

                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                    UnpackZip(archive, finalDir);
                else
                    UnpackTarGz(archive, finalDir);

                // Архив удаляем только после успешной распаковки, чтобы при сбое
                // его можно было распаковать вручную.
                File.Delete(archive);
            }
            catch (Exception ex)
            {
                WriteError(finalDir, archive, ex);
            }

            Process.Start(new ProcessStartInfo { FileName = executable, UseShellExecute = true });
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

        private static void UnpackZip(string archive, string targetDir)
        {
            // ZipFile сам отклоняет записи, выходящие за пределы targetDir.
            ZipFile.ExtractToDirectory(archive, targetDir, true);
        }

        private static void UnpackTarGz(string archive, string targetDir)
        {
            var root = Path.GetFullPath(targetDir);
            if (!root.EndsWith(Path.DirectorySeparatorChar))
                root += Path.DirectorySeparatorChar;

            using var fs = File.OpenRead(archive);
            using var gzip = new GZipStream(fs, CompressionMode.Decompress);
            using var tar = new TarReader(gzip);
            while (tar.GetNextEntry() is { } entry)
            {
                // Защита от "tar slip": запись с ../ или абсолютным путём не должна
                // попасть за пределы папки программы.
                var fullPath = Path.GetFullPath(Path.Combine(root, entry.Name));
                if (!fullPath.StartsWith(root, StringComparison.Ordinal))
                    throw new InvalidDataException($"Archive entry outside target directory: {entry.Name}");

                switch (entry.EntryType)
                {
                    case TarEntryType.Directory:
                        Directory.CreateDirectory(fullPath);
                        break;
                    case TarEntryType.RegularFile:
                    case TarEntryType.V7RegularFile:
                        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                        entry.ExtractToFile(fullPath, overwrite: true);
                        break;
                    // Ссылки и прочие типы записей пропускаем: в нашем архиве их нет,
                    // а символическая ссылка позволила бы писать за пределы папки.
                }
            }
        }

        private static void WriteError(string targetDir, string archive, Exception ex)
        {
            try
            {
                var logPath = Path.Combine(targetDir, "update-error.log");
                File.AppendAllText(
                    logPath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Update from {archive} failed:{Environment.NewLine}{ex}{Environment.NewLine}"
                );
            }
            catch
            {
                // Записать ошибку негде: просто запускаем приложение.
            }
        }
    }
}
