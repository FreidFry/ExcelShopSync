using Avalonia.Platform.Storage;
using Business.Extensions;
using Core.Exceptions;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Storage;
using static Core.Helpers.WindowHelper;

namespace Business.Services.Storage;

public class FileProvider(IExcelFileFactory excelFileFactory, ILocalizationService localizationService) : IFileProvider
{
    public List<IExcelFile> FetchExcelFile(List<string> paths)
    {
        List<IExcelFile> files = [];
        try
        {
            foreach (var path in paths)
            {
                RunContext.ThrowIfCancellationRequested();
                files.Add(FetchExcelFile(path));
            }
            return files;
        }
        catch
        {
            // Один файл не открылся — запуска не будет, а уже открытые книги никто больше не закроет.
            foreach (var file in files)
                (file as IDisposable)?.Dispose();
            throw;
        }
    }

    public IExcelFile FetchExcelFile(string path)
    {
        try
        {
            return excelFileFactory.Create(path);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Сама EPPlus не говорит, какой из выбранных файлов не открылся.
            var text = string.Format(
                localizationService.GetErrorString("FileReadFailed"),
                Path.GetFileName(path),
                ex.Message
            );
            throw new AppException(text, ex);
        }
    }

    public async Task<List<string>?> PickExcelFilePaths()
    {
        var topLevel = GetActiveWindow();
        if (topLevel == null)
            return null;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = localizationService.GetMessageString("PickExcelFilesTitle"),
                AllowMultiple = true,
                FileTypeFilter =
                [
                    new FilePickerFileType(localizationService.GetMessageString("ExcelFilesFilter"))
                    {
                        // .xls (старый двоичный формат) EPPlus не читает, поэтому его нет в фильтре.
                        Patterns = ["*.xlsx", "*.xlsm"],
                    },
                ],
            }
        );

        return files
            // Файлы без локального пути (например, из облачных провайдеров) EPPlus открыть не может — пропускаем.
            .Select(f => f.TryGetLocalPath())
            .Where(p => p != null)
            .Select(p => p!)
            .ToList();
    }

    public async Task<string?> PickDatabaseFilePath()
    {
        var topLevel = GetActiveWindow();
        if (topLevel == null)
            return null;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Products.db") { Patterns = ["*.db"] }],
            }
        );
        return files.FirstOrDefault()?.TryGetLocalPath();
    }
}
