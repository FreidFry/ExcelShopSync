using Business.Extensions;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Operations;
using Core.Interfaces.Storage;

namespace Business.Services
{
    // Всегда выполняется последним: OperationTaskFactory добавляет его после остальных.
    public class SavePackages(
        IFileStorage fileStorage,
        IAppSettings appSettings,
        ILocalizationService localizationService,
        IDialogService dialogService,
        ILogger logger
    ) : IExecuteOperation
    {
        public List<string> Errors { get; } = [];

        /// <summary>Куда сохранён каждый файл за последний запуск (для отчёта).</summary>
        public Dictionary<IExcelFile, string> SavedPaths { get; } = [];
        private readonly string _errorTitle = localizationService.GetErrorString("CloseWarning");
        private readonly string _errorMsg = localizationService.GetErrorString("SaveFailedText");
        private readonly string _skippedMsg = localizationService.GetErrorString("SaveSkipped");

        public async Task Execute()
        {
            SavedPaths.Clear();
            if (appSettings.CreateNewFileWhileSave)
                await Save(file =>
                {
                    var path = GetNewPath(file.FileLocation);
                    file.SavePackageAs(path);
                    return path;
                });
            else
                await Save(file =>
                {
                    Overwrite(file);
                    return file.FileLocation;
                });
        }

        // EPPlus при сохранении сначала удаляет исходный файл: сбой посередине оставил бы без него.
        // Поэтому пишем во временный файл рядом, а прежний вариант остаётся как .bak.
        private static void Overwrite(IExcelFile file)
        {
            var path = file.FileLocation;
            if (!File.Exists(path))
            {
                file.SavePackage();
                return;
            }

            // Занятый файл (например, открытый в Excel) обнаруживаем до записи.
            using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }

            var temp = Path.Combine(
                Path.GetDirectoryName(path) ?? string.Empty,
                $"{Guid.NewGuid():N}.tmp{Path.GetExtension(path)}"
            );
            try
            {
                file.SavePackageAs(temp);
                File.Copy(path, path + ".bak", overwrite: true);
                File.Move(temp, path, overwrite: true);
            }
            finally
            {
                File.Delete(temp);
            }
        }

        private async Task Save(Func<IExcelFile, string> action)
        {
            foreach (var file in fileStorage.Target)
            {
                while (true)
                {
                    try
                    {
                        SavedPaths[file] = action(file);
                        break;
                    }
                    catch (Exception ex)
                    {
                        logger.LogError($"Save failed for {file.FileName}: {ex.Message}");

                        // Даём выбор: повторить (например, после закрытия файла в Excel)
                        // или пропустить файл. Раньше диалог повторялся бесконечно.
                        var text = string.Format(_errorMsg, file.FileName, ex.Message);
                        var retry = await dialogService.OkCancelDialogAsync(
                            _errorTitle,
                            text,
                            MyIcon.Warning
                        );
                        if (retry)
                            continue;

                        Errors.Add(string.Format(_skippedMsg, file.FileName, ex.Message));
                        break;
                    }
                }
            }
        }

        // Не перезаписывает существующий файл: name New.xlsx, name New (2).xlsx и т.д.
        private static string GetNewPath(string oldPath)
        {
            var extension = Path.GetExtension(oldPath);
            var directory = Path.GetDirectoryName(oldPath) ?? string.Empty;
            var name = Path.GetFileNameWithoutExtension(oldPath);

            var candidate = Path.Combine(directory, $"{name}New{extension}");
            for (var i = 2; File.Exists(candidate); i++)
                candidate = Path.Combine(directory, $"{name}New ({i}){extension}");
            return candidate;
        }
    }
}
