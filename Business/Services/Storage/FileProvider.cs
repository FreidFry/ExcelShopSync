using Avalonia.Platform.Storage;
using Core.Interfaces.Excel;
using Core.Interfaces.Storage;
using static Core.Helpers.WindowHelper;

namespace Business.Services.Storage;

public class FileProvider(IExcelFileFactory excelFileFactory) : IFileProvider
{
    public List<IExcelFile> FetchExcelFile(List<string> paths) =>
        [.. paths.Select(excelFileFactory.Create)];

    public IExcelFile FetchExcelFile(string path) => excelFileFactory.Create(path);

    public async Task<List<string>?> PickExcelFilePaths()
    {
        var topLevel = GetActiveWindow();
        if (topLevel == null)
            return null;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Select Excel Files",
                AllowMultiple = true,
                FileTypeFilter =
                [
                    new FilePickerFileType("Excel Files")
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
