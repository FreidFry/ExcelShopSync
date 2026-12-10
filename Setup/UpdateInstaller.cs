using System.Formats.Tar;
using System.IO.Compression;

namespace Setup;

/// <summary>
/// Установка обновления поверх папки программы «всё или ничего».
/// Архив сначала распаковывается во временную папку рядом с программой, затем файлы
/// по одному переносятся на место, а заменяемые — в папку резервной копии. При любой
/// ошибке перенесённое откатывается, и остаётся рабочая старая версия.
/// Файлы, которые были в прошлой версии, но исчезли из новой, удаляются: их список
/// хранится в манифесте установки.
/// </summary>
public static class UpdateInstaller
{
    public const string StagingDirName = ".update-staging";
    public const string BackupDirName = ".update-backup";
    public const string TrashDirName = ".update-trash";
    public const string ManifestFileName = ".update-manifest";
    public const string ErrorLogFileName = "update-error.log";

    /// <summary>Суффикс копии обновлятора, которая запускается на время обновления.</summary>
    public const string TempUpdaterSuffix = "_tmp";

    // Антивирус или индексатор может ненадолго держать только что закрытый файл.
    private const int MoveAttempts = 10;
    private static readonly TimeSpan MoveRetryDelay = TimeSpan.FromMilliseconds(500);

    public static void Install(string archivePath, string installDir, bool isZip)
    {
        installDir = Path.GetFullPath(installDir);
        var stagingDir = Path.Combine(installDir, StagingDirName);
        var backupDir = Path.Combine(installDir, BackupDirName);

        // Прошлое обновление могли прервать (выключили компьютер): сначала возвращаем
        // старую версию из его резервной копии, иначе программа останется смесью версий.
        RecoverInterruptedInstall(installDir);

        DeleteDirectory(stagingDir);
        Directory.CreateDirectory(stagingDir);
        try
        {
            InstallFromStaging(archivePath, installDir, stagingDir, backupDir, isZip);
        }
        finally
        {
            TryDeleteDirectory(stagingDir);
        }
    }

    private static void InstallFromStaging(
        string archivePath,
        string installDir,
        string stagingDir,
        string backupDir,
        bool isZip
    )
    {
        if (isZip)
            ExtractZip(archivePath, stagingDir);
        else
            ExtractTarGz(archivePath, stagingDir);

        var newFiles = Directory
            .EnumerateFiles(stagingDir, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(stagingDir, f))
            .ToList();
        if (newFiles.Count == 0)
            throw new InvalidDataException("Update archive is empty.");

        var newSet = new HashSet<string>(newFiles, PathComparer);
        var staleFiles = ReadManifest(installDir).Where(f => !newSet.Contains(f)).ToList();

        var journal = new List<(string RelPath, bool Installed, bool BackedUp)>();
        try
        {
            foreach (var rel in newFiles)
            {
                var target = Path.Combine(installDir, rel);
                var backedUp = false;
                if (File.Exists(target))
                {
                    MoveWithRetry(target, Path.Combine(backupDir, rel));
                    backedUp = true;
                }
                // Запись в журнал до переноса: если перенос упадёт, откат вернёт копию.
                journal.Add((rel, false, backedUp));
                MoveWithRetry(Path.Combine(stagingDir, rel), target);
                journal[^1] = (rel, true, backedUp);
            }

            foreach (var rel in staleFiles)
            {
                var target = Path.Combine(installDir, rel);
                if (!File.Exists(target))
                    continue;
                MoveWithRetry(target, Path.Combine(backupDir, rel));
                journal.Add((rel, false, true));
            }
        }
        catch (Exception ex)
        {
            try
            {
                Rollback(installDir, backupDir, journal);
            }
            catch (Exception rollbackEx)
            {
                throw new AggregateException("Update failed and rollback failed.", ex, rollbackEx);
            }
            throw;
        }

        // Пока папка резервной копии существует, установка считается незавершённой и при
        // следующем запуске откатится. Поэтому сначала одним переименованием убираем её
        // в «корзину» (это и есть момент фиксации), а удаляем уже потом: удаление может
        // упасть на середине, а наполовину удалённая копия при откате дала бы смесь версий.
        var trashDir = Path.Combine(installDir, TrashDirName);
        TryDeleteDirectory(trashDir);
        if (Directory.Exists(backupDir))
            Directory.Move(backupDir, trashDir);
        TryDeleteDirectory(trashDir);

        // Манифест после фиксации: если до него не дойдёт, в худшем случае при следующем
        // обновлении не удалятся какие-то устаревшие файлы, но версия останется целой.
        File.WriteAllLines(Path.Combine(installDir, ManifestFileName), newFiles);
        DeleteEmptyDirectories(installDir, staleFiles);
    }

    /// <summary>
    /// Возвращает файлы из резервной копии незавершённого обновления.
    /// </summary>
    public static void RecoverInterruptedInstall(string installDir)
    {
        var backupDir = Path.Combine(installDir, BackupDirName);
        if (!Directory.Exists(backupDir))
            return;

        foreach (var backup in Directory.EnumerateFiles(backupDir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(backupDir, backup);
            var target = Path.Combine(installDir, rel);
            if (File.Exists(target))
                File.Delete(target);
            MoveWithRetry(backup, target);
        }
        DeleteDirectory(backupDir);
    }

    private static void Rollback(
        string installDir,
        string backupDir,
        List<(string RelPath, bool Installed, bool BackedUp)> journal
    )
    {
        for (var i = journal.Count - 1; i >= 0; i--)
        {
            var (rel, installed, backedUp) = journal[i];
            var target = Path.Combine(installDir, rel);
            if (installed && File.Exists(target))
                File.Delete(target);
            if (backedUp)
                MoveWithRetry(Path.Combine(backupDir, rel), target);
        }
        DeleteDirectory(backupDir);
    }

    private static IEnumerable<string> ReadManifest(string installDir)
    {
        var path = Path.Combine(installDir, ManifestFileName);
        if (!File.Exists(path))
            return [];

        // Удалять разрешено только то, что лежит внутри папки программы:
        // повреждённый манифест не должен задеть чужие файлы.
        return File.ReadAllLines(path)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && IsInside(installDir, Path.Combine(installDir, l)))
            .Where(l => !IsServiceFile(l));
    }

    private static bool IsServiceFile(string rel)
    {
        var first = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        return first is StagingDirName or BackupDirName or TrashDirName or ManifestFileName
            || Path.GetFileNameWithoutExtension(first).EndsWith(TempUpdaterSuffix, StringComparison.Ordinal);
    }

    private static void ExtractZip(string archive, string targetDir)
    {
        var root = WithSeparator(Path.GetFullPath(targetDir));
        using var zip = ZipFile.OpenRead(archive);
        foreach (var entry in zip.Entries)
        {
            var fullPath = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!fullPath.StartsWith(root, PathComparison))
                throw new InvalidDataException($"Archive entry outside target directory: {entry.FullName}");

            // Запись-папка в zip заканчивается разделителем и не имеет имени файла.
            if (entry.Name.Length == 0)
            {
                Directory.CreateDirectory(fullPath);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            entry.ExtractToFile(fullPath, overwrite: true);
        }
    }

    private static void ExtractTarGz(string archive, string targetDir)
    {
        var root = WithSeparator(Path.GetFullPath(targetDir));

        using var fs = File.OpenRead(archive);
        using var gzip = new GZipStream(fs, CompressionMode.Decompress);
        using var tar = new TarReader(gzip);
        while (tar.GetNextEntry() is { } entry)
        {
            // Защита от "tar slip": запись с ../ или абсолютным путём не должна
            // попасть за пределы папки распаковки.
            var fullPath = Path.GetFullPath(Path.Combine(root, entry.Name));
            if (!fullPath.StartsWith(root, PathComparison) && fullPath != root.TrimEnd(Path.DirectorySeparatorChar))
                throw new InvalidDataException($"Archive entry outside target directory: {entry.Name}");

            switch (entry.EntryType)
            {
                case TarEntryType.Directory:
                    Directory.CreateDirectory(fullPath);
                    break;
                case TarEntryType.RegularFile:
                case TarEntryType.V7RegularFile:
                    Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                    // На Unix сохраняет права из архива, в том числе бит исполнения.
                    entry.ExtractToFile(fullPath, overwrite: true);
                    break;
                // Ссылки и прочие типы записей пропускаем: в нашем архиве их нет,
                // а символическая ссылка позволила бы писать за пределы папки.
            }
        }
    }

    private static void MoveWithRetry(string source, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(source, destination, overwrite: true);
                return;
            }
            catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt < MoveAttempts)
            {
                Thread.Sleep(MoveRetryDelay);
            }
        }
    }

    private static void DeleteEmptyDirectories(string installDir, IEnumerable<string> removedFiles)
    {
        foreach (var rel in removedFiles)
        {
            var dir = Path.GetDirectoryName(Path.Combine(installDir, rel));
            while (dir != null && IsInside(installDir, dir) && Directory.Exists(dir)
                   && !Directory.EnumerateFileSystemEntries(dir).Any())
            {
                Directory.Delete(dir);
                dir = Path.GetDirectoryName(dir);
            }
        }
    }

    private static void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            DeleteDirectory(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Мусор во временной папке не мешает работе: уберём при следующем обновлении.
        }
    }

    private static bool IsInside(string root, string path)
    {
        var full = Path.GetFullPath(path);
        return full.StartsWith(WithSeparator(Path.GetFullPath(root)), PathComparison);
    }

    private static string WithSeparator(string path) =>
        path.EndsWith(Path.DirectorySeparatorChar) ? path : path + Path.DirectorySeparatorChar;

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static StringComparer PathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
}
