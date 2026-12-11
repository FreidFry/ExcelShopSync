using System.Text.Json;
using Core;
using Core.Helpers;
using Core.Interfaces.Common;

namespace Business.Services.Storage
{
    /// <summary>
    /// Данные версии 2.5.8.2 и старше: шаблоны и настройки лежали рядом с программой, база связей — в
    /// <c>%LOCALAPPDATA%\F4Labs</c>. Копирует их в папку данных; исходные файлы остаются на месте.
    /// </summary>
    public class LegacyDataImporter(IAppPathsProvider paths, ILogger logger)
    {
        private const string DbFileName = "Products.db";
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        /// <summary>Настройки прежней версии; чего нет в файле, то <c>null</c>.</summary>
        private sealed record LegacySettings(
            string? Language,
            string? DataBasePath,
            bool? CreateNewFileWhileSave,
            bool? CheckForUpdates
        );

        /// <summary>Вызывать до чтения настроек: путь к базе берётся из них.</summary>
        public void Import()
        {
            // Прежняя версия искала данные в текущей папке — обычно это папка программы.
            // AppContext.BaseDirectory не годится: у сборки одним файлом это временная папка.
            string?[] appDirectories = [Path.GetDirectoryName(Environment.ProcessPath), Environment.CurrentDirectory];
            var databaseDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "F4Labs"
            );
            Import(appDirectories.OfType<string>(), databaseDirectory);
        }

        public void Import(IEnumerable<string> appDirectories, string databaseDirectory)
        {
            // Есть настройки — перенос уже был или не нужен. Повторный вернул бы удалённые пользователем шаблоны.
            if (File.Exists(paths.SettingsFilePath))
                return;

            try
            {
                var appDirectory = appDirectories.FirstOrDefault(d => Directory.Exists(ShopsIn(d)));
                var oldSettings = appDirectory == null ? null : ReadSettings(appDirectory);
                var oldDatabase = Path.Combine(
                    string.IsNullOrWhiteSpace(oldSettings?.DataBasePath) ? databaseDirectory : oldSettings.DataBasePath,
                    DbFileName
                );
                var hasDatabase = File.Exists(oldDatabase);
                if (appDirectory == null && !hasDatabase)
                    return;

                if (appDirectory != null)
                    CopyShops(appDirectory);

                var settings = new AppSettings(paths);
                if (oldSettings != null)
                {
                    settings.LanguageCode = oldSettings.Language ?? settings.LanguageCode;
                    settings.CreateNewFileWhileSave = oldSettings.CreateNewFileWhileSave ?? settings.CreateNewFileWhileSave;
                    settings.AutoCheckUpdate = oldSettings.CheckForUpdates ?? settings.AutoCheckUpdate;
                }
                if (hasDatabase)
                {
                    // Папку, которую пользователь выбрал сам, оставляем: таблицы там обновит DbCreateManager.
                    if (SamePath(Path.GetDirectoryName(oldDatabase)!, databaseDirectory))
                        CopyNew(oldDatabase, Path.Combine(paths.AppStorageRootPath, DbFileName));
                    else
                        settings.DataBasePath = Path.GetDirectoryName(oldDatabase)!;
                }

                // Последними: их наличие означает, что перенос закончен. При сбое он повторится в следующий раз.
                Directory.CreateDirectory(Path.GetDirectoryName(paths.SettingsFilePath)!);
                SafeFile.WriteAllText(paths.SettingsFilePath, JsonSerializer.Serialize(settings, JsonOptions));
                logger.LogInfo($"Data of previous version imported: {appDirectory}, {oldDatabase}.");
            }
            catch (Exception ex)
            {
                // Программа должна открыться и без старых данных.
                logger.LogError($"Cannot import data of previous version: {ex.Message}");
            }
        }

        private static string ShopsIn(string appDirectory) => Path.Combine(appDirectory, "UserData", "Shops");

        private void CopyShops(string appDirectory)
        {
            foreach (var file in Directory.GetFiles(ShopsIn(appDirectory), "*.json"))
                CopyNew(file, Path.Combine(paths.ShopDirectoryPath, Path.GetFileName(file)));
        }

        private static void CopyNew(string source, string target)
        {
            if (File.Exists(target))
                return;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            // Через временное имя: копия, оборванная посередине, выглядела бы перенесённой.
            File.Copy(source, target + ".tmp", overwrite: true);
            File.Move(target + ".tmp", target);
        }

        private LegacySettings? ReadSettings(string appDirectory)
        {
            var path = Path.Combine(appDirectory, "settings.json");
            if (!File.Exists(path))
                return null;
            try
            {
                return JsonSerializer.Deserialize<LegacySettings>(File.ReadAllText(path));
            }
            catch (JsonException ex)
            {
                // Шаблоны и связи важнее: переносим их и без настроек.
                logger.LogError($"Settings of previous version not read: {ex.Message}");
                return null;
            }
        }

        private static bool SamePath(string first, string second) =>
            string.Equals(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(first)),
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(second)),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal
            );
    }
}
